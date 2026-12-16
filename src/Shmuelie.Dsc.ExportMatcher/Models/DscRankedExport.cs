using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.ExportMatcher;

/// <summary>
/// Represents the ranking, aggregate counts, and resource-level diffs for one export candidate.
/// </summary>
/// <param name="Candidate">The evaluated export candidate.</param>
/// <param name="Rank">The 1-based rank among all evaluated candidates.</param>
/// <param name="Score">The overall similarity score in <c>0.0..1.0</c>.</param>
/// <param name="MatchedResourceCount">The count of fully matched resolve resources.</param>
/// <param name="DriftedResourceCount">The count of paired resolve resources with drifted properties.</param>
/// <param name="MissingResourceCount">The count of resolve resources missing from the export.</param>
/// <param name="ExtraResourceCount">The count of unmatched extra resources in the export.</param>
/// <param name="MatchedPropertyCount">The total count of matched properties across paired resources.</param>
/// <param name="ConflictedPropertyCount">The total count of conflicted properties across paired resources.</param>
/// <param name="MissingPropertyCount">The total count of missing desired properties.</param>
/// <param name="ExtraPropertyCount">The total count of extra observed properties in the export.</param>
/// <param name="ResourceMatches">The per-resource match details.</param>
public sealed record DscRankedExport(
    DscExportCandidate Candidate,
    int Rank,
    double Score,
    int MatchedResourceCount,
    int DriftedResourceCount,
    int MissingResourceCount,
    int ExtraResourceCount,
    int MatchedPropertyCount,
    int ConflictedPropertyCount,
    int MissingPropertyCount,
    int ExtraPropertyCount,
    IReadOnlyList<DscResourceMatch> ResourceMatches)
{
    /// <inheritdoc/>
    public bool Equals(DscRankedExport? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return EqualityComparer<DscExportCandidate>.Default.Equals(Candidate, other.Candidate)
            && Rank == other.Rank
            && Score.Equals(other.Score)
            && MatchedResourceCount == other.MatchedResourceCount
            && DriftedResourceCount == other.DriftedResourceCount
            && MissingResourceCount == other.MissingResourceCount
            && ExtraResourceCount == other.ExtraResourceCount
            && MatchedPropertyCount == other.MatchedPropertyCount
            && ConflictedPropertyCount == other.ConflictedPropertyCount
            && MissingPropertyCount == other.MissingPropertyCount
            && ExtraPropertyCount == other.ExtraPropertyCount
            && DscEquality.SequenceEquals(ResourceMatches, other.ResourceMatches);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Candidate);
        hash.Add(Rank);
        hash.Add(Score);
        hash.Add(MatchedResourceCount);
        hash.Add(DriftedResourceCount);
        hash.Add(MissingResourceCount);
        hash.Add(ExtraResourceCount);
        hash.Add(MatchedPropertyCount);
        hash.Add(ConflictedPropertyCount);
        hash.Add(MissingPropertyCount);
        hash.Add(ExtraPropertyCount);
        hash.Add(DscEquality.GetSequenceHashCode(ResourceMatches));
        return hash.ToHashCode();
    }
}