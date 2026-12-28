using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Store;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Store/App</c> resource instance.
/// </summary>
public sealed record StoreAppResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Microsoft Store apps managed via <c>store.exe</c>.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Store/App";

    /// <summary>Initializes a new instance of the <see cref="StoreAppResource"/> record.</summary>
    [SetsRequiredMembers]
    public StoreAppResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Store app properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StoreAppProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Store/AppUpdates</c> resource instance.
/// </summary>
public sealed record StoreAppUpdatesResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for bulk Microsoft Store app updates via <c>store.exe</c>.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Store/AppUpdates";

    /// <summary>Initializes a new instance of the <see cref="StoreAppUpdatesResource"/> record.</summary>
    [SetsRequiredMembers]
    public StoreAppUpdatesResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Store app updates properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StoreAppUpdatesProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesProperties);
    }
}