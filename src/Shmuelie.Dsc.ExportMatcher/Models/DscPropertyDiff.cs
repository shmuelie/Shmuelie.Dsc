using System.Text.Json;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.ExportMatcher;

/// <summary>
/// Describes the comparison outcome for a single property path or array item.
/// </summary>
/// <param name="PropertyPath">The relative property path within the resource state.</param>
/// <param name="Kind">The diff classification.</param>
/// <param name="DesiredValue">The desired JSON value from resolve, or default if not applicable.</param>
/// <param name="ObservedValue">The observed JSON value from export, or default if missing.</param>
public sealed record DscPropertyDiff(
    string PropertyPath,
    DscPropertyDiffKind Kind,
    JsonElement DesiredValue,
    JsonElement ObservedValue)
{
    /// <inheritdoc/>
    public bool Equals(DscPropertyDiff? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(PropertyPath, other.PropertyPath, StringComparison.Ordinal)
            && Kind == other.Kind
            && DscEquality.JsonElementEquals(DesiredValue, other.DesiredValue)
            && DscEquality.JsonElementEquals(ObservedValue, other.ObservedValue);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            PropertyPath is null ? 0 : StringComparer.Ordinal.GetHashCode(PropertyPath),
            Kind,
            DscEquality.GetJsonElementHashCode(DesiredValue),
            DscEquality.GetJsonElementHashCode(ObservedValue));
    }
}