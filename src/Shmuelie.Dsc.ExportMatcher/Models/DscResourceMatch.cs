using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.ExportMatcher;

/// <summary>
/// Describes the alignment and property comparison result for one resource.
/// </summary>
/// <param name="Type">The fully qualified DSC resource type name.</param>
/// <param name="ResolveName">The instance name in the resolve document, if present.</param>
/// <param name="ExportName">The instance name in the export document, if present.</param>
/// <param name="ResolveJsonPath">The JSONPath in the resolve document, if present.</param>
/// <param name="ExportJsonPath">The JSONPath in the export document, if present.</param>
/// <param name="Status">The resource alignment status.</param>
/// <param name="Similarity">The resource property similarity score in <c>0.0..1.0</c>.</param>
/// <param name="PropertyDiffs">The per-property comparison outcomes for this resource.</param>
public sealed record DscResourceMatch(
    string Type,
    string? ResolveName,
    string? ExportName,
    string? ResolveJsonPath,
    string? ExportJsonPath,
    DscResourceMatchStatus Status,
    double Similarity,
    IReadOnlyList<DscPropertyDiff> PropertyDiffs)
{
    /// <inheritdoc/>
    public bool Equals(DscResourceMatch? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(Type, other.Type, StringComparison.Ordinal)
            && string.Equals(ResolveName, other.ResolveName, StringComparison.Ordinal)
            && string.Equals(ExportName, other.ExportName, StringComparison.Ordinal)
            && string.Equals(ResolveJsonPath, other.ResolveJsonPath, StringComparison.Ordinal)
            && string.Equals(ExportJsonPath, other.ExportJsonPath, StringComparison.Ordinal)
            && Status == other.Status
            && Similarity.Equals(other.Similarity)
            && DscEquality.SequenceEquals(PropertyDiffs, other.PropertyDiffs);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Type, StringComparer.Ordinal);
        hash.Add(ResolveName, StringComparer.Ordinal);
        hash.Add(ExportName, StringComparer.Ordinal);
        hash.Add(ResolveJsonPath, StringComparer.Ordinal);
        hash.Add(ExportJsonPath, StringComparer.Ordinal);
        hash.Add(Status);
        hash.Add(Similarity);
        hash.Add(DscEquality.GetSequenceHashCode(PropertyDiffs));
        return hash.ToHashCode();
    }
}