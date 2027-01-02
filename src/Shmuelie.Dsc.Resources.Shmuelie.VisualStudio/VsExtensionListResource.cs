using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

/// <summary>Represents a Visual Studio extension-list resource instance.</summary>
public sealed record VsExtensionListResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type for Visual Studio extension lists.</summary>
    public const string ResourceType = "Shmuelie.Dsc.VisualStudio/VsExtensionList";

    /// <summary>Initializes a new instance of the <see cref="VsExtensionListResource"/> record.</summary>
    [SetsRequiredMembers]
    public VsExtensionListResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the extension-list properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VsExtensionListProperties? Properties { get; init; }

    /// <summary>Gets the resource metadata, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties() => Properties is null ? null
        : JsonSerializer.SerializeToElement(Properties, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListProperties);
}