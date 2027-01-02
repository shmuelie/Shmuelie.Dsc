using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Windows;

/// <summary>Represents a <c>Shmuelie.Dsc.Windows/DevDrive</c> resource instance.</summary>
public sealed record DevDriveResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Windows Dev Drives.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Windows/DevDrive";

    /// <summary>Initializes a new instance of the <see cref="DevDriveResource"/> record.</summary>
    [SetsRequiredMembers]
    public DevDriveResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Dev Drive properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DevDriveProperties? Properties { get; init; }

    /// <summary>Gets the metadata attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties() =>
        Properties is null ? null : JsonSerializer.SerializeToElement(
            Properties, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveProperties);
}