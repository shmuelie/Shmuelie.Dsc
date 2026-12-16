using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a <c>REG_BINARY</c> byte-array registry value.
/// </summary>
/// <param name="Value">The sequence of bytes.</param>
public sealed record RegistryBinaryValueData(IReadOnlyList<byte> Value) : RegistryValueData
{
    /// <inheritdoc/>
    public bool Equals(RegistryBinaryValueData? other)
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