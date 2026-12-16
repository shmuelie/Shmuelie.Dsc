using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Base record for DSC configuration operation result envelopes (<c>get</c>, <c>test</c>, and <c>set</c>) using <see cref="DscMetadata"/>.
/// </summary>
/// <typeparam name="TResponse">The leaf response type corresponding to the DSC operation.</typeparam>
public record DscConfigurationResult<TResponse> : DscConfigurationResultBase
    where TResponse : DscResponse
{
    /// <summary>
    /// Gets the metadata object attached to the operation result, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <summary>
    /// Gets the ordered list of resource results produced by the operation.
    /// </summary>
    [JsonPropertyName("results")]
    public required IReadOnlyList<DscResourceResult<TResponse>> Results { get; init; }

    /// <inheritdoc/>
    public virtual bool Equals(DscConfigurationResult<TResponse>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && EqualityComparer<DscMetadata?>.Default.Equals(Metadata, other.Metadata)
            && DscEquality.SequenceEquals(Results, other.Results);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            Metadata,
            DscEquality.GetSequenceHashCode(Results));
    }
}