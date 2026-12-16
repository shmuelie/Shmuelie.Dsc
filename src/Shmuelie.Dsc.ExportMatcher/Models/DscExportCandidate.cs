using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.ExportMatcher;

/// <summary>
/// Represents a named candidate exported DSC configuration document to compare against a resolve document.
/// </summary>
public sealed record DscExportCandidate
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DscExportCandidate"/> record.
    /// </summary>
    /// <param name="id">Caller-supplied candidate identifier (such as a file path or label).</param>
    /// <param name="document">The parsed exported configuration document.</param>
    /// <exception cref="ArgumentException"><paramref name="id"/> is null, empty, or whitespace.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <see langword="null"/>.</exception>
    public DscExportCandidate(string id, DscConfigurationDocumentBase document)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(document);
        Id = id;
        Document = document;
    }

    /// <summary>
    /// Gets the candidate identifier.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the parsed exported configuration document.
    /// </summary>
    public DscConfigurationDocumentBase Document { get; }
}