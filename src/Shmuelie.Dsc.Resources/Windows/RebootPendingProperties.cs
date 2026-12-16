using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows/RebootPending</c> resource instance.
/// </summary>
public sealed record RebootPendingProperties
{
    /// <summary>
    /// Gets a value indicating whether the Windows system has a pending reboot.
    /// </summary>
    [JsonPropertyName("rebootPending")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? RebootPending { get; init; }

    /// <summary>
    /// Gets the read-only list of reasons why a reboot is pending, if any.
    /// </summary>
    [JsonPropertyName("reasons")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Reasons { get; init; }

    /// <inheritdoc/>
    public bool Equals(RebootPendingProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return RebootPending == other.RebootPending
            && DscEquality.SequenceEquals(Reasons, other.Reasons);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(RebootPending, DscEquality.GetSequenceHashCode(Reasons));
    }
}