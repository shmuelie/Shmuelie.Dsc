using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents an optional feature entry inside <see cref="OptionalFeatureListProperties"/>.
/// </summary>
public sealed record OptionalFeatureEntry
{
    /// <summary>
    /// Gets the Windows optional feature name (or wildcard filter during export), if specified.
    /// </summary>
    [JsonPropertyName("featureName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FeatureName { get; init; }

    /// <summary>
    /// Gets a read-only value indicating whether DISM recognizes the feature.
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the current or desired DISM state of the optional feature.
    /// </summary>
    [JsonPropertyName("state")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DismFeatureState? State { get; init; }

    /// <summary>
    /// Gets the human-readable display name of the optional feature, if present.
    /// </summary>
    [JsonPropertyName("displayName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DisplayName { get; init; }

    /// <summary>
    /// Gets the description of the optional feature, if present.
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    /// <summary>
    /// Gets the read-only restart requirement reported for this optional feature, if present.
    /// </summary>
    [JsonPropertyName("restartRequired")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OptionalFeatureRestartRequired? RestartRequired { get; init; }
}