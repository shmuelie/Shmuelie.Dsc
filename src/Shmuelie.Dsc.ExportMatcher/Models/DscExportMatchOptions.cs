namespace Shmuelie.Dsc.ExportMatcher;

/// <summary>
/// Configures scoring, existence, and complexity bounds for <see cref="DscExportMatcher"/>.
/// </summary>
public sealed record DscExportMatchOptions
{
    /// <summary>
    /// Gets the penalty weight applied for unmatched extra resources in an export. Defaults to <c>0.05</c>.
    /// </summary>
    public double ExtraResourcePenaltyWeight { get; init; } = 0.05;

    /// <summary>
    /// Gets a value indicating whether omitting <c>_exist</c> in resolve conflicts with <c>_exist: false</c> in export. Defaults to <see langword="true"/>.
    /// </summary>
    public bool EnforceImplicitExistence { get; init; } = true;

    /// <summary>
    /// Gets the maximum matrix dimension (<c>max(rows, cols)</c>) allowed for exact Hungarian assignment before falling back to greedy pairing. Defaults to <c>64</c>.
    /// </summary>
    public int MaxOptimalAssignmentSize { get; init; } = 64;

    /// <summary>
    /// Gets the maximum number of property or element comparisons allowed while scoring a single candidate export. Defaults to <c>100000</c>.
    /// </summary>
    public int MaxPropertyComparisons { get; init; } = 100_000;
}