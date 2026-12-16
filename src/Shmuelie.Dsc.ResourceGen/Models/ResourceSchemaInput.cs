namespace Shmuelie.Dsc.ResourceGen.Models;

/// <summary>
/// Represents a single resolved resource schema ready for mapping into C# types.
/// </summary>
public sealed record ResourceSchemaInput
{
    /// <summary>
    /// Gets the canonical DSC resource type identifier.
    /// </summary>
    public required string ResourceType { get; init; }

    /// <summary>
    /// Gets the raw JSON schema text.
    /// </summary>
    public required string SchemaJson { get; init; }

    /// <summary>
    /// Gets the optional explicit C# namespace override.
    /// </summary>
    public string? NamespaceOverride { get; init; }

    /// <summary>
    /// Gets the optional explicit base class name override (without <c>Resource</c> suffix).
    /// </summary>
    public string? ClassNameOverride { get; init; }

    /// <summary>
    /// Gets the optional explicit metadata type override.
    /// </summary>
    public string? MetadataTypeOverride { get; init; }
}
