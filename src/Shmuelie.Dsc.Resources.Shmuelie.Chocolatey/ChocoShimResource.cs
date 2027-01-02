using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;

/// <summary>Represents a <c>Shmuelie.Dsc.Chocolatey/ChocoShim</c> resource instance.</summary>
public sealed record ChocoShimResource : DscConfigurationResourceBase
{
    /// <summary>Gets the canonical DSC resource type identifier for Chocolatey shims.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Chocolatey/ChocoShim";

    /// <summary>Initializes a new instance of the <see cref="ChocoShimResource"/> record.</summary>
    [SetsRequiredMembers]
    public ChocoShimResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the shim properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChocoShimProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties() =>
        Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoShimProperties);
}