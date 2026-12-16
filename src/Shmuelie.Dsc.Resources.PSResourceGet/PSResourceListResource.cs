using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.PSResourceGet;

/// <summary>
/// Represents a <c>Microsoft.PowerShell.PSResourceGet/PSResourceList</c> resource instance.
/// </summary>
public sealed record PSResourceListResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for PSResourceGet resource lists.
    /// </summary>
    public const string ResourceType = "Microsoft.PowerShell.PSResourceGet/PSResourceList";

    /// <summary>
    /// Initializes a new instance of the <see cref="PSResourceListResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public PSResourceListResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the PSResourceList properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PSResourceListProperties? Properties { get; init; }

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
            : JsonSerializer.SerializeToElement(Properties, PSResourceGetResourcesJsonSerializerContext.Default.PSResourceListProperties);
    }
}