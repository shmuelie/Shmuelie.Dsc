using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

/// <summary>Represents a <c>Shmuelie.Dsc.VisualStudio/VsInstance</c> resource instance.</summary>
public sealed record VsInstanceResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Visual Studio instance installation.</summary>
    public const string ResourceType = "Shmuelie.Dsc.VisualStudio/VsInstance";

    /// <summary>Initializes a new instance of the <see cref="VsInstanceResource"/> record.</summary>
    [SetsRequiredMembers]
    public VsInstanceResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Visual Studio instance properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VsInstanceProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties() =>
        Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceProperties);
}