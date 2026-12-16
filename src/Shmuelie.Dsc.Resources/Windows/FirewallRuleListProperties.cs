using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows/FirewallRuleList</c> resource instance.
/// </summary>
public sealed record FirewallRuleListProperties
{
    /// <summary>
    /// Gets the array of firewall rules to get, set, or use as export filters.
    /// </summary>
    [JsonPropertyName("rules")]
    public required IReadOnlyList<FirewallRule> Rules { get; init; }

    /// <inheritdoc/>
    public bool Equals(FirewallRuleListProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && DscEquality.SequenceEquals(Rules, other.Rules);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return DscEquality.GetSequenceHashCode(Rules);
    }
}