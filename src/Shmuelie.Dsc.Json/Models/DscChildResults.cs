using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a group <see cref="DscResult{TResponse}"/> containing ordered nested child resource results.
/// </summary>
/// <typeparam name="TResponse">The leaf response type corresponding to the DSC operation.</typeparam>
public sealed record DscChildResults<TResponse> : DscResult<TResponse>
    where TResponse : DscResponse
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DscChildResults{TResponse}"/> record.
    /// </summary>
    /// <param name="results">The ordered child resource results.</param>
    public DscChildResults(IReadOnlyList<DscResourceResult<TResponse>> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        Results = results;
    }

    /// <summary>
    /// Gets the ordered child resource results.
    /// </summary>
    public IReadOnlyList<DscResourceResult<TResponse>> Results { get; }

    /// <inheritdoc/>
    public bool Equals(DscChildResults<TResponse>? other)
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