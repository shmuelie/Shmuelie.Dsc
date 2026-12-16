using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a built-in <c>Microsoft.Windows/FeatureOnDemandList</c> resource instance.
/// </summary>
public sealed record FeatureOnDemandListResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for FeatureOnDemandList.
    /// </summary>
    public const string ResourceType = "Microsoft.Windows/FeatureOnDemandList";

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureOnDemandListResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public FeatureOnDemandListResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the FeatureOnDemandList properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FeatureOnDemandListProperties? Properties { get; init; }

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
            : JsonSerializer.SerializeToElement(Properties, DscBuiltinResourcesJsonSerializerContext.Default.FeatureOnDemandListProperties);
    }
}