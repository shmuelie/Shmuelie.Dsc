using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Shmuelie.Dsc.SchemaGen;

internal sealed record SchemaLocationInfo(
    string FilePath,
    TextSpan Span,
    LinePositionSpan LineSpan)
{
    public static SchemaLocationInfo? FromLocation(Location? location)
    {
        if (location is null || !location.IsInSource || location.SourceTree is null)
        {
            return null;
        }

        FileLinePositionSpan mapped = location.GetLineSpan();
        return new SchemaLocationInfo(mapped.Path, location.SourceSpan, mapped.Span);
    }

    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
}

internal sealed record SchemaDiagnosticInfo(
    string Id,
    SchemaLocationInfo? Location,
    EquatableArray<string> MessageArgs)
{
    public Diagnostic ToDiagnostic()
    {
        DiagnosticDescriptor descriptor = Id switch
        {
            "DSCSG001" => SchemaGenDiagnostics.TypeMustBePartial,
            "DSCSG002" => SchemaGenDiagnostics.UnsupportedPropertyType,
            "DSCSG003" => SchemaGenDiagnostics.InvalidRegexPattern,
            "DSCSG004" => SchemaGenDiagnostics.ConflictingConstraints,
            "DSCSG005" => SchemaGenDiagnostics.InvalidDefaultJson,
            "DSCSG006" => SchemaGenDiagnostics.DuplicateJsonPropertyName,
            _ => SchemaGenDiagnostics.UnsupportedPropertyType,
        };

        object[] args = new object[MessageArgs.Length];
        for (int i = 0; i < MessageArgs.Length; i++)
        {
            args[i] = MessageArgs[i];
        }

        return Diagnostic.Create(descriptor, Location?.ToLocation() ?? Microsoft.CodeAnalysis.Location.None, args);
    }
}

internal sealed record ContainingTypeDeclaration(
    string Keyword,
    string Name);

internal enum SchemaNodeKind
{
    String,
    Boolean,
    Integer,
    Number,
    Array,
    Dictionary,
    ObjectRef,
    AnyObject,
    Any,
    PolymorphicOneOf,
}

internal sealed record SchemaTypeModel(
    SchemaNodeKind Kind,
    bool EmitNullInTypeUnion,
    string? Format,
    string? RefName,
    SchemaTypeModel? ItemType,
    SchemaTypeModel? DictionaryValueType,
    EquatableArray<string> EnumStringValues,
    EquatableArray<long> EnumIntValues,
    EquatableArray<string> PolymorphicRefNames,
    string? TypeDiscriminatorPropertyName,
    string? TypeDiscriminatorValue);

internal sealed record SchemaPropertyModel(
    string JsonName,
    SchemaTypeModel Type,
    bool IsRequired,
    bool ReadOnly,
    bool WriteOnly,
    string? Description,
    int? MinLength,
    int? MaxLength,
    string? Pattern,
    double? Minimum,
    double? Maximum,
    int? MinItems,
    int? MaxItems,
    bool UniqueItems,
    string? FormatOverride,
    string? DefaultJson,
    EquatableArray<string> AllowedValues);

internal sealed record SchemaDefinitionModel(
    string DefName,
    string? Description,
    bool AdditionalProperties,
    SchemaTypeModel? ExtensionDataValueType,
    EquatableArray<SchemaPropertyModel> Properties,
    string? DiscriminatorPropertyName,
    string? DiscriminatorConstantValue);

internal sealed record SchemaDocumentModel(
    string SchemaUri,
    string Title,
    string? Description,
    bool AdditionalProperties,
    SchemaTypeModel? ExtensionDataValueType,
    EquatableArray<SchemaPropertyModel> Properties,
    EquatableArray<SchemaDefinitionModel> Definitions,
    EquatableArray<string> RootOneOfRefNames);

internal sealed record DirectSchemaTarget(
    string HintName,
    string? Namespace,
    EquatableArray<ContainingTypeDeclaration> ContainingTypes,
    string TypeKeyword,
    string TypeName,
    SchemaDocumentModel? Schema,
    EquatableArray<SchemaDiagnosticInfo> Diagnostics);

internal sealed record ContextSchemaEntry(
    string ConstName,
    SchemaDocumentModel Schema);

internal sealed record ContextSchemaTarget(
    string HintName,
    string? Namespace,
    EquatableArray<ContainingTypeDeclaration> ContainingTypes,
    string TypeKeyword,
    string TypeName,
    EquatableArray<ContextSchemaEntry> Entries,
    EquatableArray<SchemaDiagnosticInfo> Diagnostics);