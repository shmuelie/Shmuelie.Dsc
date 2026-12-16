using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Base record for DSC configuration operation result envelopes with strongly-typed document and resource metadata.
/// </summary>
/// <typeparam name="TResponse">The leaf response type corresponding to the DSC operation.</typeparam>
/// <typeparam name="TDocumentMetadata">The custom operation-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
/// <typeparam name="TResourceMetadata">The custom resource-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public record DscConfigurationResult<TResponse, TDocumentMetadata, TResourceMetadata> : DscConfigurationResultBase
    where TResponse : DscResponse
    where TDocumentMetadata : DscMetadata
    where TResourceMetadata : DscMetadata
{
    /// <summary>
    /// Gets the strongly-typed metadata object attached to the operation result, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TDocumentMetadata? Metadata { get; init; }

    /// <summary>
    /// Gets the ordered list of resource results produced by the operation.
    /// </summary>
    [JsonPropertyName("results")]
    public required IReadOnlyList<DscResourceResult<TResponse, TResourceMetadata>> Results { get; init; }

    /// <inheritdoc/>
    public virtual bool Equals(DscConfigurationResult<TResponse, TDocumentMetadata, TResourceMetadata>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && EqualityComparer<TDocumentMetadata?>.Default.Equals(Metadata, other.Metadata)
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