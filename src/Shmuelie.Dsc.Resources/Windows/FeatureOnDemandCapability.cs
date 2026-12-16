using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a capability entry inside <see cref="FeatureOnDemandListProperties"/>.
/// </summary>
public sealed record FeatureOnDemandCapability
{
    /// <summary>
    /// Gets the DISM capability identity string (or wildcard filter during export), if specified.
    /// </summary>
    [JsonPropertyName("identity")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Identity { get; init; }

    /// <summary>
    /// Gets a read-only value indicating whether DISM recognizes the capability.
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the current or desired DISM state of the capability.
    /// </summary>
    [JsonPropertyName("state")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DismFeatureState? State { get; init; }

    /// <summary>
    /// Gets the human-readable display name of the capability, if present.
    /// </summary>
    [JsonPropertyName("displayName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DisplayName { get; init; }

    /// <summary>
    /// Gets the description of the capability, if present.
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    /// <summary>
    /// Gets the download size in bytes, if present.
    /// </summary>
    [JsonPropertyName("downloadSize")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? DownloadSize { get; init; }

    /// <summary>
    /// Gets the install size on disk in bytes, if present.
    /// </summary>
    [JsonPropertyName("installSize")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? InstallSize { get; init; }
}