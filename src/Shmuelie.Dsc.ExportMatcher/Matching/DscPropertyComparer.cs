using System.Globalization;
using System.Text.Json;

namespace Shmuelie.Dsc.ExportMatcher.Matching;

/// <summary>
/// Tracks remaining comparison budget across a candidate export evaluation.
/// </summary>
internal sealed class ComparisonBudget
{
    private readonly int _limit;
    private int _remaining;

    /// <summary>
    /// Initializes a new instance of the <see cref="ComparisonBudget"/> class.
    /// </summary>
    /// <param name="limit">Maximum comparison operations permitted for one candidate.</param>
    internal ComparisonBudget(int limit)
    {
        _limit = limit;
        _remaining = limit;
    }

    /// <summary>
    /// Consumes one comparison unit and throws if the configured budget is exhausted.
    /// </summary>
    internal void Consume()
    {
        if (_remaining <= 0)
        {
            throw new InvalidOperationException($"Property comparison budget of {_limit} operations was exceeded.");
        }

        _remaining--;
    }
}

/// <summary>
/// Summarizes the property-level comparison between desired and observed resource state.
/// </summary>
/// <param name="Similarity">Normalized similarity score in <c>0.0..1.0</c>.</param>
/// <param name="MatchedCount">Count of matched desired properties.</param>
/// <param name="ConflictedCount">Count of conflicted desired properties.</param>
/// <param name="MissingCount">Count of missing desired properties.</param>
/// <param name="ExtraCount">Count of extra observed properties.</param>
/// <param name="Diffs">Detailed diff entries across all compared properties.</param>
internal sealed record PropertyComparisonResult(
    double Similarity,
    int MatchedCount,
    int ConflictedCount,
    int MissingCount,
    int ExtraCount,
    IReadOnlyList<DscPropertyDiff> Diffs);

/// <summary>
/// Compares desired resource properties against observed export state using subset semantics.
/// </summary>
internal static class DscPropertyComparer
{
    private static readonly JsonElement FalseElement = CreateFalseElement();

    /// <summary>
    /// Compares <paramref name="desired"/> state against <paramref name="observed"/> state under <paramref name="options"/>.
    /// </summary>
    /// <param name="desired">The desired resource property object.</param>
    /// <param name="observed">The observed resource state object.</param>
    /// <param name="options">Comparison options controlling implicit existence checks and bounds.</param>
    /// <param name="budget">Optional shared comparison budget tracker.</param>
    /// <returns>The aggregated <see cref="PropertyComparisonResult"/>.</returns>
    internal static PropertyComparisonResult Compare(
        JsonElement desired,
        JsonElement observed,
        DscExportMatchOptions options,
        ComparisonBudget? budget = null)
    {
        budget ??= new ComparisonBudget(options.MaxPropertyComparisons);
        List<DscPropertyDiff> diffs = [];
        ComparisonStats stats = new();
        double similarity = CompareRoot(desired, observed, options, budget, diffs, stats);
        return new PropertyComparisonResult(
            similarity,
            stats.Matched,
            stats.Conflicted,
            stats.Missing,
            stats.Extra,
            diffs.AsReadOnly());
    }

    /// <summary>
    /// Records all desired properties of an unmatched missing resolve resource as <see cref="DscPropertyDiffKind.Missing"/> diffs.
    /// </summary>
    /// <param name="desired">The desired resource state.</param>
    /// <param name="budget">The shared comparison budget tracker.</param>
    /// <returns>The aggregated <see cref="PropertyComparisonResult"/> with <see cref="DscPropertyDiffKind.Missing"/> diffs.</returns>
    internal static PropertyComparisonResult CompareMissingResource(
        JsonElement desired,
        ComparisonBudget budget)
    {
        budget.Consume();
        List<DscPropertyDiff> diffs = [];
        int missing = 0;

        if (desired.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty prop in desired.EnumerateObject())
            {
                budget.Consume();
                missing++;
                diffs.Add(new DscPropertyDiff(prop.Name, DscPropertyDiffKind.Missing, prop.Value, default));
            }
        }
        else if (desired.ValueKind != JsonValueKind.Undefined)
        {
            missing++;
            diffs.Add(new DscPropertyDiff("$", DscPropertyDiffKind.Missing, desired, default));
        }

        return new PropertyComparisonResult(0.0, 0, 0, missing, 0, diffs.AsReadOnly());
    }

    /// <summary>
    /// Records all observed properties of an unmatched extra export resource without enforcing desired-existence conflicts.
    /// </summary>
    /// <param name="observed">The observed resource state.</param>
    /// <param name="budget">The shared comparison budget tracker.</param>
    /// <returns>The aggregated <see cref="PropertyComparisonResult"/> with <see cref="DscPropertyDiffKind.ExtraObserved"/> diffs.</returns>
    internal static PropertyComparisonResult CompareExtraResource(
        JsonElement observed,
        ComparisonBudget budget)
    {
        budget.Consume();
        List<DscPropertyDiff> diffs = [];
        int extra = 0;

        if (observed.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty prop in observed.EnumerateObject())
            {
                budget.Consume();
                extra++;
                diffs.Add(new DscPropertyDiff(prop.Name, DscPropertyDiffKind.ExtraObserved, default, prop.Value));
            }
        }
        else if (observed.ValueKind != JsonValueKind.Undefined)
        {
            extra++;
            diffs.Add(new DscPropertyDiff("$", DscPropertyDiffKind.ExtraObserved, default, observed));
        }

        return new PropertyComparisonResult(0.0, 0, 0, 0, extra, diffs.AsReadOnly());
    }

    /// <summary>
    /// Returns <see langword="true"/> when two JSON elements are structurally and numerically equal.
    /// </summary>
    /// <param name="left">The left JSON element.</param>
    /// <param name="right">The right JSON element.</param>
    /// <returns><see langword="true"/> if both elements match in kind, structure, and value; otherwise, <see langword="false"/>.</returns>
    internal static bool AreElementsExactlyEqual(JsonElement left, JsonElement right)
    {
        if (left.ValueKind == JsonValueKind.Object && right.ValueKind == JsonValueKind.Object)
        {
            int leftCount = 0;
            foreach (JsonProperty prop in left.EnumerateObject())
            {
                leftCount++;
                if (!right.TryGetProperty(prop.Name, out JsonElement rightValue)
                    || !AreElementsExactlyEqual(prop.Value, rightValue))
                {
                    return false;
                }
            }

            int rightCount = 0;
            foreach (JsonProperty _ in right.EnumerateObject())
            {
                rightCount++;
            }

            return leftCount == rightCount;
        }

        if (left.ValueKind == JsonValueKind.Array && right.ValueKind == JsonValueKind.Array)
        {
            if (left.GetArrayLength() != right.GetArrayLength())
            {
                return false;
            }

            using JsonElement.ArrayEnumerator leftEnum = left.EnumerateArray();
            using JsonElement.ArrayEnumerator rightEnum = right.EnumerateArray();
            while (leftEnum.MoveNext() && rightEnum.MoveNext())
            {
                if (!AreElementsExactlyEqual(leftEnum.Current, rightEnum.Current))
                {
                    return false;
                }
            }

            return true;
        }

        return ArePrimitivesEqual(left, right);
    }

    private static JsonElement CreateFalseElement()
    {
        using JsonDocument document = JsonDocument.Parse("false");
        return document.RootElement.Clone();
    }

    private static double CompareRoot(
        JsonElement desired,
        JsonElement observed,
        DscExportMatchOptions options,
        ComparisonBudget budget,
        List<DscPropertyDiff>? diffs,
        ComparisonStats stats)
    {
        budget.Consume();
        if (desired.ValueKind == JsonValueKind.Undefined)
        {
            bool implicitConflict = false;
            if (options.EnforceImplicitExistence && IsExplicitlyAbsent(observed))
            {
                stats.Conflicted++;
                diffs?.Add(new DscPropertyDiff("_exist", DscPropertyDiffKind.Conflicted, default, FalseElement));
                implicitConflict = true;
            }

            if (observed.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in observed.EnumerateObject())
                {
                    budget.Consume();
                    if (implicitConflict && prop.Name == "_exist")
                    {
                        continue;
                    }

                    stats.Extra++;
                    diffs?.Add(new DscPropertyDiff(prop.Name, DscPropertyDiffKind.ExtraObserved, default, prop.Value));
                }
            }

            return implicitConflict ? 0.0 : 1.0;
        }

        if (desired.ValueKind == JsonValueKind.Object)
        {
            return CompareObject(desired, observed, string.Empty, options, budget, isRoot: true, diffs, stats);
        }

        return CompareValue(desired, observed, "$", options, budget, diffs, stats);
    }

    private static double CompareObject(
        JsonElement desired,
        JsonElement observed,
        string prefix,
        DscExportMatchOptions options,
        ComparisonBudget budget,
        bool isRoot,
        List<DscPropertyDiff>? diffs,
        ComparisonStats stats)
    {
        if (observed.ValueKind != JsonValueKind.Object)
        {
            string conflictPath = string.IsNullOrEmpty(prefix) ? "$" : prefix;
            stats.Conflicted++;
            diffs?.Add(new DscPropertyDiff(conflictPath, DscPropertyDiffKind.Conflicted, desired, observed));

            foreach (JsonProperty prop in desired.EnumerateObject())
            {
                budget.Consume();
                stats.Missing++;
                diffs?.Add(new DscPropertyDiff(CombinePath(prefix, prop.Name), DscPropertyDiffKind.Missing, prop.Value, default));
            }

            return 0.0;
        }

        Dictionary<string, JsonElement> observedProps = new(StringComparer.Ordinal);
        foreach (JsonProperty prop in observed.EnumerateObject())
        {
            budget.Consume();
            if (!observedProps.TryAdd(prop.Name, prop.Value))
            {
                throw new JsonException($"Duplicate property '{prop.Name}' in observed resource state.", CombinePath(prefix, prop.Name), null, null);
            }
        }

        double scoreSum = 0.0;
        int checkCount = 0;
        bool hasExplicitExist = false;

        foreach (JsonProperty prop in desired.EnumerateObject())
        {
            budget.Consume();
            if (prop.Name == "_exist")
            {
                hasExplicitExist = true;
            }

            string path = CombinePath(prefix, prop.Name);
            checkCount++;

            if (!observedProps.TryGetValue(prop.Name, out JsonElement observedValue))
            {
                stats.Missing++;
                diffs?.Add(new DscPropertyDiff(path, DscPropertyDiffKind.Missing, prop.Value, default));
                continue;
            }

            scoreSum += CompareValue(prop.Value, observedValue, path, options, budget, diffs, stats);
        }

        bool handledImplicitExist = false;
        if (isRoot
            && options.EnforceImplicitExistence
            && !hasExplicitExist
            && observedProps.TryGetValue("_exist", out JsonElement existVal)
            && existVal.ValueKind == JsonValueKind.False)
        {
            checkCount++;
            stats.Conflicted++;
            diffs?.Add(new DscPropertyDiff(CombinePath(prefix, "_exist"), DscPropertyDiffKind.Conflicted, default, existVal));
            handledImplicitExist = true;
        }

        foreach (JsonProperty prop in observed.EnumerateObject())
        {
            if (desired.TryGetProperty(prop.Name, out _))
            {
                continue;
            }

            if (handledImplicitExist && prop.Name == "_exist")
            {
                continue;
            }

            stats.Extra++;
            diffs?.Add(new DscPropertyDiff(CombinePath(prefix, prop.Name), DscPropertyDiffKind.ExtraObserved, default, prop.Value));
        }

        return checkCount == 0 ? 1.0 : scoreSum / checkCount;
    }

    private static double CompareValue(
        JsonElement desired,
        JsonElement observed,
        string path,
        DscExportMatchOptions options,
        ComparisonBudget budget,
        List<DscPropertyDiff>? diffs,
        ComparisonStats stats)
    {
        budget.Consume();
        if (desired.ValueKind == JsonValueKind.Object && observed.ValueKind == JsonValueKind.Object)
        {
            return CompareObject(desired, observed, path, options, budget, isRoot: false, diffs, stats);
        }

        if (desired.ValueKind == JsonValueKind.Array && observed.ValueKind == JsonValueKind.Array)
        {
            return CompareArray(desired, observed, path, options, budget, diffs, stats);
        }

        if (ArePrimitivesEqual(desired, observed))
        {
            stats.Matched++;
            diffs?.Add(new DscPropertyDiff(path, DscPropertyDiffKind.Matched, desired, observed));
            return 1.0;
        }

        stats.Conflicted++;
        diffs?.Add(new DscPropertyDiff(path, DscPropertyDiffKind.Conflicted, desired, observed));
        return 0.0;
    }

    private static double CompareArray(
        JsonElement desired,
        JsonElement observed,
        string path,
        DscExportMatchOptions options,
        ComparisonBudget budget,
        List<DscPropertyDiff>? diffs,
        ComparisonStats stats)
    {
        JsonElement[] desiredItems = desired.EnumerateArray().ToArray();
        JsonElement[] observedItems = observed.EnumerateArray().ToArray();

        if (desiredItems.Length == 0 && observedItems.Length == 0)
        {
            stats.Matched++;
            diffs?.Add(new DscPropertyDiff(path, DscPropertyDiffKind.Matched, desired, observed));
            return 1.0;
        }

        if (desiredItems.Length == 0)
        {
            for (int j = 0; j < observedItems.Length; j++)
            {
                budget.Consume();
                stats.Extra++;
                diffs?.Add(new DscPropertyDiff($"{path}[{j}]", DscPropertyDiffKind.ExtraObserved, default, observedItems[j]));
            }

            return 0.9;
        }

        if (observedItems.Length == 0)
        {
            for (int i = 0; i < desiredItems.Length; i++)
            {
                budget.Consume();
                stats.Missing++;
                diffs?.Add(new DscPropertyDiff($"{path}[{i}]", DscPropertyDiffKind.Missing, desiredItems[i], default));
            }

            return 0.0;
        }

        if (desiredItems.Length == observedItems.Length)
        {
            bool exact = true;
            for (int i = 0; i < desiredItems.Length; i++)
            {
                budget.Consume();
                if (!AreElementsExactlyEqual(desiredItems[i], observedItems[i]))
                {
                    exact = false;
                    break;
                }
            }

            if (exact)
            {
                stats.Matched += desiredItems.Length;
                diffs?.Add(new DscPropertyDiff(path, DscPropertyDiffKind.Matched, desired, observed));
                return 1.0;
            }
        }

        int[] assignment = AssignArrayElements(desiredItems, observedItems, options, budget);
        bool[] matchedObserved = new bool[observedItems.Length];
        double sum = 0.0;
        for (int i = 0; i < desiredItems.Length; i++)
        {
            string itemPath = $"{path}[{i}]";
            int matchedIndex = assignment[i];
            if (matchedIndex < 0)
            {
                stats.Missing++;
                diffs?.Add(new DscPropertyDiff(itemPath, DscPropertyDiffKind.Missing, desiredItems[i], default));
                continue;
            }

            matchedObserved[matchedIndex] = true;
            sum += CompareValue(desiredItems[i], observedItems[matchedIndex], itemPath, options, budget, diffs, stats);
        }

        for (int j = 0; j < observedItems.Length; j++)
        {
            if (matchedObserved[j])
            {
                continue;
            }

            stats.Extra++;
            diffs?.Add(new DscPropertyDiff($"{path}[{j}]", DscPropertyDiffKind.ExtraObserved, default, observedItems[j]));
        }

        double baseScore = sum / desiredItems.Length;
        if (observedItems.Length > desiredItems.Length)
        {
            double extraRatio = (observedItems.Length - desiredItems.Length) / (double)observedItems.Length;
            baseScore *= 1.0 - (0.1 * extraRatio);
        }

        return baseScore;
    }

    private static int[] AssignArrayElements(
        JsonElement[] desiredItems,
        JsonElement[] observedItems,
        DscExportMatchOptions options,
        ComparisonBudget budget)
    {
        if (desiredItems.Length <= options.MaxOptimalAssignmentSize
            && observedItems.Length <= options.MaxOptimalAssignmentSize)
        {
            double[,] weights = new double[desiredItems.Length, observedItems.Length];
            for (int i = 0; i < desiredItems.Length; i++)
            {
                for (int j = 0; j < observedItems.Length; j++)
                {
                    weights[i, j] = ScoreElementSimilarity(desiredItems[i], observedItems[j], options, budget);
                }
            }

            return OptimalAssignment.Maximize(weights, desiredItems.Length, observedItems.Length);
        }

        int[] greedy = new int[desiredItems.Length];
        Array.Fill(greedy, -1);
        bool[] usedObserved = new bool[observedItems.Length];

        for (int i = 0; i < desiredItems.Length; i++)
        {
            int bestIndex = -1;
            double bestWeight = -1.0;
            for (int j = 0; j < observedItems.Length; j++)
            {
                if (usedObserved[j])
                {
                    continue;
                }

                double score = ScoreElementSimilarity(desiredItems[i], observedItems[j], options, budget);
                if (score > bestWeight)
                {
                    bestWeight = score;
                    bestIndex = j;
                    if (score >= 1.0)
                    {
                        break;
                    }
                }
            }

            if (bestIndex >= 0)
            {
                greedy[i] = bestIndex;
                usedObserved[bestIndex] = true;
            }
        }

        return greedy;
    }

    private static double ScoreElementSimilarity(
        JsonElement desired,
        JsonElement observed,
        DscExportMatchOptions options,
        ComparisonBudget budget)
    {
        ComparisonStats scratchStats = new();
        return CompareValue(desired, observed, string.Empty, options, budget, diffs: null, scratchStats);
    }

    private static bool ArePrimitivesEqual(JsonElement left, JsonElement right)
    {
        if (left.ValueKind != right.ValueKind)
        {
            return false;
        }

        return left.ValueKind switch
        {
            JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null or JsonValueKind.Undefined => true,
            JsonValueKind.String => string.Equals(left.GetString(), right.GetString(), StringComparison.Ordinal),
            JsonValueKind.Number => AreNumbersEqual(left, right),
            _ => string.Equals(left.GetRawText(), right.GetRawText(), StringComparison.Ordinal)
        };
    }

    private static bool AreNumbersEqual(JsonElement left, JsonElement right)
    {
        if (left.TryGetInt64(out long li) && right.TryGetInt64(out long ri))
        {
            return li == ri;
        }

        string leftRaw = left.GetRawText();
        string rightRaw = right.GetRawText();
        if (TryNormalizeJsonNumber(leftRaw, out bool leftNeg, out ReadOnlySpan<char> leftDigits, out long leftExp)
            && TryNormalizeJsonNumber(rightRaw, out bool rightNeg, out ReadOnlySpan<char> rightDigits, out long rightExp))
        {
            return leftNeg == rightNeg && leftExp == rightExp && leftDigits.SequenceEqual(rightDigits);
        }

        return string.Equals(leftRaw, rightRaw, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryNormalizeJsonNumber(
        string raw,
        out bool isNegative,
        out ReadOnlySpan<char> normalizedDigits,
        out long normalizedExponent)
    {
        isNegative = false;
        normalizedDigits = default;
        normalizedExponent = 0;

        if (string.IsNullOrEmpty(raw))
        {
            return false;
        }

        ReadOnlySpan<char> span = raw.AsSpan();
        int index = 0;
        if (span[0] == '-')
        {
            isNegative = true;
            index++;
        }

        int expSeparator = span.IndexOfAny('e', 'E');
        ReadOnlySpan<char> mantissa = expSeparator >= 0 ? span[index..expSeparator] : span[index..];
        long exponent = 0;
        if (expSeparator >= 0)
        {
            ReadOnlySpan<char> expSpan = span[(expSeparator + 1)..];
            if (!long.TryParse(expSpan, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
            {
                return false;
            }
        }

        int dotIndex = mantissa.IndexOf('.');
        ReadOnlySpan<char> intPart = dotIndex >= 0 ? mantissa[..dotIndex] : mantissa;
        ReadOnlySpan<char> fracPart = dotIndex >= 0 ? mantissa[(dotIndex + 1)..] : [];

        char[] buffer = new char[intPart.Length + fracPart.Length];
        intPart.CopyTo(buffer);
        fracPart.CopyTo(buffer.AsSpan(intPart.Length));

        int start = 0;
        while (start < buffer.Length && buffer[start] == '0')
        {
            start++;
        }

        if (start == buffer.Length)
        {
            isNegative = false;
            normalizedDigits = "0".AsSpan();
            normalizedExponent = 0;
            return true;
        }

        int end = buffer.Length - 1;
        while (end > start && buffer[end] == '0')
        {
            end--;
        }

        int trailingZeros = buffer.Length - 1 - end;
        try
        {
            checked
            {
                normalizedExponent = exponent - fracPart.Length + trailingZeros;
            }
        }
        catch (OverflowException)
        {
            return false;
        }

        normalizedDigits = buffer.AsSpan(start, end - start + 1);
        return true;
    }

    private static bool IsExplicitlyAbsent(JsonElement observed)
        => observed.ValueKind == JsonValueKind.Object
            && observed.TryGetProperty("_exist", out JsonElement exist)
            && exist.ValueKind == JsonValueKind.False;

    private static string CombinePath(string prefix, string name)
        => string.IsNullOrEmpty(prefix) ? name : $"{prefix}.{name}";

    private sealed class ComparisonStats
    {
        /// <summary>
        /// Gets or sets the count of matched desired properties.
        /// </summary>
        internal int Matched;

        /// <summary>
        /// Gets or sets the count of conflicted desired properties.
        /// </summary>
        internal int Conflicted;

        /// <summary>
        /// Gets or sets the count of missing desired properties.
        /// </summary>
        internal int Missing;

        /// <summary>
        /// Gets or sets the count of extra observed properties.
        /// </summary>
        internal int Extra;
    }
}