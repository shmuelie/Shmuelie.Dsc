namespace Shmuelie.Dsc.ExportMatcher.Matching;

/// <summary>
/// Aligns resolve leaf resources to candidate export leaf resources by resource type, name, and state similarity.
/// </summary>
internal static class DscResourceAligner
{
    /// <summary>
    /// Aligns <paramref name="resolveResources"/> against <paramref name="exportResources"/> and aggregates property diff counts.
    /// </summary>
    /// <param name="resolveResources">Resources extracted from the target resolve configuration.</param>
    /// <param name="exportResources">Resources extracted from the candidate export configuration.</param>
    /// <param name="options">Matching options controlling existence checks.</param>
    /// <param name="matchedPropCount">Total count of matched desired properties across paired resources.</param>
    /// <param name="conflictedPropCount">Total count of conflicted properties across paired resources.</param>
    /// <param name="missingPropCount">Total count of missing desired properties.</param>
    /// <param name="extraPropCount">Total count of extra observed properties.</param>
    /// <returns>The list of per-resource match outcomes.</returns>
    internal static IReadOnlyList<DscResourceMatch> Align(
        IReadOnlyList<ExtractedResource> resolveResources,
        IReadOnlyList<ExtractedResource> exportResources,
        DscExportMatchOptions options,
        out int matchedPropCount,
        out int conflictedPropCount,
        out int missingPropCount,
        out int extraPropCount)
    {
        matchedPropCount = 0;
        conflictedPropCount = 0;
        missingPropCount = 0;
        extraPropCount = 0;

        ComparisonBudget budget = new(options.MaxPropertyComparisons);
        List<DscResourceMatch> matches = [];
        Dictionary<string, List<ExtractedResource>> resolveByType = GroupByType(resolveResources);
        Dictionary<string, List<ExtractedResource>> exportByType = GroupByType(exportResources);

        foreach ((string type, List<ExtractedResource> resolveGroup) in resolveByType)
        {
            if (!exportByType.TryGetValue(type, out List<ExtractedResource>? exportGroup) || exportGroup.Count == 0)
            {
                foreach (ExtractedResource resolveItem in resolveGroup)
                {
                    PropertyComparisonResult missingOnly = DscPropertyComparer.CompareMissingResource(resolveItem.State, budget);
                    missingPropCount += missingOnly.MissingCount;
                    matches.Add(new DscResourceMatch(
                        type,
                        resolveItem.Name,
                        null,
                        resolveItem.JsonPath,
                        null,
                        DscResourceMatchStatus.MissingInExport,
                        0.0,
                        missingOnly.Diffs));
                }

                continue;
            }

            bool[] usedResolve = new bool[resolveGroup.Count];
            bool[] usedExport = new bool[exportGroup.Count];

            // Pair unique (Type, Name) matches first.
            Dictionary<string, int> resolveNameCounts = CountNames(resolveGroup);
            Dictionary<string, int> exportNameCounts = CountNames(exportGroup);
            for (int r = 0; r < resolveGroup.Count; r++)
            {
                string? name = resolveGroup[r].Name;
                if (name is null
                    || resolveNameCounts[name] != 1
                    || !exportNameCounts.TryGetValue(name, out int exportCount)
                    || exportCount != 1)
                {
                    continue;
                }

                int e = exportGroup.FindIndex(item => string.Equals(item.Name, name, StringComparison.Ordinal));
                if (e >= 0)
                {
                    usedResolve[r] = true;
                    usedExport[e] = true;
                    PropertyComparisonResult comparison = DscPropertyComparer.Compare(resolveGroup[r].State, exportGroup[e].State, options, budget);
                    Accumulate(comparison, ref matchedPropCount, ref conflictedPropCount, ref missingPropCount, ref extraPropCount);
                    matches.Add(CreateMatchedRecord(type, resolveGroup[r], exportGroup[e], comparison));
                }
            }

            int[] remainingResolve = Enumerable.Range(0, resolveGroup.Count).Where(i => !usedResolve[i]).ToArray();
            int[] remainingExport = Enumerable.Range(0, exportGroup.Count).Where(i => !usedExport[i]).ToArray();

            if (remainingResolve.Length > 0 && remainingExport.Length > 0)
            {
                if (remainingResolve.Length <= options.MaxOptimalAssignmentSize
                    && remainingExport.Length <= options.MaxOptimalAssignmentSize)
                {
                    PropertyComparisonResult[,] comparisons = new PropertyComparisonResult[remainingResolve.Length, remainingExport.Length];
                    double[,] weights = new double[remainingResolve.Length, remainingExport.Length];
                    for (int i = 0; i < remainingResolve.Length; i++)
                    {
                        ExtractedResource rItem = resolveGroup[remainingResolve[i]];
                        for (int j = 0; j < remainingExport.Length; j++)
                        {
                            ExtractedResource eItem = exportGroup[remainingExport[j]];
                            PropertyComparisonResult cmp = DscPropertyComparer.Compare(rItem.State, eItem.State, options, budget);
                            comparisons[i, j] = cmp;
                            double nameBonus = rItem.Name is not null && string.Equals(rItem.Name, eItem.Name, StringComparison.Ordinal)
                                ? 0.25
                                : 0.0;
                            double ancestorBonus = 0.05 * AncestorOverlap(rItem.Ancestors, eItem.Ancestors);
                            weights[i, j] = cmp.Similarity + nameBonus + ancestorBonus;
                        }
                    }

                    int[] assignment = OptimalAssignment.Maximize(weights, remainingResolve.Length, remainingExport.Length);
                    for (int i = 0; i < remainingResolve.Length; i++)
                    {
                        int rIndex = remainingResolve[i];
                        int matchedColumn = assignment[i];
                        if (matchedColumn < 0)
                        {
                            continue;
                        }

                        int eIndex = remainingExport[matchedColumn];
                        usedResolve[rIndex] = true;
                        usedExport[eIndex] = true;
                        PropertyComparisonResult comparison = comparisons[i, matchedColumn];
                        Accumulate(comparison, ref matchedPropCount, ref conflictedPropCount, ref missingPropCount, ref extraPropCount);
                        matches.Add(CreateMatchedRecord(type, resolveGroup[rIndex], exportGroup[eIndex], comparison));
                    }
                }
                else
                {
                    // Greedy fallback keeps large duplicate-type groups bounded without O(R*E) matrix storage or O(N^3) solve.
                    bool[] assignedColumn = new bool[remainingExport.Length];
                    for (int i = 0; i < remainingResolve.Length; i++)
                    {
                        int rIndex = remainingResolve[i];
                        ExtractedResource rItem = resolveGroup[rIndex];
                        int bestColumn = -1;
                        double bestWeight = -1.0;
                        PropertyComparisonResult? bestComparison = null;

                        for (int j = 0; j < remainingExport.Length; j++)
                        {
                            if (assignedColumn[j])
                            {
                                continue;
                            }

                            ExtractedResource eItem = exportGroup[remainingExport[j]];
                            PropertyComparisonResult cmp = DscPropertyComparer.Compare(rItem.State, eItem.State, options, budget);
                            double nameBonus = rItem.Name is not null && string.Equals(rItem.Name, eItem.Name, StringComparison.Ordinal)
                                ? 0.25
                                : 0.0;
                            double ancestorBonus = 0.05 * AncestorOverlap(rItem.Ancestors, eItem.Ancestors);
                            double weight = cmp.Similarity + nameBonus + ancestorBonus;

                            if (weight > bestWeight)
                            {
                                bestWeight = weight;
                                bestColumn = j;
                                bestComparison = cmp;
                            }
                        }

                        if (bestColumn >= 0 && bestComparison is not null)
                        {
                            int eIndex = remainingExport[bestColumn];
                            assignedColumn[bestColumn] = true;
                            usedResolve[rIndex] = true;
                            usedExport[eIndex] = true;
                            Accumulate(bestComparison, ref matchedPropCount, ref conflictedPropCount, ref missingPropCount, ref extraPropCount);
                            matches.Add(CreateMatchedRecord(type, rItem, exportGroup[eIndex], bestComparison));
                        }
                    }
                }
            }

            for (int r = 0; r < resolveGroup.Count; r++)
            {
                if (usedResolve[r])
                {
                    continue;
                }

                PropertyComparisonResult missingOnly = DscPropertyComparer.CompareMissingResource(resolveGroup[r].State, budget);
                missingPropCount += missingOnly.MissingCount;
                matches.Add(new DscResourceMatch(
                    type,
                    resolveGroup[r].Name,
                    null,
                    resolveGroup[r].JsonPath,
                    null,
                    DscResourceMatchStatus.MissingInExport,
                    0.0,
                    missingOnly.Diffs));
            }

            for (int e = 0; e < exportGroup.Count; e++)
            {
                if (usedExport[e])
                {
                    continue;
                }

                PropertyComparisonResult extraOnly = DscPropertyComparer.CompareExtraResource(exportGroup[e].State, budget);
                extraPropCount += extraOnly.ExtraCount;
                matches.Add(new DscResourceMatch(
                    type,
                    null,
                    exportGroup[e].Name,
                    null,
                    exportGroup[e].JsonPath,
                    DscResourceMatchStatus.ExtraInExport,
                    0.0,
                    extraOnly.Diffs));
            }
        }

        foreach ((string type, List<ExtractedResource> exportGroup) in exportByType)
        {
            if (resolveByType.ContainsKey(type))
            {
                continue;
            }

            foreach (ExtractedResource exportItem in exportGroup)
            {
                PropertyComparisonResult extraOnly = DscPropertyComparer.CompareExtraResource(exportItem.State, budget);
                extraPropCount += extraOnly.ExtraCount;
                matches.Add(new DscResourceMatch(
                    type,
                    null,
                    exportItem.Name,
                    null,
                    exportItem.JsonPath,
                    DscResourceMatchStatus.ExtraInExport,
                    0.0,
                    extraOnly.Diffs));
            }
        }

        return matches.AsReadOnly();
    }

    private static DscResourceMatch CreateMatchedRecord(
        string type,
        ExtractedResource resolveItem,
        ExtractedResource exportItem,
        PropertyComparisonResult comparison)
    {
        DscResourceMatchStatus status = comparison.ConflictedCount == 0 && comparison.MissingCount == 0
            ? DscResourceMatchStatus.Matched
            : DscResourceMatchStatus.Drifted;
        return new DscResourceMatch(
            type,
            resolveItem.Name,
            exportItem.Name,
            resolveItem.JsonPath,
            exportItem.JsonPath,
            status,
            comparison.Similarity,
            comparison.Diffs);
    }

    private static void Accumulate(
        PropertyComparisonResult comparison,
        ref int matched,
        ref int conflicted,
        ref int missing,
        ref int extra)
    {
        matched += comparison.MatchedCount;
        conflicted += comparison.ConflictedCount;
        missing += comparison.MissingCount;
        extra += comparison.ExtraCount;
    }

    private static Dictionary<string, List<ExtractedResource>> GroupByType(IReadOnlyList<ExtractedResource> items)
    {
        Dictionary<string, List<ExtractedResource>> groups = new(StringComparer.Ordinal);
        foreach (ExtractedResource item in items)
        {
            if (!groups.TryGetValue(item.Type, out List<ExtractedResource>? list))
            {
                list = [];
                groups[item.Type] = list;
            }

            list.Add(item);
        }

        return groups;
    }

    private static Dictionary<string, int> CountNames(List<ExtractedResource> items)
    {
        Dictionary<string, int> counts = new(StringComparer.Ordinal);
        foreach (ExtractedResource item in items)
        {
            if (item.Name is not null)
            {
                counts[item.Name] = counts.GetValueOrDefault(item.Name) + 1;
            }
        }

        return counts;
    }

    private static double AncestorOverlap(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (left.Count == 0 || right.Count == 0)
        {
            return 0.0;
        }

        HashSet<string> rightSet = new(right, StringComparer.Ordinal);
        int shared = left.Count(rightSet.Contains);
        return (double)shared / Math.Max(left.Count, right.Count);
    }
}