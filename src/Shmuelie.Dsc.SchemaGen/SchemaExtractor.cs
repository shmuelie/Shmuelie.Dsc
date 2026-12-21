using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shmuelie.Dsc.SchemaGen;

internal static class SchemaExtractor
{
    private const string DefaultSchemaUri = "https://json-schema.org/draft/2020-12/schema";

    private sealed class ExtractionContext(CancellationToken cancellationToken)
    {
        public CancellationToken CancellationToken { get; } = cancellationToken;
        public List<SchemaDiagnosticInfo> Diagnostics { get; } = [];
        public Dictionary<INamedTypeSymbol, string> DefNames { get; } = new(SymbolEqualityComparer.Default);
        public HashSet<string> UsedDefNames { get; } = new(StringComparer.Ordinal);
        public List<SchemaDefinitionModel> Definitions { get; } = [];
        public HashSet<INamedTypeSymbol> InProgress { get; } = new(SymbolEqualityComparer.Default);
    }

    public static bool IsTypeAndEnclosingPartial(INamedTypeSymbol typeSymbol, CancellationToken cancellationToken)
    {
        INamedTypeSymbol? current = typeSymbol;
        while (current is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool hasPartialDecl = false;
            foreach (SyntaxReference syntaxRef in current.DeclaringSyntaxReferences)
            {
                if (syntaxRef.GetSyntax(cancellationToken) is TypeDeclarationSyntax tds
                    && tds.Modifiers.Any(SyntaxKind.PartialKeyword))
                {
                    hasPartialDecl = true;
                    break;
                }
            }

            if (!hasPartialDecl)
            {
                return false;
            }

            current = current.ContainingType;
        }

        return true;
    }

    public static string GetTypeKeyword(INamedTypeSymbol typeSymbol)
    {
        if (typeSymbol.IsRecord)
        {
            return typeSymbol.IsValueType ? "record struct" : "record";
        }

        return typeSymbol.IsValueType ? "struct" : "class";
    }

    public static EquatableArray<ContainingTypeDeclaration> GetContainingTypes(INamedTypeSymbol typeSymbol)
    {
        List<ContainingTypeDeclaration> stack = [];
        INamedTypeSymbol? parent = typeSymbol.ContainingType;
        while (parent is not null)
        {
            stack.Add(new ContainingTypeDeclaration(GetTypeKeyword(parent), parent.Name));
            parent = parent.ContainingType;
        }

        stack.Reverse();
        return new EquatableArray<ContainingTypeDeclaration>(stack.ToImmutableArray());
    }

    public static string BuildHintName(INamedTypeSymbol typeSymbol, string suffix)
    {
        string raw = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        if (raw.StartsWith("global::", StringComparison.Ordinal))
        {
            raw = raw.Substring("global::".Length);
        }

        StringBuilder sb = new(raw.Length + suffix.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-' ? c : '_');
        }

        sb.Append(suffix);
        return sb.ToString();
    }

    public static (SchemaDocumentModel? Document, EquatableArray<SchemaDiagnosticInfo> Diagnostics) ExtractDocument(
        INamedTypeSymbol targetType,
        AttributeData triggerAttribute,
        CancellationToken cancellationToken)
    {
        ExtractionContext ctx = new(cancellationToken);

        string? explicitTitle = GetNamedString(triggerAttribute, "Title");
        string? explicitDescription = GetNamedString(triggerAttribute, "Description");
        bool additionalProperties = GetNamedBool(triggerAttribute, "AdditionalProperties") ?? false;
        string schemaUri = GetNamedString(triggerAttribute, "SchemaUri") ?? DefaultSchemaUri;

        string title = !string.IsNullOrWhiteSpace(explicitTitle) ? explicitTitle! : targetType.Name;
        string? description = FirstNonEmpty(explicitDescription, GetDescriptionAttribute(targetType), GetXmlSummary(targetType));

        // Handle polymorphic root ([JsonPolymorphic] + [JsonDerivedType])
        ImmutableArray<(INamedTypeSymbol DerivedType, string? Discriminator)> derived = GetDerivedTypes(targetType);
        if (!derived.IsEmpty)
        {
            string discriminatorProp = GetDiscriminatorPropertyName(targetType) ?? "$type";
            ImmutableArray<string>.Builder refNames = ImmutableArray.CreateBuilder<string>(derived.Length);
            foreach ((INamedTypeSymbol derivedType, string? discriminator) in derived)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string defName = EnsureDefinition(ctx, derivedType, additionalProperties, discriminatorProp, discriminator);
                refNames.Add(defName);
            }

            SchemaDocumentModel polyDoc = new(
                schemaUri,
                title,
                description,
                additionalProperties,
                ExtensionDataValueType: null,
                EquatableArray<SchemaPropertyModel>.Empty,
                new EquatableArray<SchemaDefinitionModel>(ctx.Definitions.ToImmutableArray()),
                new EquatableArray<string>(refNames.ToImmutable()));

            return (polyDoc, new EquatableArray<SchemaDiagnosticInfo>(ctx.Diagnostics.ToImmutableArray()));
        }

        ctx.InProgress.Add(targetType);
        (EquatableArray<SchemaPropertyModel> props, SchemaTypeModel? extDataType) = ExtractProperties(ctx, targetType);
        ctx.InProgress.Remove(targetType);

        SchemaDocumentModel doc = new(
            schemaUri,
            title,
            description,
            additionalProperties,
            extDataType,
            props,
            new EquatableArray<SchemaDefinitionModel>(ctx.Definitions.ToImmutableArray()),
            EquatableArray<string>.Empty);

        return (doc, new EquatableArray<SchemaDiagnosticInfo>(ctx.Diagnostics.ToImmutableArray()));
    }

    private static string EnsureDefinition(
        ExtractionContext ctx,
        INamedTypeSymbol typeSymbol,
        bool defaultAdditionalProperties,
        string? discriminatorPropertyName,
        string? discriminatorConstantValue)
    {
        if (ctx.DefNames.TryGetValue(typeSymbol, out string? existingName))
        {
            return existingName;
        }

        string defName = AllocateDefName(ctx, typeSymbol.Name);
        ctx.DefNames[typeSymbol] = defName;

        if (!ctx.InProgress.Add(typeSymbol))
        {
            return defName;
        }

        AttributeData? schemaAttr = FindAttribute(typeSymbol, "Shmuelie.Dsc.Json.DscResourceSchemaAttribute");
        bool addProps = schemaAttr is not null
            ? (GetNamedBool(schemaAttr, "AdditionalProperties") ?? defaultAdditionalProperties)
            : defaultAdditionalProperties;
        string? desc = FirstNonEmpty(
            schemaAttr is not null ? GetNamedString(schemaAttr, "Description") : null,
            GetDescriptionAttribute(typeSymbol),
            GetXmlSummary(typeSymbol));

        (EquatableArray<SchemaPropertyModel> props, SchemaTypeModel? extDataType) = ExtractProperties(ctx, typeSymbol);
        ctx.InProgress.Remove(typeSymbol);

        ctx.Definitions.Add(new SchemaDefinitionModel(
            defName,
            desc,
            addProps,
            extDataType,
            props,
            discriminatorPropertyName,
            discriminatorConstantValue));

        return defName;
    }

    private static string AllocateDefName(ExtractionContext ctx, string baseName)
    {
        if (ctx.UsedDefNames.Add(baseName))
        {
            return baseName;
        }

        int suffix = 2;
        while (true)
        {
            string candidate = baseName + suffix.ToString(CultureInfo.InvariantCulture);
            if (ctx.UsedDefNames.Add(candidate))
            {
                return candidate;
            }

            suffix++;
        }
    }

    private static (EquatableArray<SchemaPropertyModel> Properties, SchemaTypeModel? ExtensionDataValueType) ExtractProperties(
        ExtractionContext ctx,
        INamedTypeSymbol typeSymbol)
    {
        List<INamedTypeSymbol> hierarchy = [];
        INamedTypeSymbol? cur = typeSymbol;
        while (cur is not null && cur.SpecialType != SpecialType.System_Object && cur.SpecialType != SpecialType.System_ValueType)
        {
            hierarchy.Add(cur);
            cur = cur.BaseType;
        }

        hierarchy.Reverse();

        Dictionary<string, IPropertySymbol> byMemberName = new(StringComparer.Ordinal);
        List<string> memberOrder = [];

        foreach (INamedTypeSymbol level in hierarchy)
        {
            ctx.CancellationToken.ThrowIfCancellationRequested();
            foreach (ISymbol member in level.GetMembers())
            {
                if (member is not IPropertySymbol prop
                    || prop.IsStatic
                    || prop.IsIndexer
                    || prop.DeclaredAccessibility != Accessibility.Public
                    || prop.GetMethod is null
                    || prop.GetMethod.DeclaredAccessibility != Accessibility.Public
                    || prop.Name == "EqualityContract")
                {
                    continue;
                }

                if (!byMemberName.ContainsKey(prop.Name))
                {
                    memberOrder.Add(prop.Name);
                }

                byMemberName[prop.Name] = prop;
            }
        }

        ImmutableArray<SchemaPropertyModel>.Builder results = ImmutableArray.CreateBuilder<SchemaPropertyModel>();
        HashSet<string> seenJsonNames = new(StringComparer.Ordinal);
        SchemaTypeModel? extensionDataValueType = null;

        foreach (string memberName in memberOrder)
        {
            ctx.CancellationToken.ThrowIfCancellationRequested();
            IPropertySymbol prop = byMemberName[memberName];

            if (HasAttribute(prop, "System.Text.Json.Serialization.JsonExtensionDataAttribute"))
            {
                if (TryGetDictionaryValueType(prop.Type, out ITypeSymbol? extValType) && extValType is not null)
                {
                    extensionDataValueType = MapType(ctx, extValType, prop, typeSymbol, emitNullInUnion: false);
                }
                else
                {
                    extensionDataValueType = new SchemaTypeModel(
                        SchemaNodeKind.Any,
                        false,
                        null,
                        null,
                        null,
                        null,
                        EquatableArray<string>.Empty,
                        EquatableArray<long>.Empty,
                        EquatableArray<string>.Empty,
                        null,
                        null);
                }

                continue;
            }

            (bool ignoreAlways, bool whenWritingNull) = GetJsonIgnoreMode(prop);
            if (ignoreAlways)
            {
                continue;
            }

            string jsonName = GetJsonPropertyName(prop) ?? prop.Name;
            if (!seenJsonNames.Add(jsonName))
            {
                ctx.Diagnostics.Add(new SchemaDiagnosticInfo(
                    "DSCSG006",
                    SchemaLocationInfo.FromLocation(prop.Locations.FirstOrDefault()),
                    new EquatableArray<string>(ImmutableArray.Create(typeSymbol.Name, jsonName))));
                continue;
            }

            SchemaPropertyModel? model = ExtractProperty(ctx, prop, typeSymbol, jsonName, whenWritingNull);
            if (model is not null)
            {
                results.Add(model);
            }
        }

        return (new EquatableArray<SchemaPropertyModel>(results.ToImmutable()), extensionDataValueType);
    }

    private static SchemaPropertyModel? ExtractProperty(
        ExtractionContext ctx,
        IPropertySymbol prop,
        INamedTypeSymbol ownerType,
        string jsonName,
        bool whenWritingNull)
    {
        bool isNullable = IsNullableType(prop.Type, out ITypeSymbol unwrappedType);
        bool emitNullInUnion = isNullable && !whenWritingNull;

        SchemaTypeModel? mappedType = MapType(ctx, unwrappedType, prop, ownerType, emitNullInUnion);
        if (mappedType is null)
        {
            return null;
        }

        AttributeData? dscPropAttr = FindAttribute(prop, "Shmuelie.Dsc.Json.DscSchemaPropertyAttribute");

        bool readOnly = (dscPropAttr is not null && (GetNamedBool(dscPropAttr, "ReadOnly") ?? false))
            || GetBclReadOnly(prop);
        bool writeOnly = dscPropAttr is not null && (GetNamedBool(dscPropAttr, "WriteOnly") ?? false);

        bool isRequired = !readOnly && (
            prop.IsRequired
            || HasAttribute(prop, "System.Text.Json.Serialization.JsonRequiredAttribute")
            || HasAttribute(prop, "System.ComponentModel.DataAnnotations.RequiredAttribute"));

        string? description = FirstNonEmpty(
            dscPropAttr is not null ? GetNamedString(dscPropAttr, "Description") : null,
            GetDescriptionAttribute(prop),
            GetXmlSummary(prop));

        int? minLength = null;
        int? maxLength = null;
        int? minItems = null;
        int? maxItems = null;

        bool isArray = mappedType.Kind == SchemaNodeKind.Array;

        // DataAnnotations StringLength / MinLength / MaxLength
        AttributeData? stringLengthAttr = FindAttribute(prop, "System.ComponentModel.DataAnnotations.StringLengthAttribute");
        if (stringLengthAttr is not null && stringLengthAttr.ConstructorArguments.Length >= 1
            && stringLengthAttr.ConstructorArguments[0].Value is int slMax)
        {
            maxLength = slMax;
            int? slMin = GetNamedInt(stringLengthAttr, "MinimumLength");
            if (slMin is >= 0)
            {
                minLength = slMin;
            }
        }

        AttributeData? bclMinLen = FindAttribute(prop, "System.ComponentModel.DataAnnotations.MinLengthAttribute");
        if (bclMinLen is not null && bclMinLen.ConstructorArguments.Length >= 1
            && bclMinLen.ConstructorArguments[0].Value is int bclMinVal && bclMinVal >= 0)
        {
            if (isArray)
            {
                minItems = bclMinVal;
            }
            else
            {
                minLength = bclMinVal;
            }
        }

        AttributeData? bclMaxLen = FindAttribute(prop, "System.ComponentModel.DataAnnotations.MaxLengthAttribute");
        if (bclMaxLen is not null && bclMaxLen.ConstructorArguments.Length >= 1
            && bclMaxLen.ConstructorArguments[0].Value is int bclMaxVal && bclMaxVal >= 0)
        {
            if (isArray)
            {
                maxItems = bclMaxVal;
            }
            else
            {
                maxLength = bclMaxVal;
            }
        }

        // [DscSchemaProperty] overrides
        if (dscPropAttr is not null)
        {
            int? oMinLen = GetNamedInt(dscPropAttr, "MinLength");
            if (oMinLen is >= 0)
            {
                minLength = oMinLen;
            }

            int? oMaxLen = GetNamedInt(dscPropAttr, "MaxLength");
            if (oMaxLen is >= 0)
            {
                maxLength = oMaxLen;
            }

            int? oMinItems = GetNamedInt(dscPropAttr, "MinItems");
            if (oMinItems is >= 0)
            {
                minItems = oMinItems;
            }

            int? oMaxItems = GetNamedInt(dscPropAttr, "MaxItems");
            if (oMaxItems is >= 0)
            {
                maxItems = oMaxItems;
            }
        }

        string? pattern = dscPropAttr is not null ? GetNamedString(dscPropAttr, "Pattern") : null;
        if (string.IsNullOrEmpty(pattern))
        {
            AttributeData? regexAttr = FindAttribute(prop, "System.ComponentModel.DataAnnotations.RegularExpressionAttribute");
            if (regexAttr is not null && regexAttr.ConstructorArguments.Length >= 1
                && regexAttr.ConstructorArguments[0].Value is string regexPattern)
            {
                pattern = regexPattern;
            }
        }

        if (!string.IsNullOrEmpty(pattern))
        {
            try
            {
                _ = new Regex(pattern!, RegexOptions.None, TimeSpan.FromSeconds(1));
            }
            catch (ArgumentException ex)
            {
                ctx.Diagnostics.Add(new SchemaDiagnosticInfo(
                    "DSCSG003",
                    SchemaLocationInfo.FromLocation(prop.Locations.FirstOrDefault()),
                    new EquatableArray<string>(ImmutableArray.Create(prop.Name, ownerType.Name, pattern!, ex.Message))));
            }
        }

        double? minimum = null;
        double? maximum = null;
        AttributeData? rangeAttr = FindAttribute(prop, "System.ComponentModel.DataAnnotations.RangeAttribute");
        if (rangeAttr is not null && rangeAttr.ConstructorArguments.Length >= 2)
        {
            if (TryConvertToDouble(rangeAttr.ConstructorArguments[0].Value, out double rMin))
            {
                minimum = rMin;
            }

            if (TryConvertToDouble(rangeAttr.ConstructorArguments[1].Value, out double rMax))
            {
                maximum = rMax;
            }
        }

        if (dscPropAttr is not null)
        {
            double? oMin = GetNamedDouble(dscPropAttr, "Minimum");
            if (oMin.HasValue && !double.IsNaN(oMin.Value))
            {
                minimum = oMin.Value;
            }

            double? oMax = GetNamedDouble(dscPropAttr, "Maximum");
            if (oMax.HasValue && !double.IsNaN(oMax.Value))
            {
                maximum = oMax.Value;
            }
        }

        // Validate conflicting bounds (DSCSG004)
        if (minLength.HasValue && maxLength.HasValue && minLength.Value > maxLength.Value)
        {
            ctx.Diagnostics.Add(new SchemaDiagnosticInfo(
                "DSCSG004",
                SchemaLocationInfo.FromLocation(prop.Locations.FirstOrDefault()),
                new EquatableArray<string>(ImmutableArray.Create(
                    prop.Name,
                    ownerType.Name,
                    $"MinLength ({minLength.Value}) exceeds MaxLength ({maxLength.Value})."))));
        }

        if (minItems.HasValue && maxItems.HasValue && minItems.Value > maxItems.Value)
        {
            ctx.Diagnostics.Add(new SchemaDiagnosticInfo(
                "DSCSG004",
                SchemaLocationInfo.FromLocation(prop.Locations.FirstOrDefault()),
                new EquatableArray<string>(ImmutableArray.Create(
                    prop.Name,
                    ownerType.Name,
                    $"MinItems ({minItems.Value}) exceeds MaxItems ({maxItems.Value})."))));
        }

        if (minimum.HasValue && maximum.HasValue && minimum.Value > maximum.Value)
        {
            ctx.Diagnostics.Add(new SchemaDiagnosticInfo(
                "DSCSG004",
                SchemaLocationInfo.FromLocation(prop.Locations.FirstOrDefault()),
                new EquatableArray<string>(ImmutableArray.Create(
                    prop.Name,
                    ownerType.Name,
                    $"Minimum ({minimum.Value.ToString(CultureInfo.InvariantCulture)}) exceeds Maximum ({maximum.Value.ToString(CultureInfo.InvariantCulture)})."))));
        }

        bool uniqueItems = dscPropAttr is not null && (GetNamedBool(dscPropAttr, "UniqueItems") ?? false);
        string? formatOverride = dscPropAttr is not null ? GetNamedString(dscPropAttr, "Format") : null;

        string? defaultJson = dscPropAttr is not null ? GetNamedString(dscPropAttr, "DefaultJson") : null;
        if (defaultJson is not null)
        {
            if (!JsonLiteralValidator.TryValidate(defaultJson, out string? jsonError))
            {
                ctx.Diagnostics.Add(new SchemaDiagnosticInfo(
                    "DSCSG005",
                    SchemaLocationInfo.FromLocation(prop.Locations.FirstOrDefault()),
                    new EquatableArray<string>(ImmutableArray.Create(prop.Name, ownerType.Name, defaultJson, jsonError ?? "Invalid JSON."))));
                defaultJson = null;
            }
        }
        else
        {
            AttributeData? defaultValueAttr = FindAttribute(prop, "System.ComponentModel.DefaultValueAttribute");
            if (defaultValueAttr is not null && defaultValueAttr.ConstructorArguments.Length >= 1)
            {
                defaultJson = FormatClrDefaultToJson(defaultValueAttr.ConstructorArguments[0].Value);
            }
        }

        EquatableArray<string> allowedValues = dscPropAttr is not null
            ? GetNamedStringArray(dscPropAttr, "AllowedValues")
            : EquatableArray<string>.Empty;

        return new SchemaPropertyModel(
            jsonName,
            mappedType,
            isRequired,
            readOnly,
            writeOnly,
            description,
            minLength,
            maxLength,
            pattern,
            minimum,
            maximum,
            minItems,
            maxItems,
            uniqueItems,
            formatOverride,
            defaultJson,
            allowedValues);
    }

    private static SchemaTypeModel? MapType(
        ExtractionContext ctx,
        ITypeSymbol type,
        IPropertySymbol prop,
        INamedTypeSymbol ownerType,
        bool emitNullInUnion)
    {
        ctx.CancellationToken.ThrowIfCancellationRequested();

        switch (type.SpecialType)
        {
            case SpecialType.System_String:
                return Primitive(SchemaNodeKind.String, emitNullInUnion);
            case SpecialType.System_Boolean:
                return Primitive(SchemaNodeKind.Boolean, emitNullInUnion);
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
                return Primitive(SchemaNodeKind.Integer, emitNullInUnion);
            case SpecialType.System_Single:
            case SpecialType.System_Double:
            case SpecialType.System_Decimal:
                return Primitive(SchemaNodeKind.Number, emitNullInUnion);
            case SpecialType.System_DateTime:
                return Primitive(SchemaNodeKind.String, emitNullInUnion, format: "date-time");
            case SpecialType.System_Object:
                return Primitive(SchemaNodeKind.Any, emitNullInUnion);
        }

        string fullName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        switch (fullName)
        {
            case "global::System.Uri":
                return Primitive(SchemaNodeKind.String, emitNullInUnion, format: "uri");
            case "global::System.Guid":
                return Primitive(SchemaNodeKind.String, emitNullInUnion, format: "uuid");
            case "global::System.DateTimeOffset":
                return Primitive(SchemaNodeKind.String, emitNullInUnion, format: "date-time");
            case "global::System.TimeSpan":
                return Primitive(SchemaNodeKind.String, emitNullInUnion, format: "duration");
            case "global::System.Text.Json.JsonElement":
            case "global::System.Text.Json.Nodes.JsonNode":
                return Primitive(SchemaNodeKind.Any, emitNullInUnion);
            case "global::System.Text.Json.Nodes.JsonObject":
                return Primitive(SchemaNodeKind.AnyObject, emitNullInUnion);
        }

        // Enum
        if (type is INamedTypeSymbol enumSym && enumSym.TypeKind == TypeKind.Enum)
        {
            bool asString = HasStringEnumConverter(enumSym) || HasStringEnumConverter(prop);
            if (asString)
            {
                ImmutableArray<string>.Builder names = ImmutableArray.CreateBuilder<string>();
                foreach (ISymbol member in enumSym.GetMembers())
                {
                    if (member is IFieldSymbol field && field.HasConstantValue)
                    {
                        string? customName = GetStringEnumMemberName(field);
                        names.Add(customName ?? field.Name);
                    }
                }

                return new SchemaTypeModel(
                    SchemaNodeKind.String,
                    emitNullInUnion,
                    null,
                    null,
                    null,
                    null,
                    new EquatableArray<string>(names.ToImmutable()),
                    EquatableArray<long>.Empty,
                    EquatableArray<string>.Empty,
                    null,
                    null);
            }
            else
            {
                ImmutableArray<long>.Builder vals = ImmutableArray.CreateBuilder<long>();
                foreach (ISymbol member in enumSym.GetMembers())
                {
                    if (member is IFieldSymbol field && field.HasConstantValue && field.ConstantValue is not null)
                    {
                        vals.Add(Convert.ToInt64(field.ConstantValue, CultureInfo.InvariantCulture));
                    }
                }

                return new SchemaTypeModel(
                    SchemaNodeKind.Integer,
                    emitNullInUnion,
                    null,
                    null,
                    null,
                    null,
                    EquatableArray<string>.Empty,
                    new EquatableArray<long>(vals.ToImmutable()),
                    EquatableArray<string>.Empty,
                    null,
                    null);
            }
        }

        // Dictionary<string, T> / IReadOnlyDictionary<string, T> / IDictionary<string, T>
        if (TryGetDictionaryValueType(type, out ITypeSymbol? dictValType) && dictValType is not null)
        {
            bool valNullable = IsNullableType(dictValType, out ITypeSymbol unwrappedDictVal);
            SchemaTypeModel? mappedVal = MapType(ctx, unwrappedDictVal, prop, ownerType, valNullable);
            if (mappedVal is null)
            {
                return null;
            }

            return new SchemaTypeModel(
                SchemaNodeKind.Dictionary,
                emitNullInUnion,
                null,
                null,
                null,
                mappedVal,
                EquatableArray<string>.Empty,
                EquatableArray<long>.Empty,
                EquatableArray<string>.Empty,
                null,
                null);
        }

        // Arrays & sequence collections
        if (TryGetSequenceElementType(type, out ITypeSymbol? elemType) && elemType is not null)
        {
            bool elemNullable = IsNullableType(elemType, out ITypeSymbol unwrappedElem);
            SchemaTypeModel? mappedElem = MapType(ctx, unwrappedElem, prop, ownerType, elemNullable);
            if (mappedElem is null)
            {
                return null;
            }

            return new SchemaTypeModel(
                SchemaNodeKind.Array,
                emitNullInUnion,
                null,
                null,
                mappedElem,
                null,
                EquatableArray<string>.Empty,
                EquatableArray<long>.Empty,
                EquatableArray<string>.Empty,
                null,
                null);
        }

        // Nested complex object (class / record / struct)
        if (type is INamedTypeSymbol namedObj
            && namedObj.TypeKind is TypeKind.Class or TypeKind.Struct
            && namedObj.SpecialType == SpecialType.None
            && !namedObj.IsUnboundGenericType
            && namedObj.TypeKind != TypeKind.Delegate
            && !IsUnsupportedBclType(namedObj))
        {
            ImmutableArray<(INamedTypeSymbol DerivedType, string? Discriminator)> derived = GetDerivedTypes(namedObj);
            if (!derived.IsEmpty)
            {
                string discriminatorProp = GetDiscriminatorPropertyName(namedObj) ?? "$type";
                ImmutableArray<string>.Builder refNames = ImmutableArray.CreateBuilder<string>(derived.Length);
                foreach ((INamedTypeSymbol derivedType, string? discriminator) in derived)
                {
                    string defName = EnsureDefinition(ctx, derivedType, false, discriminatorProp, discriminator);
                    refNames.Add(defName);
                }

                return new SchemaTypeModel(
                    SchemaNodeKind.PolymorphicOneOf,
                    emitNullInUnion,
                    null,
                    null,
                    null,
                    null,
                    EquatableArray<string>.Empty,
                    EquatableArray<long>.Empty,
                    new EquatableArray<string>(refNames.ToImmutable()),
                    discriminatorProp,
                    null);
            }

            string refName = EnsureDefinition(ctx, namedObj, false, null, null);
            return new SchemaTypeModel(
                SchemaNodeKind.ObjectRef,
                emitNullInUnion,
                null,
                refName,
                null,
                null,
                EquatableArray<string>.Empty,
                EquatableArray<long>.Empty,
                EquatableArray<string>.Empty,
                null,
                null);
        }

        ctx.Diagnostics.Add(new SchemaDiagnosticInfo(
            "DSCSG002",
            SchemaLocationInfo.FromLocation(prop.Locations.FirstOrDefault()),
            new EquatableArray<string>(ImmutableArray.Create(prop.Name, ownerType.Name, type.ToDisplayString()))));
        return null;
    }

    private static bool IsUnsupportedBclType(INamedTypeSymbol type)
    {
        if (type.SpecialType is SpecialType.System_IntPtr or SpecialType.System_UIntPtr or SpecialType.System_Delegate or SpecialType.System_MulticastDelegate)
        {
            return true;
        }

        string ns = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return ns == "System" && type.Name is "Type" or "IntPtr" or "UIntPtr" or "Action" or "Func" or "Delegate";
    }

    private static SchemaTypeModel Primitive(SchemaNodeKind kind, bool emitNullInUnion, string? format = null)
    {
        return new SchemaTypeModel(
            kind,
            emitNullInUnion,
            format,
            null,
            null,
            null,
            EquatableArray<string>.Empty,
            EquatableArray<long>.Empty,
            EquatableArray<string>.Empty,
            null,
            null);
    }

    private static bool IsNullableType(ITypeSymbol type, out ITypeSymbol unwrapped)
    {
        if (type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            unwrapped = named.TypeArguments[0];
            return true;
        }

        if (type.NullableAnnotation == NullableAnnotation.Annotated)
        {
            unwrapped = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
            return true;
        }

        unwrapped = type;
        return false;
    }

    private static bool TryGetDictionaryValueType(ITypeSymbol type, out ITypeSymbol? valueType)
    {
        if (type is INamedTypeSymbol named && IsStringDictionary(named, out valueType))
        {
            return true;
        }

        foreach (INamedTypeSymbol iface in type.AllInterfaces)
        {
            if (IsStringDictionary(iface, out valueType))
            {
                return true;
            }
        }

        valueType = null;
        return false;
    }

    private static bool IsStringDictionary(INamedTypeSymbol named, out ITypeSymbol? valueType)
    {
        if (named.TypeArguments.Length == 2 && named.TypeArguments[0].SpecialType == SpecialType.System_String)
        {
            string orig = named.OriginalDefinition.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (orig is "global::System.Collections.Generic.IDictionary<TKey, TValue>"
                or "global::System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>"
                or "global::System.Collections.Generic.Dictionary<TKey, TValue>"
                or "global::System.Collections.Immutable.ImmutableDictionary<TKey, TValue>")
            {
                valueType = named.TypeArguments[1];
                return true;
            }
        }

        valueType = null;
        return false;
    }

    private static bool TryGetSequenceElementType(ITypeSymbol type, out ITypeSymbol? elementType)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            elementType = null;
            return false;
        }

        if (type is IArrayTypeSymbol arr)
        {
            elementType = arr.ElementType;
            return true;
        }

        if (type is INamedTypeSymbol named && IsGenericSequence(named, out elementType))
        {
            return true;
        }

        foreach (INamedTypeSymbol iface in type.AllInterfaces)
        {
            if (IsGenericSequence(iface, out elementType))
            {
                return true;
            }
        }

        elementType = null;
        return false;
    }

    private static bool IsGenericSequence(INamedTypeSymbol named, out ITypeSymbol? elementType)
    {
        if (named.TypeArguments.Length == 1)
        {
            string orig = named.OriginalDefinition.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (orig is "global::System.Collections.Generic.IEnumerable<T>"
                or "global::System.Collections.Generic.IReadOnlyList<T>"
                or "global::System.Collections.Generic.IReadOnlyCollection<T>"
                or "global::System.Collections.Generic.IList<T>"
                or "global::System.Collections.Generic.ICollection<T>"
                or "global::System.Collections.Generic.List<T>"
                or "global::System.Collections.Generic.HashSet<T>"
                or "global::System.Collections.Immutable.ImmutableArray<T>"
                or "global::System.Collections.Immutable.ImmutableList<T>")
            {
                elementType = named.TypeArguments[0];
                return true;
            }
        }

        elementType = null;
        return false;
    }

    private static ImmutableArray<(INamedTypeSymbol DerivedType, string? Discriminator)> GetDerivedTypes(INamedTypeSymbol symbol)
    {
        ImmutableArray<(INamedTypeSymbol, string?)>.Builder builder = ImmutableArray.CreateBuilder<(INamedTypeSymbol, string?)>();
        foreach (AttributeData attr in symbol.GetAttributes())
        {
            if (attr.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonDerivedTypeAttribute"
                && attr.ConstructorArguments.Length >= 1
                && attr.ConstructorArguments[0].Value is INamedTypeSymbol derived)
            {
                string? discriminator = attr.ConstructorArguments.Length >= 2
                    ? attr.ConstructorArguments[1].Value?.ToString()
                    : null;
                builder.Add((derived, discriminator));
            }
        }

        return builder.ToImmutable();
    }

    private static string? GetDiscriminatorPropertyName(INamedTypeSymbol symbol)
    {
        AttributeData? poly = FindAttribute(symbol, "System.Text.Json.Serialization.JsonPolymorphicAttribute");
        return poly is not null ? GetNamedString(poly, "TypeDiscriminatorPropertyName") : null;
    }

    private static bool HasStringEnumConverter(ISymbol symbol)
    {
        foreach (AttributeData attr in symbol.GetAttributes())
        {
            if (attr.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonConverterAttribute"
                && attr.ConstructorArguments.Length >= 1
                && attr.ConstructorArguments[0].Value is INamedTypeSymbol converterType)
            {
                string name = converterType.OriginalDefinition.ToDisplayString();
                if (name is "System.Text.Json.Serialization.JsonStringEnumConverter"
                    or "System.Text.Json.Serialization.JsonStringEnumConverter<TEnum>")
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string? GetStringEnumMemberName(IFieldSymbol field)
    {
        AttributeData? attr = FindAttribute(field, "System.Text.Json.Serialization.JsonStringEnumMemberNameAttribute");
        if (attr is not null && attr.ConstructorArguments.Length >= 1 && attr.ConstructorArguments[0].Value is string name)
        {
            return name;
        }

        return null;
    }

    private static (bool IgnoreAlways, bool WhenWritingNull) GetJsonIgnoreMode(IPropertySymbol prop)
    {
        AttributeData? attr = FindAttribute(prop, "System.Text.Json.Serialization.JsonIgnoreAttribute");
        if (attr is null)
        {
            return (false, false);
        }

        int? cond = GetNamedInt(attr, "Condition");
        // JsonIgnoreCondition: Never=0, Always=1, WhenWritingDefault=2, WhenWritingNull=3
        if (!cond.HasValue || cond.Value == 1)
        {
            return (true, false);
        }

        return (false, cond.Value is 2 or 3);
    }

    private static string? GetJsonPropertyName(IPropertySymbol prop)
    {
        AttributeData? attr = FindAttribute(prop, "System.Text.Json.Serialization.JsonPropertyNameAttribute");
        if (attr is not null && attr.ConstructorArguments.Length >= 1 && attr.ConstructorArguments[0].Value is string name)
        {
            return name;
        }

        return null;
    }

    private static bool GetBclReadOnly(IPropertySymbol prop)
    {
        AttributeData? attr = FindAttribute(prop, "System.ComponentModel.ReadOnlyAttribute");
        return attr is not null
            && attr.ConstructorArguments.Length >= 1
            && attr.ConstructorArguments[0].Value is true;
    }

    private static string? GetDescriptionAttribute(ISymbol symbol)
    {
        AttributeData? attr = FindAttribute(symbol, "System.ComponentModel.DescriptionAttribute");
        if (attr is not null && attr.ConstructorArguments.Length >= 1 && attr.ConstructorArguments[0].Value is string desc)
        {
            return desc;
        }

        return null;
    }

    private static string? GetXmlSummary(ISymbol symbol)
    {
        string? xml = symbol.GetDocumentationCommentXml();
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        try
        {
            XElement root = XElement.Parse(xml);
            XElement? summary = root.Element("summary");
            if (summary is null)
            {
                return null;
            }

            StringBuilder sb = new();
            AppendXmlText(summary, sb);
            string normalized = CollapseWhitespace(sb.ToString());
            return normalized.Length > 0 ? normalized : null;
        }
        catch
        {
            return null;
        }
    }

    private static void AppendXmlText(XElement element, StringBuilder sb)
    {
        foreach (XNode node in element.Nodes())
        {
            if (node is XText text)
            {
                sb.Append(text.Value);
            }
            else if (node is XElement child)
            {
                if (child.Name.LocalName == "see")
                {
                    string? langword = child.Attribute("langword")?.Value;
                    string? cref = child.Attribute("cref")?.Value;
                    if (!string.IsNullOrEmpty(langword))
                    {
                        sb.Append(langword);
                    }
                    else if (!string.IsNullOrEmpty(cref))
                    {
                        int colon = cref!.IndexOf(':');
                        string clean = colon >= 0 ? cref.Substring(colon + 1) : cref;
                        int lastDot = clean.LastIndexOf('.');
                        sb.Append(lastDot >= 0 ? clean.Substring(lastDot + 1) : clean);
                    }
                }
                else
                {
                    AppendXmlText(child, sb);
                }
            }
        }
    }

    private static string CollapseWhitespace(string input)
    {
        StringBuilder sb = new(input.Length);
        bool inWs = false;
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (char.IsWhiteSpace(c))
            {
                if (!inWs && sb.Length > 0)
                {
                    sb.Append(' ');
                }

                inWs = true;
            }
            else
            {
                sb.Append(c);
                inWs = false;
            }
        }

        if (sb.Length > 0 && sb[sb.Length - 1] == ' ')
        {
            sb.Length--;
        }

        return sb.ToString();
    }

    private static string? FormatClrDefaultToJson(object? value)
    {
        if (value is null)
        {
            return "null";
        }

        if (value is bool b)
        {
            return b ? "true" : "false";
        }

        if (value is string s)
        {
            StringBuilder sb = new();
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"')
                {
                    sb.Append("\\\"");
                }
                else if (c == '\\')
                {
                    sb.Append("\\\\");
                }
                else
                {
                    sb.Append(c);
                }
            }

            sb.Append('"');
            return sb.ToString();
        }

        if (value is byte or sbyte or short or ushort or int or uint or long or ulong)
        {
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        if (value is float f)
        {
            return f.ToString("G9", CultureInfo.InvariantCulture);
        }

        if (value is double d)
        {
            return d.ToString("G17", CultureInfo.InvariantCulture);
        }

        if (value is decimal dec)
        {
            return dec.ToString(CultureInfo.InvariantCulture);
        }

        return null;
    }

    private static bool TryConvertToDouble(object? value, out double result)
    {
        if (value is null)
        {
            result = 0;
            return false;
        }

        if (value is string s)
        {
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
        }

        try
        {
            result = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return !double.IsNaN(result) && !double.IsInfinity(result);
        }
        catch
        {
            result = 0;
            return false;
        }
    }

    private static AttributeData? FindAttribute(ISymbol symbol, string metadataName)
    {
        foreach (AttributeData attr in symbol.GetAttributes())
        {
            if (attr.AttributeClass?.ToDisplayString() == metadataName)
            {
                return attr;
            }
        }

        return null;
    }

    private static bool HasAttribute(ISymbol symbol, string metadataName) => FindAttribute(symbol, metadataName) is not null;

    internal static string? GetNamedString(AttributeData attr, string name)
    {
        foreach (KeyValuePair<string, TypedConstant> arg in attr.NamedArguments)
        {
            if (arg.Key == name && arg.Value.Value is string s)
            {
                return s;
            }
        }

        return null;
    }

    private static bool? GetNamedBool(AttributeData attr, string name)
    {
        foreach (KeyValuePair<string, TypedConstant> arg in attr.NamedArguments)
        {
            if (arg.Key == name && arg.Value.Value is bool b)
            {
                return b;
            }
        }

        return null;
    }

    private static int? GetNamedInt(AttributeData attr, string name)
    {
        foreach (KeyValuePair<string, TypedConstant> arg in attr.NamedArguments)
        {
            if (arg.Key == name && arg.Value.Value is int i)
            {
                return i;
            }
        }

        return null;
    }

    private static double? GetNamedDouble(AttributeData attr, string name)
    {
        foreach (KeyValuePair<string, TypedConstant> arg in attr.NamedArguments)
        {
            if (arg.Key == name && arg.Value.Value is double d)
            {
                return d;
            }
        }

        return null;
    }

    private static EquatableArray<string> GetNamedStringArray(AttributeData attr, string name)
    {
        foreach (KeyValuePair<string, TypedConstant> arg in attr.NamedArguments)
        {
            if (arg.Key == name && arg.Value.Kind == TypedConstantKind.Array && !arg.Value.Values.IsDefault)
            {
                ImmutableArray<string>.Builder builder = ImmutableArray.CreateBuilder<string>(arg.Value.Values.Length);
                foreach (TypedConstant item in arg.Value.Values)
                {
                    if (item.Value is string s)
                    {
                        builder.Add(s);
                    }
                }

                return new EquatableArray<string>(builder.ToImmutable());
            }
        }

        return EquatableArray<string>.Empty;
    }

    private static string? FirstNonEmpty(params string?[] candidates)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(candidates[i]))
            {
                return candidates[i];
            }
        }

        return null;
    }
}