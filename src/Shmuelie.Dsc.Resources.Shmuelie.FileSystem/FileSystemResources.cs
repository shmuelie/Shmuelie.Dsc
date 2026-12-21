using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.FileSystem;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.FileSystem/Directory</c> resource instance.
/// </summary>
public sealed record DirectoryResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for directory management.
    /// </summary>
    public const string ResourceType = "Shmuelie.Dsc.FileSystem/Directory";

    /// <summary>
    /// Initializes a new instance of the <see cref="DirectoryResource"/> record.
    /// </summary>
    [SetsRequiredMembers]
    public DirectoryResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the directory properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DirectoryProperties? Properties { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.FileSystem/FileCopy</c> resource instance.
/// </summary>
public sealed record FileCopyResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for SHA-256 verified file copies.
    /// </summary>
    public const string ResourceType = "Shmuelie.Dsc.FileSystem/FileCopy";

    /// <summary>
    /// Initializes a new instance of the <see cref="FileCopyResource"/> record.
    /// </summary>
    [SetsRequiredMembers]
    public FileCopyResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the file copy properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FileCopyProperties? Properties { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.FileSystem/SymbolicLink</c> resource instance.
/// </summary>
public sealed record SymbolicLinkResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for filesystem symbolic links.
    /// </summary>
    public const string ResourceType = "Shmuelie.Dsc.FileSystem/SymbolicLink";

    /// <summary>
    /// Initializes a new instance of the <see cref="SymbolicLinkResource"/> record.
    /// </summary>
    [SetsRequiredMembers]
    public SymbolicLinkResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the symbolic link properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SymbolicLinkProperties? Properties { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties);
    }
}