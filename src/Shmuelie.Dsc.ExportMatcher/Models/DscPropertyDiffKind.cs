namespace Shmuelie.Dsc.ExportMatcher;

/// <summary>
/// Classifies the comparison outcome of an individual property or array element.
/// </summary>
public enum DscPropertyDiffKind
{
    /// <summary>
    /// The desired property matched the observed export value.
    /// </summary>
    Matched,

    /// <summary>
    /// The observed value differed from the desired value.
    /// </summary>
    Conflicted,

    /// <summary>
    /// The desired property or element was absent from the export.
    /// </summary>
    Missing,

    /// <summary>
    /// The export contained an extra observed property not declared in the resolve document.
    /// </summary>
    ExtraObserved
}