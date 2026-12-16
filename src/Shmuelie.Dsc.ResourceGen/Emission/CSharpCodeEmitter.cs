using System.Text;
using Shmuelie.Dsc.ResourceGen.Models;
using Shmuelie.Dsc.ResourceGen.Schema;

namespace Shmuelie.Dsc.ResourceGen.Emission;

/// <summary>
/// Emits deterministic, NativeAOT-compatible C# source files and <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>
/// definitions from mapped <see cref="ResourcePlan"/> instances.
/// </summary>
internal static class CSharpCodeEmitter
{
    private const string NewLine = "\r\n";

    /// <summary>
    /// Generates individual relative files according to <see cref="GeneratorOptions.Layout"/>.
    /// </summary>
    internal static IReadOnlyList<GeneratedFile> EmitFiles(
        IReadOnlyList<ResourcePlan> plans,
        GeneratorOptions options)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(options);

        List<GeneratedFile> files = [];

        foreach (ResourcePlan plan in plans)
        {
            string? perResourceContextName = string.IsNullOrWhiteSpace(options.ContextName)
                ? GetInternalResourceContextName(plan.ResourceRecord)
                : null;

            if (options.Layout == OutputLayout.PerType)
            {
                foreach (EnumModel enumModel in plan.Enums)
                {
                    files.Add(new GeneratedFile(
                        CombinePath(plan.SubFolder, $"{enumModel.Name}.cs"),
                        EmitStandaloneUnit(enumModel.Namespace, CollectEnumUsings(), b => AppendEnum(b, enumModel, indent: string.Empty))));
                }

                foreach (UnionModel unionModel in plan.Unions)
                {
                    files.Add(new GeneratedFile(
                        CombinePath(plan.SubFolder, $"{unionModel.Name}.cs"),
                        EmitStandaloneUnit(unionModel.Namespace, CollectUnionBaseUsings(), b => AppendUnionBase(b, unionModel, indent: string.Empty))));

                    foreach (UnionVariantModel variant in unionModel.Variants)
                    {
                        files.Add(new GeneratedFile(
                            CombinePath(plan.SubFolder, $"{variant.RecordName}.cs"),
                            EmitStandaloneUnit(
                                unionModel.Namespace,
                                CollectUnionVariantUsings(variant),
                                b => AppendUnionVariant(b, unionModel, variant, indent: string.Empty))));
                    }

                    files.Add(new GeneratedFile(
                        CombinePath(plan.SubFolder, $"{unionModel.ConverterName}.cs"),
                        EmitStandaloneUnit(
                            unionModel.Namespace,
                            CollectUnionConverterUsings(unionModel),
                            b => AppendUnionConverter(b, unionModel, options.ContextName, perResourceContextName, options.RootNamespace, indent: string.Empty))));
                }

                foreach (RecordModel record in plan.Records)
                {
                    files.Add(new GeneratedFile(
                        CombinePath(plan.SubFolder, $"{record.Name}.cs"),
                        EmitStandaloneUnit(
                            record.Namespace,
                            CollectRecordUsings(record),
                            b => AppendDataRecord(b, record, indent: string.Empty))));
                }

                files.Add(new GeneratedFile(
                    CombinePath(plan.SubFolder, $"{plan.ResourceRecord.Name}.cs"),
                    EmitStandaloneUnit(
                        plan.ResourceRecord.Namespace,
                        CollectResourceUsings(plan.ResourceRecord, options.ContextName, perResourceContextName, options.RootNamespace),
                        b => AppendResourceRecord(b, plan.ResourceRecord, options.ContextName, perResourceContextName, options.RootNamespace, indent: string.Empty))));

                if (perResourceContextName is not null)
                {
                    files.Add(new GeneratedFile(
                        CombinePath(plan.SubFolder, $"{perResourceContextName}.cs"),
                        EmitStandaloneUnit(
                            plan.Namespace,
                            CollectPerResourceContextUsings(),
                            b => AppendPerResourceContext(b, plan, perResourceContextName, indent: string.Empty))));
                }
            }
            else
            {
                files.Add(new GeneratedFile(
                    CombinePath(plan.SubFolder, $"{plan.ResourceRecord.Name}.cs"),
                    EmitPerResourceFile(plan, options.ContextName, perResourceContextName, options.RootNamespace)));
            }
        }

        if (!string.IsNullOrWhiteSpace(options.ContextName))
        {
            files.Add(new GeneratedFile(
                $"{options.ContextName}.cs",
                EmitJsonSerializerContextFile(plans, options)));
        }

        return files;
    }

    /// <summary>
    /// Generates a single self-contained C# compilation unit suitable for writing directly to standard output.
    /// </summary>
    internal static string EmitSingleCompilationUnit(
        IReadOnlyList<ResourcePlan> plans,
        GeneratorOptions options)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(options);

        HashSet<string> usings = new(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            "System.Diagnostics.CodeAnalysis",
            "System.Text.Json",
            "System.Text.Json.Serialization",
            "System.Text.Json.Serialization.Metadata",
            "Shmuelie.Dsc.Json",
            "Shmuelie.Dsc.Json.Serialization"
        };

        HashSet<string> namespaces = new(StringComparer.Ordinal);
        foreach (ResourcePlan plan in plans)
        {
            namespaces.Add(plan.Namespace);
        }

        bool emitPublicContext = !string.IsNullOrWhiteSpace(options.ContextName);
        if (emitPublicContext)
        {
            namespaces.Add(options.RootNamespace);
        }

        bool useFileScopedNamespace = namespaces.Count == 1;
        StringBuilder builder = new();
        AppendGeneratedHeader(builder);
        AppendSortedUsings(builder, usings);

        if (useFileScopedNamespace)
        {
            string singleNamespace = namespaces.First();
            builder.Append($"namespace {singleNamespace};").Append(NewLine);

            foreach (ResourcePlan plan in plans)
            {
                AppendPlanMembers(builder, plan, options, indent: string.Empty);
            }

            if (emitPublicContext)
            {
                builder.Append(NewLine);
                AppendPublicSerializerContext(builder, plans, options, indent: string.Empty);
            }
        }
        else
        {
            foreach (IGrouping<string, ResourcePlan> group in plans.GroupBy(static p => p.Namespace, StringComparer.Ordinal))
            {
                builder.Append(NewLine);
                builder.Append($"namespace {group.Key}").Append(NewLine);
                builder.Append('{').Append(NewLine);
                bool firstInNamespace = true;
                foreach (ResourcePlan plan in group)
                {
                    if (!firstInNamespace)
                    {
                        builder.Append(NewLine);
                    }

                    AppendPlanMembers(builder, plan, options, indent: "    ", omitLeadingBlankLine: firstInNamespace);
                    firstInNamespace = false;
                }

                builder.Append('}').Append(NewLine);
            }

            if (emitPublicContext)
            {
                builder.Append(NewLine);
                builder.Append($"namespace {options.RootNamespace}").Append(NewLine);
                builder.Append('{').Append(NewLine);
                AppendPublicSerializerContext(builder, plans, options, indent: "    ");
                builder.Append('}').Append(NewLine);
            }
        }

        return builder.ToString();
    }

    private static string EmitPerResourceFile(
        ResourcePlan plan,
        string? publicContextName,
        string? perResourceContextName,
        string rootNamespace)
    {
        HashSet<string> usings = new(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            "System.Text.Json",
            "System.Text.Json.Serialization",
            "Shmuelie.Dsc.Json"
        };

        if (plan.Enums.Count > 0 || plan.Unions.Count > 0 || plan.Records.Count > 0 || plan.ResourceRecord.HasNestedResources)
        {
            usings.Add("System.Diagnostics.CodeAnalysis");
        }

        if (plan.Records.Any(RequiresCustomEquality)
            || plan.Unions.SelectMany(static u => u.Variants).Any(RequiresVariantCustomEquality)
            || plan.ResourceRecord.HasNestedResources
            || string.Equals(plan.ResourceRecord.PropertiesRecordName, "JsonElement", StringComparison.Ordinal))
        {
            usings.Add("Shmuelie.Dsc.Json.Serialization");
        }

        if (plan.Unions.Count > 0)
        {
            usings.Add("System.Text.Json.Serialization.Metadata");
        }

        if (publicContextName is not null && !string.Equals(plan.Namespace, rootNamespace, StringComparison.Ordinal))
        {
            usings.Add(rootNamespace);
        }

        StringBuilder builder = new();
        AppendGeneratedHeader(builder);
        AppendSortedUsings(builder, usings);
        builder.Append($"namespace {plan.Namespace};").Append(NewLine);

        AppendPlanMembers(builder, plan, new GeneratorOptions
        {
            RootNamespace = rootNamespace,
            ContextName = publicContextName,
            MetadataType = plan.ResourceRecord.MetadataTypeName ?? "DscMetadata",
            Layout = OutputLayout.PerResource,
            FriendAssembly = plan.ResourceRecord.FriendAssembly
        }, indent: string.Empty);

        return builder.ToString();
    }

    private static string EmitJsonSerializerContextFile(
        IReadOnlyList<ResourcePlan> plans,
        GeneratorOptions options)
    {
        HashSet<string> usings = new(StringComparer.Ordinal)
        {
            "System.Collections.Generic",
            "System.Text.Json",
            "System.Text.Json.Serialization",
            "Shmuelie.Dsc.Json"
        };

        StringBuilder builder = new();
        AppendGeneratedHeader(builder);
        AppendSortedUsings(builder, usings);
        builder.Append($"namespace {options.RootNamespace};").Append(NewLine).Append(NewLine);
        AppendPublicSerializerContext(builder, plans, options, indent: string.Empty);
        return builder.ToString();
    }

    private static void AppendPlanMembers(
        StringBuilder builder,
        ResourcePlan plan,
        GeneratorOptions options,
        string indent,
        bool omitLeadingBlankLine = false)
    {
        string? perResourceContextName = string.IsNullOrWhiteSpace(options.ContextName)
            ? GetInternalResourceContextName(plan.ResourceRecord)
            : null;

        bool needBlank = !omitLeadingBlankLine;

        void Separate()
        {
            if (needBlank)
            {
                builder.Append(NewLine);
            }

            needBlank = true;
        }

        foreach (EnumModel enumModel in plan.Enums)
        {
            Separate();
            AppendEnum(builder, enumModel, indent);
        }

        foreach (UnionModel unionModel in plan.Unions)
        {
            Separate();
            AppendUnionBase(builder, unionModel, indent);

            foreach (UnionVariantModel variant in unionModel.Variants)
            {
                Separate();
                AppendUnionVariant(builder, unionModel, variant, indent);
            }

            Separate();
            AppendUnionConverter(builder, unionModel, options.ContextName, perResourceContextName, options.RootNamespace, indent);
        }

        foreach (RecordModel record in plan.Records)
        {
            Separate();
            AppendDataRecord(builder, record, indent);
        }

        Separate();
        AppendResourceRecord(builder, plan.ResourceRecord, options.ContextName, perResourceContextName, options.RootNamespace, indent);

        if (perResourceContextName is not null)
        {
            Separate();
            AppendPerResourceContext(builder, plan, perResourceContextName, indent);
        }
    }

    private static string EmitStandaloneUnit(
        string targetNamespace,
        HashSet<string> usings,
        Action<StringBuilder> writeBody)
    {
        StringBuilder builder = new();
        AppendGeneratedHeader(builder);
        AppendSortedUsings(builder, usings);
        builder.Append($"namespace {targetNamespace};").Append(NewLine).Append(NewLine);
        writeBody(builder);
        return builder.ToString();
    }

    private static void AppendEnum(StringBuilder builder, EnumModel model, string indent)
    {
        AppendSummary(builder, model.Summary, indent);
        builder.Append($"{indent}[JsonConverter(typeof(JsonStringEnumConverter<{model.Name}>))]").Append(NewLine);
        builder.Append($"{indent}public enum {model.Name}").Append(NewLine);
        builder.Append($"{indent}{{").Append(NewLine);

        for (int i = 0; i < model.Members.Count; i++)
        {
            EnumMemberModel member = model.Members[i];
            AppendSummary(builder, member.Summary, $"{indent}    ");
            builder.Append($"{indent}    [JsonStringEnumMemberName(\"{EscapeStringLiteral(member.JsonName)}\")]").Append(NewLine);
            builder.Append($"{indent}    {member.CSharpName}");
            if (i < model.Members.Count - 1)
            {
                builder.Append(',').Append(NewLine).Append(NewLine);
            }
            else
            {
                builder.Append(NewLine);
            }
        }

        builder.Append($"{indent}}}").Append(NewLine);
    }

    private static void AppendUnionBase(StringBuilder builder, UnionModel model, string indent)
    {
        AppendSummary(builder, model.Summary, indent);
        builder.Append($"{indent}[JsonConverter(typeof({model.ConverterName}))]").Append(NewLine);
        builder.Append($"{indent}public abstract record {model.Name}").Append(NewLine);
        builder.Append($"{indent}{{").Append(NewLine);
        builder.Append($"{indent}    private protected {model.Name}()").Append(NewLine);
        builder.Append($"{indent}    {{").Append(NewLine);
        builder.Append($"{indent}    }}").Append(NewLine);
        builder.Append($"{indent}}}").Append(NewLine);
    }

    private static void AppendUnionVariant(
        StringBuilder builder,
        UnionModel union,
        UnionVariantModel variant,
        string indent)
    {
        AppendSummary(builder, variant.Summary, indent);
        if (variant.Kind == UnionVariantKind.StringLiteral)
        {
            builder.Append($"{indent}public sealed record {variant.RecordName} : {union.Name}").Append(NewLine);
            builder.Append($"{indent}{{").Append(NewLine);
            builder.Append($"{indent}    /// <summary>").Append(NewLine);
            builder.Append($"{indent}    /// Gets the singleton instance representing <c>{Schema.NamingHelper.EscapeXmlText(variant.JsonKeyOrLiteral)}</c>.").Append(NewLine);
            builder.Append($"{indent}    /// </summary>").Append(NewLine);
            builder.Append($"{indent}    public static {variant.RecordName} Instance {{ get; }} = new();").Append(NewLine);
            builder.Append($"{indent}}}").Append(NewLine);
            return;
        }

        string valueType = variant.PayloadType!.FormatType(variant.PayloadIsNullable);
        bool needsEquality = RequiresVariantCustomEquality(variant);
        if (!needsEquality)
        {
            builder.Append($"{indent}public sealed record {variant.RecordName}({valueType} Value) : {union.Name};").Append(NewLine);
            return;
        }

        builder.Append($"{indent}public sealed record {variant.RecordName}({valueType} Value) : {union.Name}").Append(NewLine);
        builder.Append($"{indent}{{").Append(NewLine);
        builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
        builder.Append($"{indent}    public bool Equals({variant.RecordName}? other)").Append(NewLine);
        builder.Append($"{indent}    {{").Append(NewLine);
        builder.Append($"{indent}        if (ReferenceEquals(this, other))").Append(NewLine);
        builder.Append($"{indent}        {{").Append(NewLine);
        builder.Append($"{indent}            return true;").Append(NewLine);
        builder.Append($"{indent}        }}").Append(NewLine).Append(NewLine);
        builder.Append($"{indent}        return other is not null").Append(NewLine);
        builder.Append($"{indent}            && {FormatEqualityExpression("Value", variant.PayloadType, variant.PayloadIsNullable)};").Append(NewLine);
        builder.Append($"{indent}    }}").Append(NewLine).Append(NewLine);
        builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
        builder.Append($"{indent}    public override int GetHashCode()").Append(NewLine);
        builder.Append($"{indent}    {{").Append(NewLine);
        builder.Append($"{indent}        return {FormatHashExpression("Value", variant.PayloadType, variant.PayloadIsNullable)};").Append(NewLine);
        builder.Append($"{indent}    }}").Append(NewLine);
        builder.Append($"{indent}}}").Append(NewLine);
    }

    private static void AppendUnionConverter(
        StringBuilder builder,
        UnionModel union,
        string? publicContextName,
        string? perResourceContextName,
        string rootNamespace,
        string indent)
    {
        string? fallbackContextExpr = publicContextName is not null
            ? (string.Equals(union.Namespace, rootNamespace, StringComparison.Ordinal) ? publicContextName : $"{rootNamespace}.{publicContextName}")
            : perResourceContextName;

        builder.Append($"{indent}/// <summary>").Append(NewLine);
        builder.Append($"{indent}/// Reflection-free <see cref=\"JsonConverter{{T}}\"/> for <see cref=\"{union.Name}\"/>.").Append(NewLine);
        builder.Append($"{indent}/// </summary>").Append(NewLine);
        builder.Append($"{indent}internal sealed class {union.ConverterName} : JsonConverter<{union.Name}>").Append(NewLine);
        builder.Append($"{indent}{{").Append(NewLine);

        // Read method
        builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
        builder.Append($"{indent}    public override {union.Name}? Read(").Append(NewLine);
        builder.Append($"{indent}        ref Utf8JsonReader reader,").Append(NewLine);
        builder.Append($"{indent}        Type typeToConvert,").Append(NewLine);
        builder.Append($"{indent}        JsonSerializerOptions options)").Append(NewLine);
        builder.Append($"{indent}    {{").Append(NewLine);

        List<UnionVariantModel> stringVariants = union.Variants.Where(static v => v.Kind == UnionVariantKind.StringLiteral).ToList();
        List<UnionVariantModel> objectVariants = union.Variants.Where(static v => v.Kind == UnionVariantKind.TaggedObject).ToList();

        if (stringVariants.Count > 0)
        {
            builder.Append($"{indent}        if (reader.TokenType == JsonTokenType.String)").Append(NewLine);
            builder.Append($"{indent}        {{").Append(NewLine);
            builder.Append($"{indent}            string? token = reader.GetString();").Append(NewLine);
            builder.Append($"{indent}            return token switch").Append(NewLine);
            builder.Append($"{indent}            {{").Append(NewLine);
            foreach (UnionVariantModel variant in stringVariants)
            {
                builder.Append($"{indent}                \"{EscapeStringLiteral(variant.JsonKeyOrLiteral)}\" => {variant.RecordName}.Instance,").Append(NewLine);
            }

            builder.Append($"{indent}                _ => throw new JsonException($\"Unsupported {union.Name} string value '{{token}}'.\")").Append(NewLine);
            builder.Append($"{indent}            }};").Append(NewLine);
            builder.Append($"{indent}        }}").Append(NewLine).Append(NewLine);
        }

        if (objectVariants.Count > 0)
        {
            builder.Append($"{indent}        if (reader.TokenType != JsonTokenType.StartObject)").Append(NewLine);
            builder.Append($"{indent}        {{").Append(NewLine);
            builder.Append($"{indent}            throw new JsonException(\"Expected an object representing {union.Name}.\");").Append(NewLine);
            builder.Append($"{indent}        }}").Append(NewLine).Append(NewLine);

            builder.Append($"{indent}        {union.Name}? result = null;").Append(NewLine);
            builder.Append($"{indent}        while (reader.Read())").Append(NewLine);
            builder.Append($"{indent}        {{").Append(NewLine);
            builder.Append($"{indent}            if (reader.TokenType == JsonTokenType.EndObject)").Append(NewLine);
            builder.Append($"{indent}            {{").Append(NewLine);
            builder.Append($"{indent}                return result ?? throw new JsonException(\"{union.Name} object must contain exactly one property.\");").Append(NewLine);
            builder.Append($"{indent}            }}").Append(NewLine).Append(NewLine);
            builder.Append($"{indent}            if (reader.TokenType != JsonTokenType.PropertyName)").Append(NewLine);
            builder.Append($"{indent}            {{").Append(NewLine);
            builder.Append($"{indent}                throw new JsonException(\"Expected property name in {union.Name} object.\");").Append(NewLine);
            builder.Append($"{indent}            }}").Append(NewLine).Append(NewLine);
            builder.Append($"{indent}            if (result is not null)").Append(NewLine);
            builder.Append($"{indent}            {{").Append(NewLine);
            builder.Append($"{indent}                throw new JsonException(\"{union.Name} object must contain only a single property.\");").Append(NewLine);
            builder.Append($"{indent}            }}").Append(NewLine).Append(NewLine);
            builder.Append($"{indent}            string propertyName = reader.GetString()!;").Append(NewLine);
            builder.Append($"{indent}            if (!reader.Read())").Append(NewLine);
            builder.Append($"{indent}            {{").Append(NewLine);
            builder.Append($"{indent}                throw new JsonException(\"Unexpected end of JSON while reading {union.Name}.\");").Append(NewLine);
            builder.Append($"{indent}            }}").Append(NewLine).Append(NewLine);
            builder.Append($"{indent}            result = propertyName switch").Append(NewLine);
            builder.Append($"{indent}            {{").Append(NewLine);
            foreach (UnionVariantModel variant in objectVariants)
            {
                string readExpr = FormatVariantReadExpression(variant, fallbackContextExpr);
                builder.Append($"{indent}                \"{EscapeStringLiteral(variant.JsonKeyOrLiteral)}\" => {readExpr},").Append(NewLine);
            }

            builder.Append($"{indent}                _ => throw new JsonException($\"Unsupported {union.Name} kind '{{propertyName}}'.\")").Append(NewLine);
            builder.Append($"{indent}            }};").Append(NewLine);
            builder.Append($"{indent}        }}").Append(NewLine).Append(NewLine);
            builder.Append($"{indent}        throw new JsonException(\"Unexpected end of JSON while reading {union.Name}.\");").Append(NewLine);
        }
        else
        {
            builder.Append($"{indent}        throw new JsonException(\"Expected a string value for {union.Name}.\");").Append(NewLine);
        }

        builder.Append($"{indent}    }}").Append(NewLine).Append(NewLine);

        // Write method
        builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
        builder.Append($"{indent}    public override void Write(").Append(NewLine);
        builder.Append($"{indent}        Utf8JsonWriter writer,").Append(NewLine);
        builder.Append($"{indent}        {union.Name} value,").Append(NewLine);
        builder.Append($"{indent}        JsonSerializerOptions options)").Append(NewLine);
        builder.Append($"{indent}    {{").Append(NewLine);
        builder.Append($"{indent}        switch (value)").Append(NewLine);
        builder.Append($"{indent}        {{").Append(NewLine);
        foreach (UnionVariantModel variant in union.Variants)
        {
            if (variant.Kind == UnionVariantKind.StringLiteral)
            {
                builder.Append($"{indent}            case {variant.RecordName}:").Append(NewLine);
                builder.Append($"{indent}                writer.WriteStringValue(\"{EscapeStringLiteral(variant.JsonKeyOrLiteral)}\");").Append(NewLine);
                builder.Append($"{indent}                break;").Append(NewLine);
            }
            else
            {
                string paramName = NamingHelper.ToCamelCaseIdentifier(variant.RecordName, "item");
                builder.Append($"{indent}            case {variant.RecordName} {paramName}:").Append(NewLine);
                builder.Append($"{indent}                writer.WriteStartObject();").Append(NewLine);
                AppendVariantWriteStatements(builder, variant, paramName, fallbackContextExpr, $"{indent}                ");
                builder.Append($"{indent}                writer.WriteEndObject();").Append(NewLine);
                builder.Append($"{indent}                break;").Append(NewLine);
            }
        }

        builder.Append($"{indent}            default:").Append(NewLine);
        builder.Append($"{indent}                throw new JsonException($\"Unsupported {union.Name} type '{{value.GetType()}}'.\");").Append(NewLine);
        builder.Append($"{indent}        }}").Append(NewLine);
        builder.Append($"{indent}    }}").Append(NewLine);

        if (objectVariants.Any(v => v.PayloadType is not null && !IsDirectReaderWriterType(v.PayloadType, v.PayloadIsNullable)))
        {
            builder.Append(NewLine);
            builder.Append($"{indent}    private static JsonTypeInfo<T> ResolveTypeInfo<T>(JsonSerializerOptions options)").Append(NewLine);
            builder.Append($"{indent}    {{").Append(NewLine);
            builder.Append($"{indent}        if (options.TryGetTypeInfo(typeof(T), out JsonTypeInfo? typeInfo))").Append(NewLine);
            builder.Append($"{indent}        {{").Append(NewLine);
            builder.Append($"{indent}            return (JsonTypeInfo<T>)typeInfo;").Append(NewLine);
            builder.Append($"{indent}        }}").Append(NewLine).Append(NewLine);
            if (fallbackContextExpr is not null)
            {
                builder.Append($"{indent}        if ({fallbackContextExpr}.Default.GetTypeInfo(typeof(T)) is JsonTypeInfo<T> fallbackInfo)").Append(NewLine);
                builder.Append($"{indent}        {{").Append(NewLine);
                builder.Append($"{indent}            return fallbackInfo;").Append(NewLine);
                builder.Append($"{indent}        }}").Append(NewLine).Append(NewLine);
            }

            builder.Append($"{indent}        throw new JsonException($\"Missing JsonTypeInfo for '{{typeof(T)}}' while serializing {union.Name}.\");").Append(NewLine);
            builder.Append($"{indent}    }}").Append(NewLine);
        }

        builder.Append($"{indent}}}").Append(NewLine);
    }

    private static string FormatVariantReadExpression(UnionVariantModel variant, string? fallbackContextExpr)
    {
        TypeRef payload = variant.PayloadType!;
        string prop = variant.JsonKeyOrLiteral;
        string rec = variant.RecordName;

        if (!variant.PayloadIsNullable)
        {
            switch (payload.CSharpTypeName)
            {
                case "string":
                    return $"new {rec}(reader.TokenType == JsonTokenType.String ? reader.GetString()! : throw new JsonException(\"Expected string for {prop}.\"))";
                case "bool":
                    return $"new {rec}(reader.TokenType is JsonTokenType.True or JsonTokenType.False ? reader.GetBoolean() : throw new JsonException(\"Expected boolean for {prop}.\"))";
                case "int":
                    return $"new {rec}(reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int intVal) ? intVal : throw new JsonException(\"Expected 32-bit integer for {prop}.\"))";
                case "uint":
                    return $"new {rec}(reader.TokenType == JsonTokenType.Number && reader.TryGetUInt32(out uint uintVal) ? uintVal : throw new JsonException(\"Expected unsigned 32-bit integer for {prop}.\"))";
                case "long":
                    return $"new {rec}(reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out long longVal) ? longVal : throw new JsonException(\"Expected 64-bit integer for {prop}.\"))";
                case "ulong":
                    return $"new {rec}(reader.TokenType == JsonTokenType.Number && reader.TryGetUInt64(out ulong ulongVal) ? ulongVal : throw new JsonException(\"Expected unsigned 64-bit integer for {prop}.\"))";
                case "double":
                    return $"new {rec}(reader.TokenType == JsonTokenType.Number && reader.TryGetDouble(out double doubleVal) ? doubleVal : throw new JsonException(\"Expected number for {prop}.\"))";
                case "byte":
                    return $"new {rec}(reader.TokenType == JsonTokenType.Number && reader.TryGetByte(out byte byteVal) ? byteVal : throw new JsonException(\"Expected byte for {prop}.\"))";
                case "JsonElement":
                    return $"new {rec}(JsonElement.ParseValue(ref reader))";
            }
        }

        string typeName = payload.FormatType(variant.PayloadIsNullable);
        _ = fallbackContextExpr;
        string deserializeExpr = $"JsonSerializer.Deserialize(ref reader, ResolveTypeInfo<{typeName}>(options))";
        return payload.IsValueType || variant.PayloadIsNullable
            ? $"new {rec}({deserializeExpr})"
            : $"new {rec}({deserializeExpr} ?? throw new JsonException(\"Expected {typeName} for {prop}.\"))";
    }

    private static void AppendVariantWriteStatements(
        StringBuilder builder,
        UnionVariantModel variant,
        string varName,
        string? fallbackContextExpr,
        string indent)
    {
        TypeRef payload = variant.PayloadType!;
        string keyLiteral = EscapeStringLiteral(variant.JsonKeyOrLiteral);

        if (!variant.PayloadIsNullable)
        {
            switch (payload.CSharpTypeName)
            {
                case "string":
                    builder.Append($"{indent}writer.WriteString(\"{keyLiteral}\", {varName}.Value);").Append(NewLine);
                    return;
                case "bool":
                    builder.Append($"{indent}writer.WriteBoolean(\"{keyLiteral}\", {varName}.Value);").Append(NewLine);
                    return;
                case "int" or "uint" or "long" or "ulong" or "double" or "byte":
                    builder.Append($"{indent}writer.WriteNumber(\"{keyLiteral}\", {varName}.Value);").Append(NewLine);
                    return;
                case "JsonElement":
                    builder.Append($"{indent}writer.WritePropertyName(\"{keyLiteral}\");").Append(NewLine);
                    builder.Append($"{indent}{varName}.Value.WriteTo(writer);").Append(NewLine);
                    return;
            }
        }

        _ = fallbackContextExpr;
        string typeName = payload.FormatType(variant.PayloadIsNullable);
        builder.Append($"{indent}writer.WritePropertyName(\"{keyLiteral}\");").Append(NewLine);
        builder.Append($"{indent}JsonSerializer.Serialize(writer, {varName}.Value, ResolveTypeInfo<{typeName}>(options));").Append(NewLine);
    }

    private static bool IsDirectReaderWriterType(TypeRef typeRef, bool isNullable)
    {
        if (isNullable)
        {
            return false;
        }

        return typeRef.CSharpTypeName is "string" or "bool" or "int" or "uint" or "long" or "ulong" or "double" or "byte" or "JsonElement";
    }

    private static void AppendDataRecord(StringBuilder builder, RecordModel record, string indent)
    {
        AppendSummary(builder, record.Summary, indent);
        builder.Append($"{indent}public sealed record {record.Name}").Append(NewLine);
        builder.Append($"{indent}{{").Append(NewLine);

        for (int i = 0; i < record.Properties.Count; i++)
        {
            PropertyModel prop = record.Properties[i];
            AppendSummary(builder, prop.Summary, $"{indent}    ");
            if (prop.IsExtensionData)
            {
                builder.Append($"{indent}    [JsonExtensionData]").Append(NewLine);
                builder.Append($"{indent}    public {prop.Type.FormatType(prop.IsNullable)} {prop.CSharpName} {{ get; set; }}").Append(NewLine);
            }
            else
            {
                builder.Append($"{indent}    [JsonPropertyName(\"{EscapeStringLiteral(prop.JsonName)}\")]").Append(NewLine);
                if (!prop.IsRequired && prop.IsNullable)
                {
                    builder.Append($"{indent}    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]").Append(NewLine);
                }

                string requiredPrefix = prop.IsRequired ? "required " : string.Empty;
                builder.Append($"{indent}    public {requiredPrefix}{prop.Type.FormatType(prop.IsNullable)} {prop.CSharpName} {{ get; init; }}").Append(NewLine);
            }

            if (i < record.Properties.Count - 1)
            {
                builder.Append(NewLine);
            }
        }

        if (RequiresCustomEquality(record))
        {
            builder.Append(NewLine);
            AppendRecordEqualityMethods(builder, record, indent);
        }

        builder.Append($"{indent}}}").Append(NewLine);
    }

    private static void AppendRecordEqualityMethods(StringBuilder builder, RecordModel record, string indent)
    {
        builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
        builder.Append($"{indent}    public bool Equals({record.Name}? other)").Append(NewLine);
        builder.Append($"{indent}    {{").Append(NewLine);
        builder.Append($"{indent}        if (ReferenceEquals(this, other))").Append(NewLine);
        builder.Append($"{indent}        {{").Append(NewLine);
        builder.Append($"{indent}            return true;").Append(NewLine);
        builder.Append($"{indent}        }}").Append(NewLine).Append(NewLine);

        if (record.Properties.Count == 0)
        {
            builder.Append($"{indent}        return other is not null;").Append(NewLine);
        }
        else
        {
            builder.Append($"{indent}        return other is not null").Append(NewLine);
            foreach (PropertyModel prop in record.Properties)
            {
                string expr = FormatEqualityExpression(prop.CSharpName, prop.Type, prop.IsNullable);
                builder.Append($"{indent}            && {expr}").Append(NewLine);
            }

            // Replace trailing newline with semicolon before newline
            builder.Length -= NewLine.Length;
            builder.Append(';').Append(NewLine);
        }

        builder.Append($"{indent}    }}").Append(NewLine).Append(NewLine);

        builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
        builder.Append($"{indent}    public override int GetHashCode()").Append(NewLine);
        builder.Append($"{indent}    {{").Append(NewLine);

        if (record.Properties.Count == 0)
        {
            builder.Append($"{indent}        return 0;").Append(NewLine);
        }
        else if (record.Properties.Count == 1)
        {
            PropertyModel only = record.Properties[0];
            builder.Append($"{indent}        return {FormatHashExpression(only.CSharpName, only.Type, only.IsNullable)};").Append(NewLine);
        }
        else
        {
            builder.Append($"{indent}        HashCode hash = new();").Append(NewLine);
            foreach (PropertyModel prop in record.Properties)
            {
                builder.Append($"{indent}        hash.Add({FormatHashExpression(prop.CSharpName, prop.Type, prop.IsNullable)});").Append(NewLine);
            }

            builder.Append($"{indent}        return hash.ToHashCode();").Append(NewLine);
        }

        builder.Append($"{indent}    }}").Append(NewLine);
    }

    private static void AppendResourceRecord(
        StringBuilder builder,
        RecordModel resource,
        string? publicContextName,
        string? perResourceContextName,
        string rootNamespace,
        string indent)
    {
        string overrideVisibility = resource.FriendAssembly ? "protected internal override" : "protected override";
        string metadataType = resource.MetadataTypeName ?? "DscMetadata";

        AppendSummary(builder, resource.Summary, indent);
        builder.Append($"{indent}public sealed record {resource.Name} : DscConfigurationResourceBase").Append(NewLine);
        builder.Append($"{indent}{{").Append(NewLine);
        builder.Append($"{indent}    /// <summary>").Append(NewLine);
        builder.Append($"{indent}    /// The canonical DSC resource type identifier.").Append(NewLine);
        builder.Append($"{indent}    /// </summary>").Append(NewLine);
        builder.Append($"{indent}    public const string ResourceType = \"{EscapeStringLiteral(resource.ResourceTypeConstant!)}\";").Append(NewLine).Append(NewLine);

        builder.Append($"{indent}    /// <summary>").Append(NewLine);
        builder.Append($"{indent}    /// Initializes a new instance of the <see cref=\"{resource.Name}\"/> record with <see cref=\"DscConfigurationResourceBase.Type\"/> set to <see cref=\"ResourceType\"/>.").Append(NewLine);
        builder.Append($"{indent}    /// </summary>").Append(NewLine);
        builder.Append($"{indent}    [SetsRequiredMembers]").Append(NewLine);
        builder.Append($"{indent}    public {resource.Name}()").Append(NewLine);
        builder.Append($"{indent}    {{").Append(NewLine);
        builder.Append($"{indent}        Type = ResourceType;").Append(NewLine);
        builder.Append($"{indent}    }}").Append(NewLine).Append(NewLine);

        builder.Append($"{indent}    /// <summary>").Append(NewLine);
        builder.Append($"{indent}    /// Gets the resource properties, if present.").Append(NewLine);
        builder.Append($"{indent}    /// </summary>").Append(NewLine);
        builder.Append($"{indent}    [JsonPropertyName(\"properties\")]").Append(NewLine);
        builder.Append($"{indent}    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]").Append(NewLine);
        builder.Append($"{indent}    public {resource.PropertiesRecordName}? Properties {{ get; init; }}").Append(NewLine).Append(NewLine);

        if (resource.HasNestedResources)
        {
            builder.Append($"{indent}    /// <summary>").Append(NewLine);
            builder.Append($"{indent}    /// Gets nested child resources declared directly under <c>resources</c>, if present.").Append(NewLine);
            builder.Append($"{indent}    /// </summary>").Append(NewLine);
            builder.Append($"{indent}    [JsonPropertyName(\"resources\")]").Append(NewLine);
            builder.Append($"{indent}    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]").Append(NewLine);
            builder.Append($"{indent}    public IReadOnlyList<DscConfigurationResource>? Resources {{ get; init; }}").Append(NewLine).Append(NewLine);
        }

        builder.Append($"{indent}    /// <summary>").Append(NewLine);
        builder.Append($"{indent}    /// Gets the metadata object attached to this resource, if present.").Append(NewLine);
        builder.Append($"{indent}    /// </summary>").Append(NewLine);
        builder.Append($"{indent}    [JsonPropertyName(\"metadata\")]").Append(NewLine);
        builder.Append($"{indent}    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]").Append(NewLine);
        builder.Append($"{indent}    public {metadataType}? Metadata {{ get; init; }}").Append(NewLine).Append(NewLine);

        if (resource.HasNestedResources)
        {
            builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
            builder.Append($"{indent}    public bool Equals({resource.Name}? other)").Append(NewLine);
            builder.Append($"{indent}    {{").Append(NewLine);
            builder.Append($"{indent}        if (ReferenceEquals(this, other))").Append(NewLine);
            builder.Append($"{indent}        {{").Append(NewLine);
            builder.Append($"{indent}            return true;").Append(NewLine);
            builder.Append($"{indent}        }}").Append(NewLine).Append(NewLine);
            builder.Append($"{indent}        return base.Equals(other)").Append(NewLine);
            builder.Append($"{indent}            && EqualityComparer<{resource.PropertiesRecordName}?>.Default.Equals(Properties, other.Properties)").Append(NewLine);
            builder.Append($"{indent}            && DscEquality.SequenceEquals(Resources, other.Resources)").Append(NewLine);
            builder.Append($"{indent}            && EqualityComparer<{metadataType}?>.Default.Equals(Metadata, other.Metadata);").Append(NewLine);
            builder.Append($"{indent}    }}").Append(NewLine).Append(NewLine);

            builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
            builder.Append($"{indent}    public override int GetHashCode()").Append(NewLine);
            builder.Append($"{indent}    {{").Append(NewLine);
            builder.Append($"{indent}        return HashCode.Combine(").Append(NewLine);
            builder.Append($"{indent}            base.GetHashCode(),").Append(NewLine);
            builder.Append($"{indent}            Properties,").Append(NewLine);
            builder.Append($"{indent}            DscEquality.GetSequenceHashCode(Resources),").Append(NewLine);
            builder.Append($"{indent}            Metadata);").Append(NewLine);
            builder.Append($"{indent}    }}").Append(NewLine).Append(NewLine);
        }
        else if (string.Equals(resource.PropertiesRecordName, "JsonElement", StringComparison.Ordinal))
        {
            builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
            builder.Append($"{indent}    public bool Equals({resource.Name}? other)").Append(NewLine);
            builder.Append($"{indent}    {{").Append(NewLine);
            builder.Append($"{indent}        if (ReferenceEquals(this, other))").Append(NewLine);
            builder.Append($"{indent}        {{").Append(NewLine);
            builder.Append($"{indent}            return true;").Append(NewLine);
            builder.Append($"{indent}        }}").Append(NewLine).Append(NewLine);
            builder.Append($"{indent}        return base.Equals(other)").Append(NewLine);
            builder.Append($"{indent}            && DscEquality.NullableJsonElementEquals(Properties, other.Properties)").Append(NewLine);
            builder.Append($"{indent}            && EqualityComparer<{metadataType}?>.Default.Equals(Metadata, other.Metadata);").Append(NewLine);
            builder.Append($"{indent}    }}").Append(NewLine).Append(NewLine);

            builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
            builder.Append($"{indent}    public override int GetHashCode()").Append(NewLine);
            builder.Append($"{indent}    {{").Append(NewLine);
            builder.Append($"{indent}        return HashCode.Combine(").Append(NewLine);
            builder.Append($"{indent}            base.GetHashCode(),").Append(NewLine);
            builder.Append($"{indent}            DscEquality.GetNullableJsonElementHashCode(Properties),").Append(NewLine);
            builder.Append($"{indent}            Metadata);").Append(NewLine);
            builder.Append($"{indent}    }}").Append(NewLine).Append(NewLine);
        }

        builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
        builder.Append($"{indent}    {overrideVisibility} JsonElement? GetProperties()").Append(NewLine);
        builder.Append($"{indent}    {{").Append(NewLine);
        if (string.Equals(resource.PropertiesRecordName, "JsonElement", StringComparison.Ordinal))
        {
            builder.Append($"{indent}        return Properties;").Append(NewLine);
        }
        else if (string.Equals(resource.PropertiesRecordName, "DscConfigurationDocument", StringComparison.Ordinal))
        {
            builder.Append($"{indent}        return Properties is null").Append(NewLine);
            builder.Append($"{indent}            ? null").Append(NewLine);
            builder.Append($"{indent}            : JsonSerializer.SerializeToElement(Properties, DscJsonSerializerContext.Default.DscConfigurationDocument);").Append(NewLine);
        }
        else
        {
            string? contextExpr = publicContextName is not null
                ? (string.Equals(resource.Namespace, rootNamespace, StringComparison.Ordinal) ? publicContextName : $"{rootNamespace}.{publicContextName}")
                : perResourceContextName;

            builder.Append($"{indent}        return Properties is null").Append(NewLine);
            builder.Append($"{indent}            ? null").Append(NewLine);
            builder.Append($"{indent}            : JsonSerializer.SerializeToElement(Properties, {contextExpr}.Default.{resource.PropertiesRecordName});").Append(NewLine);
        }

        builder.Append($"{indent}    }}").Append(NewLine);

        if (resource.HasNestedResources)
        {
            builder.Append(NewLine);
            builder.Append($"{indent}    /// <inheritdoc/>").Append(NewLine);
            builder.Append($"{indent}    {overrideVisibility} IReadOnlyList<DscConfigurationResourceBase>? GetResources()").Append(NewLine);
            builder.Append($"{indent}    {{").Append(NewLine);
            builder.Append($"{indent}        return Resources;").Append(NewLine);
            builder.Append($"{indent}    }}").Append(NewLine);
        }

        builder.Append($"{indent}}}").Append(NewLine);
    }

    private static void AppendPerResourceContext(
        StringBuilder builder,
        ResourcePlan plan,
        string contextName,
        string indent)
    {
        builder.Append($"{indent}[JsonSourceGenerationOptions(").Append(NewLine);
        builder.Append($"{indent}    AllowTrailingCommas = false,").Append(NewLine);
        builder.Append($"{indent}    ReadCommentHandling = JsonCommentHandling.Disallow,").Append(NewLine);
        builder.Append($"{indent}    RespectNullableAnnotations = true)]").Append(NewLine);

        foreach (string typeName in plan.SerializableTypes)
        {
            builder.Append($"{indent}[JsonSerializable(typeof({typeName}))]").Append(NewLine);
        }

        builder.Append($"{indent}internal sealed partial class {contextName} : JsonSerializerContext;").Append(NewLine);
    }

    private static void AppendPublicSerializerContext(
        StringBuilder builder,
        IReadOnlyList<ResourcePlan> plans,
        GeneratorOptions options,
        string indent)
    {
        HashSet<string> emittedTypes = new(StringComparer.Ordinal);
        List<string> orderedTypes = [];
        foreach (ResourcePlan plan in plans)
        {
            foreach (string typeName in plan.SerializableTypes)
            {
                if (emittedTypes.Add(typeName))
                {
                    orderedTypes.Add(typeName);
                }
            }
        }

        builder.Append($"{indent}/// <summary>").Append(NewLine);
        builder.Append($"{indent}/// Source-generated <see cref=\"JsonSerializerContext\"/> providing reflection-free serialization metadata for generated DSC resources.").Append(NewLine);
        builder.Append($"{indent}/// </summary>").Append(NewLine);
        builder.Append($"{indent}[JsonSourceGenerationOptions(").Append(NewLine);
        builder.Append($"{indent}    AllowTrailingCommas = false,").Append(NewLine);
        builder.Append($"{indent}    ReadCommentHandling = JsonCommentHandling.Disallow,").Append(NewLine);
        builder.Append($"{indent}    RespectNullableAnnotations = true)]").Append(NewLine);

        foreach (string typeName in orderedTypes)
        {
            builder.Append($"{indent}[JsonSerializable(typeof({typeName}))]").Append(NewLine);
        }

        builder.Append($"{indent}public sealed partial class {options.ContextName} : JsonSerializerContext;").Append(NewLine);
    }

    private static string? GetInternalResourceContextName(RecordModel resource)
    {
        if (resource.PropertiesRecordName is null or "DscConfigurationDocument" or "JsonElement")
        {
            return null;
        }

        return $"{resource.Name}JsonContext";
    }

    private static bool RequiresCustomEquality(RecordModel record)
    {
        return record.Properties.Any(static prop =>
            prop.Type.Kind is TypeKind.Collection or TypeKind.Dictionary or TypeKind.JsonElement);
    }

    private static bool RequiresVariantCustomEquality(UnionVariantModel variant)
    {
        return variant.PayloadType is not null
            && variant.PayloadType.Kind is TypeKind.Collection or TypeKind.Dictionary or TypeKind.JsonElement;
    }

    private static string FormatEqualityExpression(string propertyName, TypeRef typeRef, bool isNullable)
    {
        return FormatEqualityExpressionCore(propertyName, $"other.{propertyName}", typeRef, isNullable, depth: 0);
    }

    private static string FormatEqualityExpressionCore(
        string leftExpr,
        string rightExpr,
        TypeRef typeRef,
        bool isNullable,
        int depth)
    {
        return typeRef.Kind switch
        {
            TypeKind.Primitive => $"StringComparer.Ordinal.Equals({leftExpr}, {rightExpr})",
            TypeKind.ValueType or TypeKind.Enum => $"{leftExpr} == {rightExpr}",
            TypeKind.JsonElement => isNullable
                ? $"DscEquality.NullableJsonElementEquals({leftExpr}, {rightExpr})"
                : $"DscEquality.JsonElementEquals({leftExpr}, {rightExpr})",
            TypeKind.Collection when typeRef.CSharpTypeName == "IReadOnlyList<JsonElement>" =>
                $"DscEquality.JsonSequenceEquals({leftExpr}, {rightExpr})",
            TypeKind.Collection when typeRef.CSharpTypeName == "IReadOnlyList<JsonElement?>" =>
                $"DscEquality.NullableJsonSequenceEquals({leftExpr}, {rightExpr})",
            TypeKind.Collection when typeRef.CSharpTypeName is "IReadOnlyList<IReadOnlyList<JsonElement>>" or "IReadOnlyList<IReadOnlyList<JsonElement>?>" =>
                $"DscEquality.JsonNestedSequenceEquals({leftExpr}, {rightExpr})",
            TypeKind.Collection when typeRef.CSharpTypeName is "IReadOnlyList<IReadOnlyList<JsonElement?>>" or "IReadOnlyList<IReadOnlyList<JsonElement?>?>" =>
                $"DscEquality.NullableJsonNestedSequenceEquals({leftExpr}, {rightExpr})",
            TypeKind.Collection when typeRef.ElementType is { Kind: TypeKind.Collection } elemCol
                && elemCol.ElementType?.Kind is not (TypeKind.Collection or TypeKind.Dictionary or TypeKind.JsonElement) =>
                $"DscEquality.NestedSequenceEquals({leftExpr}, {rightExpr})",
            TypeKind.Collection when typeRef.ElementType is { Kind: TypeKind.Collection or TypeKind.Dictionary } nestedElem =>
                $"DscEquality.SequenceEquals({leftExpr}, {rightExpr}, static (a{depth}, b{depth}) => {FormatEqualityExpressionCore($"a{depth}", $"b{depth}", nestedElem, typeRef.ElementIsNullable, depth + 1)})",
            TypeKind.Collection => $"DscEquality.SequenceEquals({leftExpr}, {rightExpr})",
            TypeKind.Dictionary when typeRef.CSharpTypeName is "IReadOnlyDictionary<string, JsonElement>" or "Dictionary<string, JsonElement>" =>
                $"DscEquality.JsonDictionaryEquals({leftExpr}, {rightExpr})",
            TypeKind.Dictionary when typeRef.CSharpTypeName is "IReadOnlyDictionary<string, JsonElement?>" or "Dictionary<string, JsonElement?>" =>
                $"DscEquality.NullableJsonDictionaryEquals({leftExpr}, {rightExpr})",
            TypeKind.Dictionary when typeRef.CSharpTypeName == "IReadOnlyDictionary<string, IReadOnlyList<JsonElement>>" =>
                $"DscEquality.JsonSequenceDictionaryEquals({leftExpr}, {rightExpr})",
            TypeKind.Dictionary when typeRef.CSharpTypeName == "IReadOnlyDictionary<string, IReadOnlyList<JsonElement?>>" =>
                $"DscEquality.NullableJsonSequenceDictionaryEquals({leftExpr}, {rightExpr})",
            TypeKind.Dictionary when typeRef.ElementType is { Kind: TypeKind.Collection } valCol
                && !typeRef.ElementIsNullable
                && valCol.ElementType?.Kind is not (TypeKind.Collection or TypeKind.Dictionary or TypeKind.JsonElement) =>
                $"DscEquality.SequenceDictionaryEquals({leftExpr}, {rightExpr})",
            TypeKind.Dictionary when typeRef.ElementType is { Kind: TypeKind.Collection or TypeKind.Dictionary } nestedVal =>
                $"DscEquality.DictionaryEquals({leftExpr}, {rightExpr}, static (a{depth}, b{depth}) => {FormatEqualityExpressionCore($"a{depth}", $"b{depth}", nestedVal, typeRef.ElementIsNullable, depth + 1)})",
            TypeKind.Dictionary => $"DscEquality.DictionaryEquals({leftExpr}, {rightExpr})",
            _ => $"EqualityComparer<{typeRef.FormatType(isNullable)}>.Default.Equals({leftExpr}, {rightExpr})"
        };
    }

    private static string FormatHashExpression(string propertyName, TypeRef typeRef, bool isNullable)
    {
        return FormatHashExpressionCore(propertyName, typeRef, isNullable, depth: 0);
    }

    private static string FormatHashExpressionCore(
        string valueExpr,
        TypeRef typeRef,
        bool isNullable,
        int depth)
    {
        return typeRef.Kind switch
        {
            TypeKind.Primitive => $"{valueExpr} is null ? 0 : StringComparer.Ordinal.GetHashCode({valueExpr})",
            TypeKind.ValueType or TypeKind.Enum => valueExpr,
            TypeKind.JsonElement => isNullable
                ? $"DscEquality.GetNullableJsonElementHashCode({valueExpr})"
                : $"DscEquality.GetJsonElementHashCode({valueExpr})",
            TypeKind.Collection when typeRef.CSharpTypeName == "IReadOnlyList<JsonElement>" =>
                $"DscEquality.GetJsonSequenceHashCode({valueExpr})",
            TypeKind.Collection when typeRef.CSharpTypeName == "IReadOnlyList<JsonElement?>" =>
                $"DscEquality.GetNullableJsonSequenceHashCode({valueExpr})",
            TypeKind.Collection when typeRef.CSharpTypeName is "IReadOnlyList<IReadOnlyList<JsonElement>>" or "IReadOnlyList<IReadOnlyList<JsonElement>?>" =>
                $"DscEquality.GetJsonNestedSequenceHashCode({valueExpr})",
            TypeKind.Collection when typeRef.CSharpTypeName is "IReadOnlyList<IReadOnlyList<JsonElement?>>" or "IReadOnlyList<IReadOnlyList<JsonElement?>?>" =>
                $"DscEquality.GetNullableJsonNestedSequenceHashCode({valueExpr})",
            TypeKind.Collection when typeRef.ElementType is { Kind: TypeKind.Collection } elemCol
                && elemCol.ElementType?.Kind is not (TypeKind.Collection or TypeKind.Dictionary or TypeKind.JsonElement) =>
                $"DscEquality.GetNestedSequenceHashCode({valueExpr})",
            TypeKind.Collection when typeRef.ElementType is { Kind: TypeKind.Collection or TypeKind.Dictionary } nestedElem =>
                $"DscEquality.GetSequenceHashCode({valueExpr}, static v{depth} => {FormatHashExpressionCore($"v{depth}", nestedElem, typeRef.ElementIsNullable, depth + 1)})",
            TypeKind.Collection => $"DscEquality.GetSequenceHashCode({valueExpr})",
            TypeKind.Dictionary when typeRef.CSharpTypeName is "IReadOnlyDictionary<string, JsonElement>" or "Dictionary<string, JsonElement>" =>
                $"DscEquality.GetJsonDictionaryHashCode({valueExpr})",
            TypeKind.Dictionary when typeRef.CSharpTypeName is "IReadOnlyDictionary<string, JsonElement?>" or "Dictionary<string, JsonElement?>" =>
                $"DscEquality.GetNullableJsonDictionaryHashCode({valueExpr})",
            TypeKind.Dictionary when typeRef.CSharpTypeName == "IReadOnlyDictionary<string, IReadOnlyList<JsonElement>>" =>
                $"DscEquality.GetJsonSequenceDictionaryHashCode({valueExpr})",
            TypeKind.Dictionary when typeRef.CSharpTypeName == "IReadOnlyDictionary<string, IReadOnlyList<JsonElement?>>" =>
                $"DscEquality.GetNullableJsonSequenceDictionaryHashCode({valueExpr})",
            TypeKind.Dictionary when typeRef.ElementType is { Kind: TypeKind.Collection } valCol
                && !typeRef.ElementIsNullable
                && valCol.ElementType?.Kind is not (TypeKind.Collection or TypeKind.Dictionary or TypeKind.JsonElement) =>
                $"DscEquality.GetSequenceDictionaryHashCode({valueExpr})",
            TypeKind.Dictionary when typeRef.ElementType is { Kind: TypeKind.Collection or TypeKind.Dictionary } nestedVal =>
                $"DscEquality.GetDictionaryHashCode({valueExpr}, static v{depth} => {FormatHashExpressionCore($"v{depth}", nestedVal, typeRef.ElementIsNullable, depth + 1)})",
            TypeKind.Dictionary => $"DscEquality.GetDictionaryHashCode({valueExpr})",
            _ => valueExpr
        };
    }

    private static HashSet<string> CollectEnumUsings() => new(StringComparer.Ordinal)
    {
        "System.Text.Json.Serialization"
    };

    private static HashSet<string> CollectUnionBaseUsings() => new(StringComparer.Ordinal)
    {
        "System.Text.Json.Serialization"
    };

    private static HashSet<string> CollectUnionVariantUsings(UnionVariantModel variant)
    {
        HashSet<string> usings = new(StringComparer.Ordinal);
        if (variant.PayloadType is not null && RequiresVariantCustomEquality(variant))
        {
            usings.Add("Shmuelie.Dsc.Json.Serialization");
        }

        if (variant.PayloadType?.Kind is TypeKind.Collection or TypeKind.Dictionary)
        {
            usings.Add("System.Collections.Generic");
        }

        if (variant.PayloadType?.CSharpTypeName.Contains("JsonElement", StringComparison.Ordinal) == true)
        {
            usings.Add("System.Text.Json");
        }

        return usings;
    }

    private static HashSet<string> CollectUnionConverterUsings(UnionModel unionModel)
    {
        HashSet<string> usings = new(StringComparer.Ordinal)
        {
            "System",
            "System.Text.Json",
            "System.Text.Json.Serialization",
            "System.Text.Json.Serialization.Metadata"
        };

        if (unionModel.Variants.Any(static v => v.PayloadType?.Kind is TypeKind.Collection or TypeKind.Dictionary))
        {
            usings.Add("System.Collections.Generic");
        }

        return usings;
    }

    private static HashSet<string> CollectRecordUsings(RecordModel record)
    {
        HashSet<string> usings = new(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            "System.Text.Json.Serialization"
        };

        if (record.Properties.Any(static p => p.Type.CSharpTypeName.Contains("JsonElement", StringComparison.Ordinal)))
        {
            usings.Add("System.Text.Json");
        }

        if (record.Properties.Any(static p => p.Type.Kind == TypeKind.ExternalDocument))
        {
            usings.Add("Shmuelie.Dsc.Json");
        }

        if (RequiresCustomEquality(record))
        {
            usings.Add("Shmuelie.Dsc.Json.Serialization");
        }

        return usings;
    }

    private static HashSet<string> CollectResourceUsings(
        RecordModel resource,
        string? publicContextName,
        string? perResourceContextName,
        string rootNamespace)
    {
        _ = perResourceContextName;
        HashSet<string> usings = new(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            "System.Diagnostics.CodeAnalysis",
            "System.Text.Json",
            "System.Text.Json.Serialization",
            "Shmuelie.Dsc.Json"
        };

        if (resource.HasNestedResources || string.Equals(resource.PropertiesRecordName, "JsonElement", StringComparison.Ordinal))
        {
            usings.Add("Shmuelie.Dsc.Json.Serialization");
        }

        if (publicContextName is not null && !string.Equals(resource.Namespace, rootNamespace, StringComparison.Ordinal))
        {
            usings.Add(rootNamespace);
        }

        return usings;
    }

    private static HashSet<string> CollectPerResourceContextUsings() => new(StringComparer.Ordinal)
    {
        "System.Collections.Generic",
        "System.Text.Json",
        "System.Text.Json.Serialization",
        "Shmuelie.Dsc.Json"
    };

    private static void AppendGeneratedHeader(StringBuilder builder)
    {
        builder.Append("// <auto-generated/>").Append(NewLine);
        builder.Append("#nullable enable").Append(NewLine).Append(NewLine);
    }

    private static void AppendSortedUsings(StringBuilder builder, HashSet<string> usings)
    {
        IOrderedEnumerable<string> sorted = usings
            .OrderBy(static u => string.Equals(u, "System", StringComparison.Ordinal) || u.StartsWith("System.", StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(static u => u, StringComparer.Ordinal);

        bool any = false;
        foreach (string ns in sorted)
        {
            builder.Append($"using {ns};").Append(NewLine);
            any = true;
        }

        if (any)
        {
            builder.Append(NewLine);
        }
    }

    private static void AppendSummary(StringBuilder builder, string? summary, string indent)
    {
        if (string.IsNullOrWhiteSpace(summary))
        {
            return;
        }

        builder.Append($"{indent}/// <summary>").Append(NewLine);
        builder.Append($"{indent}/// {summary}").Append(NewLine);
        builder.Append($"{indent}/// </summary>").Append(NewLine);
    }

    private static string CombinePath(string subFolder, string fileName)
    {
        return string.IsNullOrWhiteSpace(subFolder)
            ? fileName
            : $"{subFolder.Replace('\\', '/')}/{fileName}";
    }

    private static string EscapeStringLiteral(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
    }
}