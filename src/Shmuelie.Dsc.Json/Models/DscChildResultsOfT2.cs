using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a group <see cref="DscResult{TResponse, TResourceMetadata}"/> containing ordered nested child resource results.
/// </summary>
/// <typeparam name="TResponse">The leaf response type corresponding to the DSC operation.</typeparam>
/// <typeparam name="TResourceMetadata">The custom resource-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public sealed record DscChildResults<TResponse, TResourceMetadata> : DscResult<TResponse, TResourceMetadata>
    where TResponse : DscResponse
    where TResourceMetadata : DscMetadata
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DscChildResults{TResponse, TResourceMetadata}"/> record.
    /// </summary>
    /// <param name="results">The ordered child resource results.</param>
    public DscChildResults(IReadOnlyList<DscResourceResult<TResponse, TResourceMetadata>> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        Results = results;
    }

    /// <summary>
    /// Gets the ordered child resource results.
    /// </summary>
    public IReadOnlyList<DscResourceResult<TResponse, TResourceMetadata>> Results { get; }

    /// <inheritdoc/>
    public bool Equals(DscChildResults<TResponse, TResourceMetadata>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.SequenceEquals(Results, other.Results);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetSequenceHashCode(Results));
    }
}