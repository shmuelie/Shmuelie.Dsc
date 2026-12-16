using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows/FeatureOnDemandList</c> resource instance.
/// </summary>
public sealed record FeatureOnDemandListProperties
{
    /// <summary>
    /// Gets the array of Windows capability entries to query, configure, or filter.
    /// </summary>
    [JsonPropertyName("capabilities")]
    public required IReadOnlyList<FeatureOnDemandCapability> Capabilities { get; init; }

    /// <summary>
    /// Gets the read-only list of restart requirements reported by DISM, if present.
    /// </summary>
    [JsonPropertyName("_restartRequired")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscRestartRequired>? RestartRequired { get; init; }

    /// <inheritdoc/>
    public bool Equals(FeatureOnDemandListProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return DscEquality.SequenceEquals(Capabilities, other.Capabilities)
            && DscEquality.SequenceEquals(RestartRequired, other.RestartRequired);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            DscEquality.GetSequenceHashCode(Capabilities),
            DscEquality.GetSequenceHashCode(RestartRequired));
    }
}