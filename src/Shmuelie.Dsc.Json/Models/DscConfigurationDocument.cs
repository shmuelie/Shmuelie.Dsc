using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a DSC configuration document using <see cref="DscMetadata"/>.
/// </summary>
public sealed record DscConfigurationDocument : DscConfigurationDocumentBase
{
    /// <summary>
    /// Gets the metadata object attached to this configuration document, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <summary>
    /// Gets the ordered list of top-level resources declared in the configuration document.
    /// </summary>
    [JsonPropertyName("resources")]
    public required IReadOnlyList<DscConfigurationResource> Resources { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscConfigurationDocument? other)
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