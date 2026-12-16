using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows/OptionalFeatureList</c> resource instance.
/// </summary>
public sealed record OptionalFeatureListProperties
{
    /// <summary>
    /// Gets the array of Windows optional feature entries to query, configure, or filter.
    /// </summary>
    [JsonPropertyName("features")]
    public required IReadOnlyList<OptionalFeatureEntry> Features { get; init; }

    /// <summary>
    /// Gets the read-only list of restart requirements reported by DISM, if present.
    /// </summary>
    [JsonPropertyName("_restartRequired")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscRestartRequired>? RestartRequired { get; init; }

    /// <inheritdoc/>
    public bool Equals(OptionalFeatureListProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return DscEquality.SequenceEquals(Features, other.Features)
            && DscEquality.SequenceEquals(RestartRequired, other.RestartRequired);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            DscEquality.GetSequenceHashCode(Features),
            DscEquality.GetSequenceHashCode(RestartRequired));
    }
}