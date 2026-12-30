using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.WinGet;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.WinGet/WinGetPin</c> resource instance.
/// </summary>
public sealed record WinGetPinResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for WinGet package pins.</summary>
    public const string ResourceType = "Shmuelie.Dsc.WinGet/WinGetPin";

    /// <summary>Initializes a new instance of the <see cref="WinGetPinResource"/> record.</summary>
    [SetsRequiredMembers]
    public WinGetPinResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the WinGet pin properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WinGetPinProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinProperties);
    }
}