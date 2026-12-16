using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a DSC configuration document whose top-level resources are strongly typed as <typeparamref name="TResource"/>.
/// </summary>
/// <typeparam name="TResource">The strongly-typed resource class derived from <see cref="DscConfigurationResourceBase"/>.</typeparam>
public sealed record DscTypedConfigurationDocument<TResource> : DscConfigurationDocumentBase
    where TResource : DscConfigurationResourceBase
{
    /// <summary>
    /// Gets the metadata object attached to this configuration document, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <summary>
    /// Gets the ordered list of strongly-typed top-level resources declared in the configuration document.
    /// </summary>
    [JsonPropertyName("resources")]
    public required IReadOnlyList<TResource> Resources { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscTypedConfigurationDocument<TResource>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && EqualityComparer<DscMetadata?>.Default.Equals(Metadata, other.Metadata)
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