using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a <c>REG_MULTI_SZ</c> multi-string registry value.
/// </summary>
/// <param name="Value">The ordered list of strings.</param>
public sealed record RegistryMultiStringValueData(IReadOnlyList<string> Value) : RegistryValueData
{
    /// <inheritdoc/>
    public bool Equals(RegistryMultiStringValueData? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.SequenceEquals(Value, other.Value);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(base.GetHashCode(), DscEquality.GetSequenceHashCode(Value));
    }
}