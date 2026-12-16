using System.Text.Json;
using Shmuelie.Dsc.ResourceGen.Models;

namespace Shmuelie.Dsc.ResourceGen.Schema;

/// <summary>
/// Maps DSC v3 JSON Schema documents into strongly-typed C# resource, record, enum, and union models.
/// </summary>
internal sealed class SchemaMapper
{
    private readonly GeneratorOptions _options;
    private readonly HashSet<string> _globalUsedTypeNames = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="SchemaMapper"/> class.
    /// </summary>
    internal SchemaMapper(GeneratorOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    /// <summary>
    /// Maps a single resource schema input into a <see cref="ResourcePlan"/>.
    /// </summary>
    internal ResourcePlan Map(ResourceSchemaInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        using JsonDocument doc = JsonDocument.Parse(input.SchemaJson);
        using ExternalSchemaStore externalSchemas = new();
        JsonElement root = doc.RootElement;

        (string defaultArea, string defaultBaseName) = NamingHelper.ParseResourceType(input.ResourceType);
        string baseName = string.IsNullOrWhiteSpace(input.ClassNameOverride)
            ? defaultBaseName
            : NamingHelper.ToPascalCase(input.ClassNameOverride, defaultBaseName);

        string targetNamespace = ResolveNamespace(input.NamespaceOverride, defaultArea);
        string subFolder = ResolveSubFolder(targetNamespace, defaultArea);
        string metadataType = string.IsNullOrWhiteSpace(input.MetadataTypeOverride)
            ? _options.MetadataType
            : input.MetadataTypeOverride.Trim();

        List<RecordModel> records = [];
        List<EnumModel> enums = [];
        List<UnionModel> unions = [];
        List<string> warnings = [];
        List<string> serializableTypes = [];
        HashSet<string> serializableSet = new(StringComparer.Ordinal);
        Dictionary<string, (TypeRef Type, bool AllowsNull)> defCache = new(StringComparer.Ordinal);

        string resourceName = NamingHelper.AllocateUniqueName(
            baseName.EndsWith("Resource", StringComparison.Ordinal) ? baseName : $"{baseName}Resource",
            _globalUsedTypeNames);

        MappingContext context = new(
            root,
            input.BaseDirectory,
            externalSchemas,
            targetNamespace,
            records,
            enums,
            unions,
            warnings,
            serializableTypes,
            serializableSet,
            defCache,
            _globalUsedTypeNames,
            new HashSet<string>(StringComparer.Ordinal));

        JsonElement resolvedRoot = JsonPointerResolver.ResolveWithContext(
            root,
            root,
            input.BaseDirectory,
            externalSchemas,
            out _,
            out IReadOnlyList<string> rootRefs,
            out JsonElement effectiveRoot,
            out string? effectiveBaseDir,
            warnings);
        if (resolvedRoot.ValueKind == JsonValueKind.Undefined)
        {
            resolvedRoot = root;
            effectiveRoot = root;
            effectiveBaseDir = input.BaseDirectory;
        }

        context = context.WithDocument(effectiveRoot, effectiveBaseDir);
        MergedObjectSchema mergedRoot = MergeObjectSchema(context, resolvedRoot, warnings);
        string? rootSummary = BuildSummary(resolvedRoot) ?? FormatSummaryText(input.DescriptionOverride);

        bool isNestedConfigDocument = mergedRoot.Properties.ContainsKey("$schema")
            && mergedRoot.Properties.ContainsKey("resources");

        RecordModel resourceRecord;
        if (isNestedConfigDocument)
        {
            resourceRecord = new RecordModel(
                targetNamespace,
                resourceName,
                rootSummary ?? $"Represents a <c>{NamingHelper.EscapeXmlText(input.ResourceType)}</c> resource instance.",
                [],
                ResourceTypeConstant: input.ResourceType,
                PropertiesRecordName: "DscConfigurationDocument",
                MetadataTypeName: metadataType,
                FriendAssembly: _options.FriendAssembly,
                HasNestedResources: true);

            AddSerializableType(context, $"{targetNamespace}.{resourceName}");
            AddSerializableType(context, $"DscTypedConfigurationDocument<{targetNamespace}.{resourceName}>");
        }
        else if (mergedRoot.Properties.Count == 0 && !mergedRoot.IsObjectSchema)
        {
            warnings.Add($"Root schema for '{input.ResourceType}' is not an object schema; mapping Properties to JsonElement.");
            resourceRecord = new RecordModel(
                targetNamespace,
                resourceName,
                rootSummary ?? $"Represents a <c>{NamingHelper.EscapeXmlText(input.ResourceType)}</c> resource instance.",
                [],
                ResourceTypeConstant: input.ResourceType,
                PropertiesRecordName: "JsonElement",
                MetadataTypeName: metadataType,
                FriendAssembly: _options.FriendAssembly,
                HasNestedResources: false);

            AddSerializableType(context, $"{targetNamespace}.{resourceName}");
            AddSerializableType(context, $"DscTypedConfigurationDocument<{targetNamespace}.{resourceName}>");
        }
        else
        {
            string propsName = NamingHelper.AllocateUniqueName(
                baseName.EndsWith("Properties", StringComparison.Ordinal) ? baseName : $"{baseName}Properties",
                _globalUsedTypeNames);

            string fullPropsName = $"{targetNamespace}.{propsName}";
            TypeRef rootPlaceholder = new(propsName, TypeKind.Record, IsValueType: false, targetNamespace, [fullPropsName]);
            context.DefCache["#"] = (rootPlaceholder, false);
            context.ActiveRefs.Add("#");
            foreach (string rootRef in rootRefs)
            {
                context.DefCache[rootRef] = (rootPlaceholder, false);
                context.ActiveRefs.Add(rootRef);
            }

            RecordModel propsRecord;
            try
            {
                propsRecord = BuildRecordModel(
                    context,
                    propsName,
                    mergedRoot,
                    rootSummary ?? $"Represents the properties of a <c>{NamingHelper.EscapeXmlText(input.ResourceType)}</c> resource instance.");
            }
            finally
            {
                context.ActiveRefs.Remove("#");
                foreach (string rootRef in rootRefs)
                {
                    context.ActiveRefs.Remove(rootRef);
                }
            }

            records.Add(propsRecord);

            AddSerializableType(context, fullPropsName);

            resourceRecord = new RecordModel(
                targetNamespace,
                resourceName,
                rootSummary ?? $"Represents a <c>{NamingHelper.EscapeXmlText(input.ResourceType)}</c> resource instance.",
                [],
                ResourceTypeConstant: input.ResourceType,
                PropertiesRecordName: propsName,
                MetadataTypeName: metadataType,
                FriendAssembly: _options.FriendAssembly,
                HasNestedResources: false);

            AddSerializableType(context, $"{targetNamespace}.{resourceName}");
            AddSerializableType(context, $"DscTypedConfigurationDocument<{targetNamespace}.{resourceName}>");
        }

        return new ResourcePlan(
            input.ResourceType,
            targetNamespace,
            subFolder,
            resourceRecord,
            records,
            enums,
            unions,
            serializableTypes,
            warnings);
    }

    private string ResolveNamespace(string? namespaceOverride, string defaultArea)
    {
        if (string.IsNullOrWhiteSpace(namespaceOverride))
        {
            return $"{_options.RootNamespace}.{defaultArea}";
        }

        string trimmed = namespaceOverride.Trim();
        if (trimmed.StartsWith('.'))
        {
            return $"{_options.RootNamespace}{trimmed}";
        }

        return trimmed.Contains('.', StringComparison.Ordinal)
            ? trimmed
            : $"{_options.RootNamespace}.{trimmed}";
    }

    private string ResolveSubFolder(string targetNamespace, string defaultArea)
    {
        if (targetNamespace.StartsWith($"{_options.RootNamespace}.", StringComparison.Ordinal))
        {
            string remainder = targetNamespace[(_options.RootNamespace.Length + 1)..];
            return remainder.Replace('.', Path.DirectorySeparatorChar);
        }

        return defaultArea;
    }

    private RecordModel BuildRecordModel(
        MappingContext context,
        string recordName,
        MergedObjectSchema objectSchema,
        string? summary)
    {
        List<PropertyModel> properties = [];
        HashSet<string> usedPropertyNames = new(StringComparer.Ordinal)
        {
            "EqualityContract"
        };

        foreach ((string jsonName, JsonElement propSchema) in objectSchema.Properties)
        {
            string basePropName = NamingHelper.ToPropertyName(jsonName);
            if (string.Equals(basePropName, recordName, StringComparison.Ordinal))
            {
                basePropName = $"{basePropName}Value";
            }

            string csharpName = NamingHelper.AllocateUniqueName(basePropName, usedPropertyNames);
            string typeHint = $"{StripPropertiesSuffix(recordName)}{csharpName}";

            bool isRequired = objectSchema.Required.Contains(jsonName);
            (TypeRef typeRef, bool schemaAllowsNull) = MapSchemaToType(
                context,
                propSchema,
                typeHint,
                pointerKey: null);

            bool isNullable = !isRequired || schemaAllowsNull;
            string? propSummary = BuildSummary(propSchema, out bool isReadOnly, out bool isWriteOnly);
            if (propSummary is null)
            {
                JsonElement resolvedProp = JsonPointerResolver.ResolveWithContext(
                    context.Root,
                    propSchema,
                    context.BaseDirectory,
                    context.ExternalSchemas,
                    out _,
                    out _,
                    out _,
                    out _,
                    warnings: null);
                if (resolvedProp.ValueKind == JsonValueKind.Object)
                {
                    propSummary = BuildSummary(resolvedProp, out bool targetReadOnly, out bool targetWriteOnly);
                    isReadOnly |= targetReadOnly;
                    isWriteOnly |= targetWriteOnly;
                }
            }

            properties.Add(new PropertyModel(
                jsonName,
                csharpName,
                typeRef,
                IsRequired: isRequired,
                IsNullable: isNullable,
                Summary: propSummary,
                IsExtensionData: false,
                IsReadOnly: isReadOnly,
                IsWriteOnly: isWriteOnly));
        }

        if (objectSchema.HasOpenAdditionalProperties)
        {
            string extName = NamingHelper.AllocateUniqueName("ExtensionData", usedPropertyNames);
            TypeRef extType = new(
                "Dictionary<string, JsonElement>",
                TypeKind.Dictionary,
                IsValueType: false);
            properties.Add(new PropertyModel(
                string.Empty,
                extName,
                extType,
                IsRequired: false,
                IsNullable: true,
                Summary: "Gets or sets additional custom properties not explicitly modeled by the schema.",
                IsExtensionData: true));
        }

        return new RecordModel(
            context.Namespace,
            recordName,
            summary,
            properties);
    }

    private (TypeRef Type, bool AllowsNull) MapSchemaToType(
        MappingContext context,
        JsonElement schema,
        string nameHint,
        string? pointerKey,
        bool inheritedAllowsNull = false)
    {
        if (schema.ValueKind is JsonValueKind.True or JsonValueKind.False or JsonValueKind.Undefined)
        {
            return (JsonElementType(), false);
        }

        string? directRef = null;
        if (schema.ValueKind == JsonValueKind.Object
            && schema.TryGetProperty("$ref", out JsonElement refEl)
            && refEl.ValueKind == JsonValueKind.String)
        {
            directRef = refEl.GetString();
            if (directRef is not null && context.DefCache.TryGetValue(directRef, out (TypeRef Type, bool AllowsNull) cached))
            {
                return cached;
            }
        }

        JsonElement resolved = JsonPointerResolver.ResolveWithContext(
            context.Root,
            schema,
            context.BaseDirectory,
            context.ExternalSchemas,
            out string? defLeafName,
            out IReadOnlyList<string> traversedRefs,
            out JsonElement targetRoot,
            out string? targetBaseDir,
            context.Warnings);
        if (resolved.ValueKind == JsonValueKind.Undefined)
        {
            return (JsonElementType(), false);
        }

        MappingContext targetContext = context.WithDocument(targetRoot, targetBaseDir);
        string? canonicalDirectRef = traversedRefs.Count > 0 ? traversedRefs[0] : directRef;

        foreach (string traversedRef in traversedRefs)
        {
            if (context.DefCache.TryGetValue(traversedRef, out (TypeRef Type, bool AllowsNull) cached))
            {
                return cached;
            }
        }

        foreach (string traversedRef in traversedRefs)
        {
            if (context.ActiveRefs.Contains(traversedRef))
            {
                context.Warnings.Add($"Recursive $ref '{traversedRef}' mapped to JsonElement.");
                return (JsonElementType(), false);
            }
        }

        string effectiveHint = defLeafName is not null
            ? NamingHelper.ToPascalCase(defLeafName, nameHint)
            : nameHint;

        if (resolved.ValueKind != JsonValueKind.Object)
        {
            return (JsonElementType(), false);
        }

        List<string>? pushedRefs = null;
        foreach (string traversedRef in traversedRefs)
        {
            if (context.ActiveRefs.Add(traversedRef))
            {
                pushedRefs ??= [];
                pushedRefs.Add(traversedRef);
            }
        }

        try
        {
            (TypeRef Type, bool AllowsNull) mapped = MapResolvedObjectSchema(
                targetContext,
                resolved,
                effectiveHint,
                canonicalDirectRef,
                pointerKey,
                inheritedAllowsNull);

            if (pushedRefs is not null)
            {
                foreach (string traversedRef in pushedRefs)
                {
                    context.DefCache[traversedRef] = mapped;
                }
            }

            return mapped;
        }
        finally
        {
            if (pushedRefs is not null)
            {
                foreach (string traversedRef in pushedRefs)
                {
                    context.ActiveRefs.Remove(traversedRef);
                }
            }
        }
    }

    private (TypeRef Type, bool AllowsNull) MapResolvedObjectSchema(
        MappingContext context,
        JsonElement resolved,
        string effectiveHint,
        string? directRef,
        string? pointerKey,
        bool inheritedAllowsNull)
    {
        // Check nullable or single-branch anyOf / oneOf wrappers: [nonNull, { type: "null" }] or [single]
        if (TryUnwrapSingleNonNullCombinator(context, resolved, out JsonElement nonNullBranch, out bool combinatorAllowsNull))
        {
            (TypeRef innerType, bool innerAllowsNull) = MapSchemaToType(
                context,
                nonNullBranch,
                effectiveHint,
                directRef ?? pointerKey,
                inheritedAllowsNull: inheritedAllowsNull || combinatorAllowsNull);
            return (innerType, innerAllowsNull || combinatorAllowsNull);
        }

        // Check oneOf / anyOf discriminated unions, string-literal enums, or homogeneous primitive branches
        if (TryGetCombinatorArray(resolved, "oneOf", out JsonElement unionBranches)
            || TryGetCombinatorArray(resolved, "anyOf", out unionBranches))
        {
            if (TryMapUnion(
                context,
                resolved,
                unionBranches,
                effectiveHint,
                directRef ?? pointerKey,
                inheritedAllowsNull: directRef is null && inheritedAllowsNull,
                out TypeRef? unionType,
                out bool unionAllowsNull))
            {
                return (unionType!, unionAllowsNull);
            }

            context.Warnings.Add($"Complex union schema for '{effectiveHint}' mapped to JsonElement.");
            return (JsonElementType(), unionAllowsNull);
        }

        // Check allOf merging (including single-branch or non-object allOf wrappers)
        if (resolved.TryGetProperty("allOf", out JsonElement allOfEl) && allOfEl.ValueKind == JsonValueKind.Array)
        {
            MergedObjectSchema merged = MergeObjectSchema(context, resolved, context.Warnings);
            if (merged.Properties.Count > 0)
            {
                return CreateObjectRecordType(
                    context,
                    resolved,
                    merged,
                    effectiveHint,
                    directRef ?? pointerKey,
                    cacheAllowsNull: directRef is null && inheritedAllowsNull);
            }

            if (TryMapNonObjectAllOf(context, allOfEl, effectiveHint, directRef ?? pointerKey, inheritedAllowsNull, out (TypeRef Type, bool AllowsNull) allOfMapped))
            {
                return allOfMapped;
            }
        }

        // Check string enum
        if (resolved.TryGetProperty("enum", out JsonElement enumEl)
            && enumEl.ValueKind == JsonValueKind.Array
            && enumEl.EnumerateArray().All(static item => item.ValueKind == JsonValueKind.String))
        {
            TypeRef enumRef = CreateStringEnumType(
                context,
                resolved,
                enumEl,
                effectiveHint,
                directRef ?? pointerKey,
                cacheAllowsNull: directRef is null && inheritedAllowsNull);
            return (enumRef, false);
        }

        // Check type property
        bool allowsNull = false;
        string? primaryType = ExtractPrimaryType(resolved, ref allowsNull);

        if (primaryType is null && (resolved.TryGetProperty("properties", out _) || resolved.TryGetProperty("additionalProperties", out _)))
        {
            primaryType = "object";
        }
        else if (primaryType is null && resolved.TryGetProperty("items", out _))
        {
            primaryType = "array";
        }

        bool effectiveCacheAllowsNull = allowsNull || (directRef is null && inheritedAllowsNull);

        return primaryType switch
        {
            "string" => (new TypeRef("string", TypeKind.Primitive, IsValueType: false), allowsNull),
            "boolean" => (new TypeRef("bool", TypeKind.ValueType, IsValueType: true), allowsNull),
            "number" => (new TypeRef("double", TypeKind.ValueType, IsValueType: true), allowsNull),
            "integer" => (MapIntegerType(resolved), allowsNull),
            "array" => (MapArrayType(context, resolved, effectiveHint), allowsNull),
            "object" => (MapObjectType(context, resolved, effectiveHint, directRef ?? pointerKey, effectiveCacheAllowsNull), allowsNull),
            "null" => (JsonElementType(), true),
            _ => (JsonElementType(), allowsNull)
        };
    }

    private (TypeRef Type, bool AllowsNull) CreateObjectRecordType(
        MappingContext context,
        JsonElement rawSchema,
        MergedObjectSchema merged,
        string effectiveHint,
        string? cacheKey,
        bool cacheAllowsNull = false)
    {
        if (merged.Properties.ContainsKey("$schema") && merged.Properties.ContainsKey("resources"))
        {
            return (new TypeRef("DscConfigurationDocument", TypeKind.ExternalDocument, IsValueType: false), false);
        }

        string recordName = NamingHelper.AllocateUniqueName(effectiveHint, context.GlobalUsedTypeNames);
        string fullTypeName = $"{context.Namespace}.{recordName}";
        TypeRef placeholder = new(recordName, TypeKind.Record, IsValueType: false, context.Namespace, [fullTypeName]);

        bool addedActiveRef = false;
        if (cacheKey is not null)
        {
            context.DefCache[cacheKey] = (placeholder, cacheAllowsNull);
            addedActiveRef = context.ActiveRefs.Add(cacheKey);
        }

        try
        {
            RecordModel record = BuildRecordModel(context, recordName, merged, BuildSummary(rawSchema));
            context.Records.Add(record);
            AddSerializableType(context, fullTypeName);
            return (placeholder, false);
        }
        finally
        {
            if (addedActiveRef)
            {
                context.ActiveRefs.Remove(cacheKey!);
            }
        }
    }

    private TypeRef MapObjectType(
        MappingContext context,
        JsonElement schema,
        string effectiveHint,
        string? cacheKey,
        bool cacheAllowsNull)
    {
        MergedObjectSchema merged = MergeObjectSchema(context, schema, context.Warnings);
        if (merged.Properties.Count > 0)
        {
            return CreateObjectRecordType(context, schema, merged, effectiveHint, cacheKey, cacheAllowsNull).Type;
        }

        if (schema.TryGetProperty("additionalProperties", out JsonElement additional)
            && additional.ValueKind == JsonValueKind.Object)
        {
            (TypeRef valueType, bool valueAllowsNull) = MapSchemaToType(
                context,
                additional,
                $"{effectiveHint}Value",
                pointerKey: null);
            string formattedValue = valueType.FormatType(valueAllowsNull);
            string qualifiedValue = FormatQualifiedTypeForTypeof(valueType, valueAllowsNull);
            string dictType = $"IReadOnlyDictionary<string, {formattedValue}>";
            string qualifiedDictType = $"IReadOnlyDictionary<string, {qualifiedValue}>";
            AddSerializableType(context, qualifiedDictType);
            return new TypeRef(
                dictType,
                TypeKind.Dictionary,
                IsValueType: false,
                RequiredSerializableTypes: [qualifiedDictType],
                ElementType: valueType,
                ElementIsNullable: valueAllowsNull);
        }

        return JsonElementType();
    }

    private TypeRef MapArrayType(MappingContext context, JsonElement schema, string effectiveHint)
    {
        if (!schema.TryGetProperty("items", out JsonElement itemsSchema) || itemsSchema.ValueKind == JsonValueKind.False)
        {
            const string fallbackList = "IReadOnlyList<JsonElement>";
            AddSerializableType(context, fallbackList);
            return new TypeRef(
                fallbackList,
                TypeKind.Collection,
                IsValueType: false,
                RequiredSerializableTypes: [fallbackList],
                ElementType: JsonElementType(),
                ElementIsNullable: false);
        }

        string itemHint = SingularizeHint(effectiveHint);
        (TypeRef itemType, bool itemAllowsNull) = MapSchemaToType(context, itemsSchema, itemHint, pointerKey: null);
        string elementTypeName = itemType.FormatType(itemAllowsNull);
        string qualifiedElementTypeName = FormatQualifiedTypeForTypeof(itemType, itemAllowsNull);
        string listType = $"IReadOnlyList<{elementTypeName}>";
        string qualifiedListType = $"IReadOnlyList<{qualifiedElementTypeName}>";
        AddSerializableType(context, qualifiedListType);
        return new TypeRef(
            listType,
            TypeKind.Collection,
            IsValueType: false,
            RequiredSerializableTypes: [qualifiedListType],
            ElementType: itemType,
            ElementIsNullable: itemAllowsNull);
    }

    private static string FormatQualifiedTypeForTypeof(TypeRef typeRef, bool isNullable)
    {
        if (typeRef.Kind == TypeKind.Collection && typeRef.ElementType is not null)
        {
            return $"IReadOnlyList<{FormatQualifiedTypeForTypeof(typeRef.ElementType, typeRef.ElementIsNullable)}>";
        }

        if (typeRef.Kind == TypeKind.Dictionary && typeRef.ElementType is not null)
        {
            string prefix = typeRef.CSharpTypeName.StartsWith("Dictionary<", StringComparison.Ordinal)
                ? "Dictionary"
                : "IReadOnlyDictionary";
            return $"{prefix}<string, {FormatQualifiedTypeForTypeof(typeRef.ElementType, typeRef.ElementIsNullable)}>";
        }

        string baseName = typeRef.TargetNamespace is not null
            ? $"{typeRef.TargetNamespace}.{typeRef.CSharpTypeName}"
            : typeRef.CSharpTypeName;
        // Nullable reference types cannot appear inside typeof(...); only nullable value types need '?'.
        return isNullable && typeRef.IsValueType && !baseName.EndsWith('?')
            ? $"{baseName}?"
            : baseName;
    }

    private static TypeRef CreateStringEnumType(
        MappingContext context,
        JsonElement schema,
        JsonElement enumArray,
        string effectiveHint,
        string? cacheKey,
        bool cacheAllowsNull)
    {
        string enumName = NamingHelper.AllocateUniqueName(effectiveHint, context.GlobalUsedTypeNames);
        List<EnumMemberModel> members = [];
        HashSet<string> usedMemberNames = new(StringComparer.Ordinal);

        List<string?>? enumDescriptions = null;
        if (schema.TryGetProperty("enumDescriptions", out JsonElement descArray) && descArray.ValueKind == JsonValueKind.Array)
        {
            enumDescriptions = [];
            foreach (JsonElement descItem in descArray.EnumerateArray())
            {
                enumDescriptions.Add(descItem.ValueKind == JsonValueKind.String ? FormatSummaryText(descItem.GetString()) : null);
            }
        }

        int idx = 0;
        foreach (JsonElement item in enumArray.EnumerateArray())
        {
            string rawValue = item.GetString() ?? string.Empty;
            string memberName = NamingHelper.AllocateUniqueName(
                NamingHelper.ToPascalCase(rawValue, fallback: "Empty"),
                usedMemberNames);

            string? memberSummary = enumDescriptions is not null && idx < enumDescriptions.Count
                ? enumDescriptions[idx]
                : null;
            members.Add(new EnumMemberModel(
                rawValue,
                memberName,
                memberSummary ?? $"Represents the <c>{NamingHelper.EscapeXmlText(rawValue)}</c> value."));
            idx++;
        }

        EnumModel model = new(
            context.Namespace,
            enumName,
            BuildSummary(schema) ?? $"Enumerates allowed values for {enumName}.",
            members);

        context.Enums.Add(model);
        string fullTypeName = $"{context.Namespace}.{enumName}";
        AddSerializableType(context, fullTypeName);

        TypeRef typeRef = new(enumName, TypeKind.Enum, IsValueType: true, context.Namespace, [fullTypeName]);
        if (cacheKey is not null)
        {
            context.DefCache[cacheKey] = (typeRef, cacheAllowsNull);
        }

        return typeRef;
    }

    private bool TryMapNonObjectAllOf(
        MappingContext context,
        JsonElement allOfEl,
        string effectiveHint,
        string? cacheKey,
        bool inheritedAllowsNull,
        out (TypeRef Type, bool AllowsNull) mapped)
    {
        mapped = default;
        List<JsonElement> meaningfulBranches = [];
        foreach (JsonElement sub in allOfEl.EnumerateArray())
        {
            if (sub.ValueKind == JsonValueKind.Object)
            {
                meaningfulBranches.Add(sub);
            }
        }

        if (meaningfulBranches.Count == 1)
        {
            mapped = MapSchemaToType(context, meaningfulBranches[0], effectiveHint, cacheKey, inheritedAllowsNull);
            return mapped.Type.Kind != TypeKind.JsonElement;
        }

        // If one branch carries $ref / type / enum / oneOf / anyOf and others only refine constraints (e.g. description/minLength)
        JsonElement? typedBranch = null;
        foreach (JsonElement branch in meaningfulBranches)
        {
            if (branch.TryGetProperty("$ref", out _)
                || branch.TryGetProperty("type", out _)
                || branch.TryGetProperty("enum", out _)
                || branch.TryGetProperty("oneOf", out _)
                || branch.TryGetProperty("anyOf", out _))
            {
                if (typedBranch is not null)
                {
                    return false;
                }

                typedBranch = branch;
            }
        }

        if (typedBranch is { } selected)
        {
            mapped = MapSchemaToType(context, selected, effectiveHint, cacheKey, inheritedAllowsNull);
            return mapped.Type.Kind != TypeKind.JsonElement;
        }

        return false;
    }

    private bool TryMapUnion(
        MappingContext context,
        JsonElement parentSchema,
        JsonElement branchesArray,
        string effectiveHint,
        string? cacheKey,
        bool inheritedAllowsNull,
        out TypeRef? unionType,
        out bool allowsNull)
    {
        unionType = null;
        allowsNull = false;
        List<(JsonElement Branch, MappingContext BranchContext)> branches = [];
        bool hasNonObjectBranch = false;
        foreach (JsonElement branch in branchesArray.EnumerateArray())
        {
            JsonElement resolvedBranch = JsonPointerResolver.ResolveWithContext(
                context.Root,
                branch,
                context.BaseDirectory,
                context.ExternalSchemas,
                out _,
                out _,
                out JsonElement branchRoot,
                out string? branchBaseDir,
                context.Warnings);
            if (resolvedBranch.ValueKind != JsonValueKind.Object)
            {
                hasNonObjectBranch = true;
                continue;
            }

            if (IsNullSchema(resolvedBranch))
            {
                allowsNull = true;
                continue;
            }

            branches.Add((resolvedBranch, context.WithDocument(branchRoot, branchBaseDir)));
        }

        if (hasNonObjectBranch || branches.Count < 2)
        {
            return false;
        }

        // Check if every branch contributes string literals (const or string enum)
        List<(string Literal, string? Summary)> literalEntries = [];
        HashSet<string> seenLiterals = new(StringComparer.Ordinal);
        bool allStringLiterals = true;
        foreach ((JsonElement branch, _) in branches)
        {
            if (TryExtractStringLiterals(branch, out IReadOnlyList<(string Literal, string? Summary)> extracted))
            {
                foreach ((string literal, string? summary) in extracted)
                {
                    if (seenLiterals.Add(literal))
                    {
                        literalEntries.Add((literal, summary));
                    }
                }
            }
            else
            {
                allStringLiterals = false;
                break;
            }
        }

        if (allStringLiterals && literalEntries.Count > 0)
        {
            string enumName = NamingHelper.AllocateUniqueName(effectiveHint, context.GlobalUsedTypeNames);
            HashSet<string> usedMemberNames = new(StringComparer.Ordinal);
            List<EnumMemberModel> members = [];
            foreach ((string literal, string? summary) in literalEntries)
            {
                string memberName = NamingHelper.AllocateUniqueName(
                    NamingHelper.ToPascalCase(literal, "Empty"),
                    usedMemberNames);
                members.Add(new EnumMemberModel(
                    literal,
                    memberName,
                    summary ?? $"Represents the <c>{NamingHelper.EscapeXmlText(literal)}</c> value."));
            }

            context.Enums.Add(new EnumModel(
                context.Namespace,
                enumName,
                BuildSummary(parentSchema) ?? $"Enumerates allowed values for {enumName}.",
                members));
            string fullEnum = $"{context.Namespace}.{enumName}";
            AddSerializableType(context, fullEnum);
            unionType = new TypeRef(enumName, TypeKind.Enum, IsValueType: true, context.Namespace, [fullEnum]);
            if (cacheKey is not null)
            {
                context.DefCache[cacheKey] = (unionType, allowsNull || inheritedAllowsNull);
            }

            return true;
        }

        // Check if all branches map to the same scalar primitive (e.g. extensible string enum: oneOf [enum, {type: string}])
        if (TryMapHomogeneousScalarUnion(branches, out TypeRef? scalarType))
        {
            unionType = scalarType;
            if (cacheKey is not null)
            {
                context.DefCache[cacheKey] = (unionType!, allowsNull || inheritedAllowsNull);
            }

            return true;
        }

        // Check if every branch is either a string literal OR a single-property tagged object
        string baseUnionName = NamingHelper.AllocateUniqueName(effectiveHint, context.GlobalUsedTypeNames);
        string converterName = NamingHelper.AllocateUniqueName($"{baseUnionName}JsonConverter", context.GlobalUsedTypeNames);

        List<UnionVariantModel> variants = [];
        HashSet<string> usedJsonKeys = new(StringComparer.Ordinal);

        foreach ((JsonElement branch, MappingContext branchContext) in branches)
        {
            if (TryGetSingleStringLiteral(branch, out string? literal))
            {
                if (!usedJsonKeys.Add($"str:{literal}"))
                {
                    return false;
                }

                string variantName = NamingHelper.AllocateUniqueName(
                    $"{baseUnionName}{NamingHelper.ToPascalCase(literal!, "Literal")}",
                    context.GlobalUsedTypeNames);
                variants.Add(new UnionVariantModel(
                    UnionVariantKind.StringLiteral,
                    literal!,
                    variantName,
                    PayloadType: null,
                    PayloadIsNullable: false,
                    Summary: BuildSummary(branch) ?? $"Represents the <c>{NamingHelper.EscapeXmlText(literal!)}</c> variant of <see cref=\"{baseUnionName}\"/>."));
                continue;
            }

            if (TryGetSinglePropertyObject(branchContext, branch, out string? tagKey, out JsonElement payloadSchema))
            {
                if (!usedJsonKeys.Add($"obj:{tagKey}"))
                {
                    return false;
                }

                string tagPascal = NamingHelper.ToPascalCase(tagKey!, "Variant");
                string variantName = NamingHelper.AllocateUniqueName($"{baseUnionName}{tagPascal}", context.GlobalUsedTypeNames);
                (TypeRef payloadType, bool payloadNullable) = MapSchemaToType(
                    branchContext,
                    payloadSchema,
                    $"{baseUnionName}{tagPascal}Value",
                    pointerKey: null);

                variants.Add(new UnionVariantModel(
                    UnionVariantKind.TaggedObject,
                    tagKey!,
                    variantName,
                    payloadType,
                    payloadNullable,
                    Summary: BuildSummary(branch) ?? $"Represents a <c>{NamingHelper.EscapeXmlText(tagKey!)}</c> variant of <see cref=\"{baseUnionName}\"/>."));
                continue;
            }

            return false;
        }

        UnionModel unionModel = new(
            context.Namespace,
            baseUnionName,
            converterName,
            BuildSummary(parentSchema) ?? $"Discriminated union representing <c>{baseUnionName}</c>.",
            variants);

        context.Unions.Add(unionModel);
        string fullUnionName = $"{context.Namespace}.{baseUnionName}";
        AddSerializableType(context, fullUnionName);
        foreach (UnionVariantModel variant in variants)
        {
            AddSerializableType(context, $"{context.Namespace}.{variant.RecordName}");
            if (variant.PayloadType is not null)
            {
                bool needsTypeInfo = variant.PayloadIsNullable
                    || variant.PayloadType.CSharpTypeName is not ("string" or "bool" or "int" or "uint" or "long" or "ulong" or "double" or "byte" or "JsonElement");

                if (needsTypeInfo)
                {
                    AddSerializableType(context, FormatQualifiedTypeForTypeof(variant.PayloadType, variant.PayloadIsNullable));
                }

                if (variant.PayloadType.RequiredSerializableTypes is not null)
                {
                    foreach (string dep in variant.PayloadType.RequiredSerializableTypes)
                    {
                        AddSerializableType(context, dep);
                    }
                }
            }
        }

        unionType = new TypeRef(baseUnionName, TypeKind.Union, IsValueType: false, context.Namespace, [fullUnionName]);
        if (cacheKey is not null)
        {
            context.DefCache[cacheKey] = (unionType, allowsNull || inheritedAllowsNull);
        }

        return true;
    }

    private static bool TryGetSingleStringLiteral(JsonElement schema, out string? literal)
    {
        literal = null;
        if (schema.TryGetProperty("const", out JsonElement constEl) && constEl.ValueKind == JsonValueKind.String)
        {
            literal = constEl.GetString();
            return literal is not null;
        }

        if (schema.TryGetProperty("enum", out JsonElement enumEl)
            && enumEl.ValueKind == JsonValueKind.Array
            && enumEl.GetArrayLength() == 1)
        {
            JsonElement first = enumEl[0];
            if (first.ValueKind == JsonValueKind.String)
            {
                literal = first.GetString();
                return literal is not null;
            }
        }

        return false;
    }

    private static bool TryExtractStringLiterals(JsonElement schema, out IReadOnlyList<(string Literal, string? Summary)> literals)
    {
        if (TryGetSingleStringLiteral(schema, out string? single))
        {
            literals = [(single!, BuildSummary(schema))];
            return true;
        }

        if (schema.TryGetProperty("enum", out JsonElement enumEl)
            && enumEl.ValueKind == JsonValueKind.Array
            && enumEl.GetArrayLength() > 0
            && enumEl.EnumerateArray().All(static item => item.ValueKind == JsonValueKind.String))
        {
            List<string?>? descriptions = null;
            if (schema.TryGetProperty("enumDescriptions", out JsonElement descArray) && descArray.ValueKind == JsonValueKind.Array)
            {
                descriptions = [];
                foreach (JsonElement descItem in descArray.EnumerateArray())
                {
                    descriptions.Add(descItem.ValueKind == JsonValueKind.String ? FormatSummaryText(descItem.GetString()) : null);
                }
            }

            List<(string, string?)> list = [];
            int idx = 0;
            foreach (JsonElement item in enumEl.EnumerateArray())
            {
                string? desc = descriptions is not null && idx < descriptions.Count ? descriptions[idx] : null;
                list.Add((item.GetString()!, desc));
                idx++;
            }

            literals = list;
            return true;
        }

        literals = [];
        return false;
    }

    private static bool TryMapHomogeneousScalarUnion(
        IReadOnlyList<(JsonElement Branch, MappingContext BranchContext)> branches,
        out TypeRef? scalarType)
    {
        scalarType = null;
        string? commonPrimitive = null;
        foreach ((JsonElement branch, _) in branches)
        {
            string? branchKind = GetScalarBranchKind(branch);
            if (branchKind is null)
            {
                return false;
            }

            if (commonPrimitive is null)
            {
                commonPrimitive = branchKind;
            }
            else if (!string.Equals(commonPrimitive, branchKind, StringComparison.Ordinal))
            {
                if ((commonPrimitive == "integer" && branchKind == "number")
                    || (commonPrimitive == "number" && branchKind == "integer"))
                {
                    commonPrimitive = "number";
                }
                else
                {
                    return false;
                }
            }
        }

        scalarType = commonPrimitive switch
        {
            "string" => new TypeRef("string", TypeKind.Primitive, IsValueType: false),
            "boolean" => new TypeRef("bool", TypeKind.ValueType, IsValueType: true),
            "integer" => new TypeRef("long", TypeKind.ValueType, IsValueType: true),
            "number" => new TypeRef("double", TypeKind.ValueType, IsValueType: true),
            _ => null
        };
        return scalarType is not null;
    }

    private static string? GetScalarBranchKind(JsonElement branch)
    {
        if (TryGetSingleStringLiteral(branch, out _))
        {
            return "string";
        }

        if (branch.TryGetProperty("enum", out JsonElement enumEl) && enumEl.ValueKind == JsonValueKind.Array && enumEl.GetArrayLength() > 0)
        {
            if (enumEl.EnumerateArray().All(static item => item.ValueKind == JsonValueKind.String))
            {
                return "string";
            }

            if (enumEl.EnumerateArray().All(static item => item.ValueKind == JsonValueKind.Number))
            {
                return "number";
            }
        }

        if (branch.TryGetProperty("const", out JsonElement constEl))
        {
            return constEl.ValueKind switch
            {
                JsonValueKind.String => "string",
                JsonValueKind.True or JsonValueKind.False => "boolean",
                JsonValueKind.Number => "integer",
                _ => null
            };
        }

        bool dummyNull = false;
        string? primary = ExtractPrimaryType(branch, ref dummyNull);
        return primary is "string" or "boolean" or "integer" or "number" ? primary : null;
    }

    private static bool TryGetSinglePropertyObject(
        MappingContext context,
        JsonElement branch,
        out string? propertyKey,
        out JsonElement payloadSchema)
    {
        propertyKey = null;
        payloadSchema = default;

        MergedObjectSchema merged = MergeObjectSchema(context, branch, warnings: null);
        if (merged.Properties.Count != 1)
        {
            return false;
        }

        foreach ((string key, JsonElement propSchema) in merged.Properties)
        {
            propertyKey = key;
            payloadSchema = propSchema;
            return true;
        }

        return false;
    }

    private static TypeRef MapIntegerType(JsonElement schema)
    {
        string? format = schema.TryGetProperty("format", out JsonElement formatEl) && formatEl.ValueKind == JsonValueKind.String
            ? formatEl.GetString()
            : null;

        if (string.Equals(format, "uint32", StringComparison.OrdinalIgnoreCase))
        {
            return new TypeRef("uint", TypeKind.ValueType, IsValueType: true);
        }

        if (string.Equals(format, "uint64", StringComparison.OrdinalIgnoreCase))
        {
            return new TypeRef("ulong", TypeKind.ValueType, IsValueType: true);
        }

        if (string.Equals(format, "int64", StringComparison.OrdinalIgnoreCase))
        {
            return new TypeRef("long", TypeKind.ValueType, IsValueType: true);
        }

        if (string.Equals(format, "uint8", StringComparison.OrdinalIgnoreCase))
        {
            return new TypeRef("byte", TypeKind.ValueType, IsValueType: true);
        }

        decimal? min = TryGetDecimal(schema, "minimum");
        decimal? max = TryGetDecimal(schema, "maximum");

        if (min is >= 0 and <= byte.MaxValue && max is >= 0 and <= byte.MaxValue)
        {
            return new TypeRef("byte", TypeKind.ValueType, IsValueType: true);
        }

        if (min is >= 0 && max > int.MaxValue)
        {
            return max <= uint.MaxValue
                ? new TypeRef("uint", TypeKind.ValueType, IsValueType: true)
                : new TypeRef("ulong", TypeKind.ValueType, IsValueType: true);
        }

        if (max > int.MaxValue || min < int.MinValue)
        {
            return new TypeRef("long", TypeKind.ValueType, IsValueType: true);
        }

        return new TypeRef("int", TypeKind.ValueType, IsValueType: true);
    }

    private static decimal? TryGetDecimal(JsonElement schema, string propertyName)
    {
        if (schema.TryGetProperty(propertyName, out JsonElement el)
            && el.ValueKind == JsonValueKind.Number
            && el.TryGetDecimal(out decimal value))
        {
            return value;
        }

        return null;
    }

    private static MergedObjectSchema MergeObjectSchema(
        MappingContext context,
        JsonElement schema,
        IList<string>? warnings)
    {
        Dictionary<string, JsonElement> properties = new(StringComparer.Ordinal);
        HashSet<string> required = new(StringComparer.Ordinal);
        bool isObjectSchema = false;
        bool hasOpenAdditionalProperties = false;

        MergeInto(context, schema, properties, required, ref isObjectSchema, ref hasOpenAdditionalProperties, new HashSet<string>(StringComparer.Ordinal), warnings);
        return new MergedObjectSchema(properties, required, isObjectSchema, hasOpenAdditionalProperties);
    }

    private static void MergeInto(
        MappingContext context,
        JsonElement schema,
        Dictionary<string, JsonElement> properties,
        HashSet<string> required,
        ref bool isObjectSchema,
        ref bool hasOpenAdditionalProperties,
        HashSet<string> visitedPointers,
        IList<string>? warnings)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (schema.TryGetProperty("$ref", out JsonElement refEl) && refEl.ValueKind == JsonValueKind.String)
        {
            string pointer = refEl.GetString()!;
            string visitKey = $"{context.BaseDirectory ?? string.Empty}|{pointer}";
            if (!visitedPointers.Add(visitKey))
            {
                return;
            }

            if (JsonPointerResolver.TryResolveReference(
                context.Root,
                context.BaseDirectory,
                context.ExternalSchemas,
                pointer,
                out JsonElement target,
                out JsonElement targetRoot,
                out string? targetBaseDir,
                out _))
            {
                MergeInto(
                    context.WithDocument(targetRoot, targetBaseDir),
                    target,
                    properties,
                    required,
                    ref isObjectSchema,
                    ref hasOpenAdditionalProperties,
                    visitedPointers,
                    warnings);
            }
            else
            {
                warnings?.Add($"Could not resolve $ref '{pointer}' during allOf/object merge.");
            }

            return;
        }

        if (schema.TryGetProperty("type", out JsonElement typeEl))
        {
            if (typeEl.ValueKind == JsonValueKind.String && string.Equals(typeEl.GetString(), "object", StringComparison.Ordinal))
            {
                isObjectSchema = true;
            }
            else if (typeEl.ValueKind == JsonValueKind.Array
                && typeEl.EnumerateArray().Any(static t => t.ValueKind == JsonValueKind.String && string.Equals(t.GetString(), "object", StringComparison.Ordinal)))
            {
                isObjectSchema = true;
            }
        }

        if (schema.TryGetProperty("properties", out JsonElement propsEl) && propsEl.ValueKind == JsonValueKind.Object)
        {
            isObjectSchema = true;
            foreach (JsonProperty prop in propsEl.EnumerateObject())
            {
                properties[prop.Name] = prop.Value;
            }
        }

        if (schema.TryGetProperty("required", out JsonElement reqEl) && reqEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in reqEl.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { } name)
                {
                    required.Add(name);
                }
            }
        }

        if (schema.TryGetProperty("additionalProperties", out JsonElement additionalEl)
            && additionalEl.ValueKind is JsonValueKind.True or JsonValueKind.Object)
        {
            isObjectSchema = true;
            hasOpenAdditionalProperties = true;
        }

        if (schema.TryGetProperty("allOf", out JsonElement allOfEl) && allOfEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement sub in allOfEl.EnumerateArray())
            {
                MergeInto(context, sub, properties, required, ref isObjectSchema, ref hasOpenAdditionalProperties, visitedPointers, warnings);
            }
        }
    }

    private static bool TryUnwrapSingleNonNullCombinator(
        MappingContext context,
        JsonElement schema,
        out JsonElement nonNullBranch,
        out bool allowsNull)
    {
        nonNullBranch = default;
        allowsNull = false;
        if (!TryGetCombinatorArray(schema, "anyOf", out JsonElement array)
            && !TryGetCombinatorArray(schema, "oneOf", out array))
        {
            return false;
        }

        List<JsonElement> nonNullBranches = [];
        foreach (JsonElement item in array.EnumerateArray())
        {
            JsonElement resolved = JsonPointerResolver.ResolveWithContext(
                context.Root,
                item,
                context.BaseDirectory,
                context.ExternalSchemas,
                out _,
                out _,
                out _,
                out _,
                warnings: null);
            if (resolved.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (IsNullSchema(resolved))
            {
                allowsNull = true;
            }
            else
            {
                nonNullBranches.Add(item);
            }
        }

        if (nonNullBranches.Count == 1)
        {
            nonNullBranch = nonNullBranches[0];
            return true;
        }

        return false;
    }

    private static bool TryGetCombinatorArray(JsonElement schema, string keyword, out JsonElement array)
    {
        if (schema.TryGetProperty(keyword, out array) && array.ValueKind == JsonValueKind.Array)
        {
            return true;
        }

        array = default;
        return false;
    }

    private static bool IsNullSchema(JsonElement schema)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (schema.TryGetProperty("type", out JsonElement typeEl)
            && typeEl.ValueKind == JsonValueKind.String
            && string.Equals(typeEl.GetString(), "null", StringComparison.Ordinal))
        {
            return true;
        }

        if (schema.TryGetProperty("const", out JsonElement constEl) && constEl.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        return schema.TryGetProperty("enum", out JsonElement enumEl)
            && enumEl.ValueKind == JsonValueKind.Array
            && enumEl.GetArrayLength() == 1
            && enumEl[0].ValueKind == JsonValueKind.Null;
    }

    private static string? ExtractPrimaryType(JsonElement schema, ref bool allowsNull)
    {
        if (!schema.TryGetProperty("type", out JsonElement typeEl))
        {
            return null;
        }

        if (typeEl.ValueKind == JsonValueKind.String)
        {
            string? val = typeEl.GetString();
            if (string.Equals(val, "null", StringComparison.Ordinal))
            {
                allowsNull = true;
            }

            return val;
        }

        if (typeEl.ValueKind == JsonValueKind.Array)
        {
            string? nonNullType = null;
            foreach (JsonElement item in typeEl.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                string? value = item.GetString();
                if (string.Equals(value, "null", StringComparison.Ordinal))
                {
                    allowsNull = true;
                }
                else
                {
                    nonNullType ??= value;
                }
            }

            return nonNullType;
        }

        return null;
    }

    private static string? BuildSummary(JsonElement schema)
        => BuildSummary(schema, out _, out _);

    private static string? BuildSummary(JsonElement schema, out bool isReadOnly, out bool isWriteOnly)
    {
        isReadOnly = schema.ValueKind == JsonValueKind.Object
            && schema.TryGetProperty("readOnly", out JsonElement ro)
            && ro.ValueKind == JsonValueKind.True;

        isWriteOnly = schema.ValueKind == JsonValueKind.Object
            && schema.TryGetProperty("writeOnly", out JsonElement wo)
            && wo.ValueKind == JsonValueKind.True;

        if (schema.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? text = null;
        if (schema.TryGetProperty("description", out JsonElement desc) && desc.ValueKind == JsonValueKind.String)
        {
            text = desc.GetString();
        }
        else if (schema.TryGetProperty("title", out JsonElement title) && title.ValueKind == JsonValueKind.String)
        {
            text = title.GetString();
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return isReadOnly ? "Read-only property." : isWriteOnly ? "Write-only property." : null;
        }

        string normalized = string.Join(" ", text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        string escaped = NamingHelper.EscapeXmlText(normalized);
        if (isReadOnly && !escaped.Contains("read-only", StringComparison.OrdinalIgnoreCase))
        {
            escaped = $"{escaped} (Read-only)";
        }
        else if (isWriteOnly && !escaped.Contains("write-only", StringComparison.OrdinalIgnoreCase))
        {
            escaped = $"{escaped} (Write-only)";
        }

        return escaped;
    }

    private static string? FormatSummaryText(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return null;
        }

        string normalized = string.Join(" ", rawText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return NamingHelper.EscapeXmlText(normalized);
    }

    private static string SingularizeHint(string hint)
    {
        if (hint.EndsWith("ies", StringComparison.Ordinal) && hint.Length > 4)
        {
            return $"{hint[..^3]}y";
        }

        if (hint.EndsWith('s') && !hint.EndsWith("ss", StringComparison.Ordinal) && hint.Length > 2)
        {
            return hint[..^1];
        }

        return $"{hint}Item";
    }

    private static string StripPropertiesSuffix(string name)
    {
        return name.EndsWith("Properties", StringComparison.Ordinal) && name.Length > "Properties".Length
            ? name[..^"Properties".Length]
            : name;
    }

    private static TypeRef JsonElementType()
        => new("JsonElement", TypeKind.JsonElement, IsValueType: true);

    private static void AddSerializableType(MappingContext context, string typeName)
    {
        if (context.SerializableSet.Add(typeName))
        {
            context.SerializableTypes.Add(typeName);
        }
    }

    private sealed record MergedObjectSchema(
        Dictionary<string, JsonElement> Properties,
        HashSet<string> Required,
        bool IsObjectSchema,
        bool HasOpenAdditionalProperties);

    private sealed record MappingContext(
        JsonElement Root,
        string? BaseDirectory,
        ExternalSchemaStore ExternalSchemas,
        string Namespace,
        List<RecordModel> Records,
        List<EnumModel> Enums,
        List<UnionModel> Unions,
        List<string> Warnings,
        List<string> SerializableTypes,
        HashSet<string> SerializableSet,
        Dictionary<string, (TypeRef Type, bool AllowsNull)> DefCache,
        HashSet<string> GlobalUsedTypeNames,
        HashSet<string> ActiveRefs)
    {
        internal MappingContext WithDocument(JsonElement root, string? baseDirectory)
        {
            return this with { Root = root, BaseDirectory = baseDirectory };
        }
    }
}