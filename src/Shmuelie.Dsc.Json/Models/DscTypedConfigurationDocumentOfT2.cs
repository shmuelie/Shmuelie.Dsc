using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a DSC configuration document with strongly-typed <typeparamref name="TResource"/> entries and <typeparamref name="TDocumentMetadata"/>.
/// </summary>
/// <typeparam name="TResource">The strongly-typed resource class derived from <see cref="DscConfigurationResourceBase"/>.</typeparam>
/// <typeparam name="TDocumentMetadata">The custom document metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public sealed record DscTypedConfigurationDocument<TResource, TDocumentMetadata> : DscConfigurationDocumentBase
    where TResource : DscConfigurationResourceBase
    where TDocumentMetadata : DscMetadata
{
    /// <summary>
    /// Gets the strongly-typed metadata object attached to this configuration document, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TDocumentMetadata? Metadata { get; init; }

    /// <summary>
    /// Gets the ordered list of strongly-typed top-level resources declared in the configuration document.
    /// </summary>
    [JsonPropertyName("resources")]
    public required IReadOnlyList<TResource> Resources { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscTypedConfigurationDocument<TResource, TDocumentMetadata>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && EqualityComparer<TDocumentMetadata?>.Default.Equals(Metadata, other.Metadata)
            && DscEquality.SequenceEquals(Resources, other.Resources);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            Metadata,
            DscEquality.GetSequenceHashCode(Resources));
    }

    /// <inheritdoc/>
    internal override IReadOnlyList<DscConfigurationResourceBase> GetResources()
    {
        return Resources;
    }
}