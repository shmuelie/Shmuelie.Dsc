using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.VisualStudio;

/// <summary>
/// Represents a <c>Microsoft.VisualStudio.DSC/VSComponents</c> resource instance.
/// </summary>
public sealed record VSComponentsResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for Visual Studio components.
    /// </summary>
    public const string ResourceType = "Microsoft.VisualStudio.DSC/VSComponents";

    /// <summary>
    /// Initializes a new instance of the <see cref="VSComponentsResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public VSComponentsResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the Visual Studio components properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VSComponentsProperties? Properties { get; init; }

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
            : JsonSerializer.SerializeToElement(Properties, VisualStudioResourcesJsonSerializerContext.Default.VSComponentsProperties);
    }
}