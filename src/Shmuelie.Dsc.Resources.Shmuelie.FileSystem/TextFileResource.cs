using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.FileSystem;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.FileSystem/TextFile</c> resource instance.
/// </summary>
public sealed record TextFileResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for managed UTF-8 text files.
    /// </summary>
    public const string ResourceType = "Shmuelie.Dsc.FileSystem/TextFile";

    /// <summary>
    /// Initializes a new instance of the <see cref="TextFileResource"/> record.
    /// </summary>
    [SetsRequiredMembers]
    public TextFileResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the text file properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TextFileProperties? Properties { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties() =>
        Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieFileSystemResourcesJsonSerializerContext.Default.TextFileProperties);
}