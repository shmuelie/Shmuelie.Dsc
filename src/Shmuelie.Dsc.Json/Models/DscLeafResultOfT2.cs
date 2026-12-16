using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a leaf <see cref="DscResult{TResponse, TResourceMetadata}"/> wrapping a single typed resource response.
/// </summary>
/// <typeparam name="TResponse">The leaf response type corresponding to the DSC operation.</typeparam>
/// <typeparam name="TResourceMetadata">The custom resource-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public sealed record DscLeafResult<TResponse, TResourceMetadata> : DscResult<TResponse, TResourceMetadata>
    where TResponse : DscResponse
    where TResourceMetadata : DscMetadata
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DscLeafResult{TResponse, TResourceMetadata}"/> record.
    /// </summary>
    /// <param name="response">The leaf response object.</param>
    public DscLeafResult(TResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        Response = response;
    }

    /// <summary>
    /// Gets the leaf response payload.
    /// </summary>
    public TResponse Response { get; }

    /// <inheritdoc/>
    public bool Equals(DscLeafResult<TResponse, TResourceMetadata>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.ValueEquals(Response, other.Response);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetValueHashCode(Response));
    }
}