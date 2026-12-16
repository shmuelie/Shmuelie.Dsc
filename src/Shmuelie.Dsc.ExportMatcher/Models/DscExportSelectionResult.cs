using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.ExportMatcher;

/// <summary>
/// Contains the winning export candidate and the full ordered ranking.
/// </summary>
/// <param name="BestMatch">The highest-ranked export candidate.</param>
/// <param name="RankedCandidates">All candidates ordered from best to worst match.</param>
public sealed record DscExportSelectionResult(
    DscRankedExport BestMatch,
    IReadOnlyList<DscRankedExport> RankedCandidates)
{
    /// <inheritdoc/>
    public bool Equals(DscExportSelectionResult? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return EqualityComparer<DscRankedExport>.Default.Equals(BestMatch, other.BestMatch)
            && DscEquality.SequenceEquals(RankedCandidates, other.RankedCandidates);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            BestMatch,
            DscEquality.GetSequenceHashCode(RankedCandidates));
    }
}