using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a resource instance inside a DSC configuration document with strongly-typed <typeparamref name="TProperties"/> and <typeparamref name="TResourceMetadata"/>.
/// </summary>
/// <typeparam name="TProperties">The strongly-typed resource <c>properties</c> POCO type.</typeparam>
/// <typeparam name="TResourceMetadata">The custom metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public record DscResource<TProperties, TResourceMetadata> : DscConfigurationResourceBase
    where TResourceMetadata : DscMetadata
{
    /// <summary>
    /// Gets the strongly-typed resource <c>properties</c> payload, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TProperties? Properties { get; init; }

    /// <summary>
    /// Gets nested child resources declared directly under <c>resources</c>, if present.
    /// </summary>
    [JsonPropertyName("resources")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscConfigurationResource<TResourceMetadata>>? Resources { get; init; }

    /// <summary>
    /// Gets the strongly-typed metadata object attached to this resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TResourceMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    public virtual bool Equals(DscResource<TProperties, TResourceMetadata>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.ValueEquals(Properties, other.Properties)
            && DscEquality.SequenceEquals(Resources, other.Resources)
            && EqualityComparer<TResourceMetadata?>.Default.Equals(Metadata, other.Metadata);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetValueHashCode(Properties),
            DscEquality.GetSequenceHashCode(Resources),
            Metadata);
    }

    /// <inheritdoc/>
    protected internal override IReadOnlyList<DscConfigurationResourceBase>? GetResources()
    {
        return Resources;
    }
}