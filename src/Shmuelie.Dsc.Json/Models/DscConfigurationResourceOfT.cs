using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a resource instance inside a DSC configuration document with strongly-typed resource metadata.
/// </summary>
/// <typeparam name="TResourceMetadata">The custom metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public sealed record DscConfigurationResource<TResourceMetadata> : DscConfigurationResourceBase
    where TResourceMetadata : DscMetadata
{
    /// <summary>
    /// Gets the resource-owned <c>properties</c> JSON value when present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Properties { get; init; }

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
    public bool Equals(DscConfigurationResource<TResourceMetadata>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.NullableJsonElementEquals(Properties, other.Properties)
            && DscEquality.SequenceEquals(Resources, other.Resources)
            && EqualityComparer<TResourceMetadata?>.Default.Equals(Metadata, other.Metadata);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetNullableJsonElementHashCode(Properties),
            DscEquality.GetSequenceHashCode(Resources),
            Metadata);
    }

    /// <inheritdoc/>
    protected internal override JsonElement? GetProperties()
    {
        return Properties;
    }

    /// <inheritdoc/>
    protected internal override IReadOnlyList<DscConfigurationResourceBase>? GetResources()
    {
        return Resources;
    }
}