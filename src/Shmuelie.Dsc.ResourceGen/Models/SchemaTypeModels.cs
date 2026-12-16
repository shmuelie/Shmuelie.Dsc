namespace Shmuelie.Dsc.ResourceGen.Models;

/// <summary>
/// Identifies the serialization and equality category of a resolved C# type reference.
/// </summary>
internal enum TypeKind
{
    Primitive,
    ValueType,
    Enum,
    Record,
    Union,
    Collection,
    Dictionary,
    JsonElement,
    ExternalDocument
}

/// <summary>
/// Represents a resolved C# type reference used by a property, array element, dictionary value, or union variant.
/// </summary>
internal sealed record TypeRef(
    string CSharpTypeName,
    TypeKind Kind,
    bool IsValueType,
    string? TargetNamespace = null,
    IReadOnlyList<string>? RequiredSerializableTypes = null,
    TypeRef? ElementType = null,
    bool ElementIsNullable = false)
{
    /// <summary>
    /// Formats the C# type annotation with nullable suffix when <paramref name="isNullable"/> is <see langword="true"/>.
    /// </summary>
    internal string FormatType(bool isNullable)
    {
        if (!isNullable || CSharpTypeName.EndsWith('?'))
        {
            return CSharpTypeName;
        }

        return $"{CSharpTypeName}?";
    }
}

/// <summary>
/// Represents one property on a generated C# record.
/// </summary>
internal sealed record PropertyModel(
    string JsonName,
    string CSharpName,
    TypeRef Type,
    bool IsRequired,
    bool IsNullable,
    string? Summary,
    bool IsExtensionData = false,
    bool IsReadOnly = false,
    bool IsWriteOnly = false);

/// <summary>
/// Represents a generated C# record (either a resource class or a property/sub-object record).
/// </summary>
internal sealed record RecordModel(
    string Namespace,
    string Name,
    string? Summary,
    IReadOnlyList<PropertyModel> Properties,
    string? ResourceTypeConstant = null,
    string? PropertiesRecordName = null,
    string? MetadataTypeName = null,
    bool FriendAssembly = false,
    bool HasNestedResources = false);

/// <summary>
/// Represents a member of a generated string-backed enum.
/// </summary>
internal sealed record EnumMemberModel(
    string JsonName,
    string CSharpName,
    string? Summary);

/// <summary>
/// Represents a generated C# enum using <c>JsonStringEnumConverter&lt;T&gt;</c>.
/// </summary>
internal sealed record EnumModel(
    string Namespace,
    string Name,
    string? Summary,
    IReadOnlyList<EnumMemberModel> Members);

/// <summary>
/// Identifies the JSON representation of a discriminated union variant.
/// </summary>
internal enum UnionVariantKind
{
    StringLiteral,
    TaggedObject
}

/// <summary>
/// Represents one variant of a discriminated union type.
/// </summary>
internal sealed record UnionVariantModel(
    UnionVariantKind Kind,
    string JsonKeyOrLiteral,
    string RecordName,
    TypeRef? PayloadType,
    bool PayloadIsNullable,
    string? Summary);

/// <summary>
/// Represents a discriminated union abstract record, its sealed variants, and its custom AOT-safe JSON converter.
/// </summary>
internal sealed record UnionModel(
    string Namespace,
    string Name,
    string ConverterName,
    string? Summary,
    IReadOnlyList<UnionVariantModel> Variants);

/// <summary>
/// Represents the complete set of generated types for a single DSC resource schema.
/// </summary>
internal sealed record ResourcePlan(
    string ResourceType,
    string Namespace,
    string SubFolder,
    RecordModel ResourceRecord,
    IReadOnlyList<RecordModel> Records,
    IReadOnlyList<EnumModel> Enums,
    IReadOnlyList<UnionModel> Unions,
    IReadOnlyList<string> SerializableTypes,
    IReadOnlyList<string> Warnings);