namespace Shmuelie.Dsc.ExportMatcher;

/// <summary>
/// Classifies how a resource aligns between a resolve document and a candidate export.
/// </summary>
public enum DscResourceMatchStatus
{
    /// <summary>
    /// Every desired property matched the export without conflicts or missing fields.
    /// </summary>
    Matched,

    /// <summary>
    /// The resource was paired, but one or more desired properties conflicted or were missing.
    /// </summary>
    Drifted,

    /// <summary>
    /// The resource exists in the resolve document but had no counterpart in the export.
    /// </summary>
    MissingInExport,

    /// <summary>
    /// The resource exists in the export but was not requested by the resolve document.
    /// </summary>
    ExtraInExport
}