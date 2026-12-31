using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Chocolatey/ChocoInstaller</c> resource instance.
/// </summary>
public sealed record ChocoInstallerResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for the Chocolatey CLI installer resource.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Chocolatey/ChocoInstaller";

    /// <summary>Initializes a new instance of the <see cref="ChocoInstallerResource"/> record.</summary>
    [SetsRequiredMembers]
    public ChocoInstallerResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Chocolatey installer properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChocoInstallerProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties);
    }
}