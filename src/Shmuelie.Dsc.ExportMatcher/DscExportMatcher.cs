using Shmuelie.Dsc.ExportMatcher.Matching;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.ExportMatcher;

/// <summary>
/// Ranks candidate DSC exports against a resolved configuration using resource and property similarity only.
/// </summary>
/// <remarks>
/// Fallback alignment pairs remaining same-type resources by property similarity (with name and ancestor bonuses)
/// even when instance names differ; callers requiring strict name identity or a minimum acceptance score should
/// check <see cref="DscResourceMatch.ResolveName"/>, <see cref="DscResourceMatch.ExportName"/>, and
/// <see cref="DscRankedExport.Score"/>.
/// </remarks>
public static class DscExportMatcher
{
    /// <summary>
    /// Compares <paramref name="exports"/> against <paramref name="resolve"/> and returns the ranked results with
    /// <see cref="DscExportSelectionResult.BestMatch"/>.
    /// </summary>
    /// <param name="resolve">The target resolved configuration document.</param>
    /// <param name="exports">One or more candidate exported configuration documents.</param>
    /// <param name="options">Optional matching, scoring, and complexity-limit options.</param>
    /// <returns>The selection result containing the winning export and all ranked candidates.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resolve"/> or <paramref name="exports"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="exports"/> is empty or contains a <see langword="null"/> element.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="DscExportMatchOptions.ExtraResourcePenaltyWeight"/> is negative or non-finite, or a limit option is less than <c>1</c>.
    /// </exception>
    /// <exception cref="InvalidOperationException">Scoring a candidate exceeds <see cref="DscExportMatchOptions.MaxPropertyComparisons"/>.</exception>
    public static DscExportSelectionResult SelectBestMatch(
        DscConfigurationDocumentBase resolve,
        IReadOnlyList<DscExportCandidate> exports,
        DscExportMatchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(resolve);
        ArgumentNullException.ThrowIfNull(exports);
        if (exports.Count == 0)
        {
            throw new ArgumentException("At least one export candidate is required.", nameof(exports));
        }

        options ??= new DscExportMatchOptions();
        if (double.IsNaN(options.ExtraResourcePenaltyWeight)
            || double.IsInfinity(options.ExtraResourcePenaltyWeight)
            || options.ExtraResourcePenaltyWeight < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "ExtraResourcePenaltyWeight must be non-negative and finite.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxOptimalAssignmentSize, 1, nameof(options));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxPropertyComparisons, 1, nameof(options));

        IReadOnlyList<ExtractedResource> resolveResources = DscResourceExtractor.ExtractResolveResources(resolve);
        List<(DscRankedExport Entry, int Index)> scored = new(exports.Count);

        for (int i = 0; i < exports.Count; i++)
        {
            DscExportCandidate candidate = exports[i] ?? throw new ArgumentException($"Export candidate at index {i} cannot be null.", nameof(exports));
            IReadOnlyList<ExtractedResource> exportResources = DscResourceExtractor.ExtractExportResources(candidate.Document);
            IReadOnlyList<DscResourceMatch> matches = DscResourceAligner.Align(
                resolveResources,
                exportResources,
                options,
                out int matchedProps,
                out int conflictedProps,
                out int missingProps,
                out int extraProps);

            int matchedResources = matches.Count(static match => match.Status == DscResourceMatchStatus.Matched);
            int driftedResources = matches.Count(static match => match.Status == DscResourceMatchStatus.Drifted);
            int missingResources = matches.Count(static match => match.Status == DscResourceMatchStatus.MissingInExport);
            int extraResources = matches.Count(static match => match.Status == DscResourceMatchStatus.ExtraInExport);

            double score = ComputeScore(
                resolveResources.Count,
                matches,
                extraResources,
                options.ExtraResourcePenaltyWeight);

            DscRankedExport entry = new(
                candidate,
                Rank: 0,
                score,
                matchedResources,
                driftedResources,
                missingResources,
                extraResources,
                matchedProps,
                conflictedProps,
                missingProps,
                extraProps,
                matches);

            scored.Add((entry, i));
        }

        DscRankedExport[] ordered = scored
            .OrderByDescending(static item => item.Entry.Score)
            .ThenByDescending(static item => item.Entry.MatchedResourceCount + item.Entry.DriftedResourceCount)
            .ThenByDescending(static item => item.Entry.MatchedResourceCount)
            .ThenBy(static item => item.Entry.ConflictedPropertyCount + item.Entry.MissingPropertyCount)
            .ThenBy(static item => item.Entry.ExtraResourceCount)
            .ThenBy(static item => item.Entry.ExtraPropertyCount)
            .ThenBy(static item => item.Index)
            .Select(static (item, rankIndex) => item.Entry with { Rank = rankIndex + 1 })
            .ToArray();

        return new DscExportSelectionResult(ordered[0], Array.AsReadOnly(ordered));
    }

    private static double ComputeScore(
        int resolveCount,
        IReadOnlyList<DscResourceMatch> matches,
        int extraResources,
        double extraPenaltyWeight)
    {
        if (resolveCount == 0)
        {
            return 1.0 / (1.0 + (extraResources * extraPenaltyWeight));
        }

        double similaritySum = matches
            .Where(static match => match.Status != DscResourceMatchStatus.ExtraInExport)
            .Sum(static match => match.Similarity);

        double baseScore = similaritySum / resolveCount;
        double extraPenalty = extraResources * extraPenaltyWeight / Math.Max(1, resolveCount + extraResources);
        return Math.Clamp(baseScore - extraPenalty, 0.0, 1.0);
    }
}