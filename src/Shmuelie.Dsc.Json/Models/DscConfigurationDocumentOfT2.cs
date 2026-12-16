using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a DSC configuration document with strongly-typed document and resource metadata.
/// </summary>
/// <typeparam name="TDocumentMetadata">The custom document metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
/// <typeparam name="TResourceMetadata">The custom resource metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public sealed record DscConfigurationDocument<TDocumentMetadata, TResourceMetadata> : DscConfigurationDocumentBase
    where TDocumentMetadata : DscMetadata
    where TResourceMetadata : DscMetadata
{
    /// <summary>
    /// Gets the strongly-typed metadata object attached to this configuration document, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TDocumentMetadata? Metadata { get; init; }

    /// <summary>
    /// Gets the ordered list of top-level resources declared in the configuration document.
    /// </summary>
    [JsonPropertyName("resources")]
    public required IReadOnlyList<DscConfigurationResource<TResourceMetadata>> Resources { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscConfigurationDocument<TDocumentMetadata, TResourceMetadata>? other)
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