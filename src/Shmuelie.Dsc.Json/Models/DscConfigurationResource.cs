using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a resource instance inside a DSC configuration document using <see cref="DscMetadata"/>.
/// </summary>
public sealed record DscConfigurationResource : DscConfigurationResourceBase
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
    public IReadOnlyList<DscConfigurationResource>? Resources { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <summary>
    /// Converts a strongly-typed <typeparamref name="TResource"/> instance into a <see cref="DscConfigurationResource"/>.
    /// </summary>
    /// <typeparam name="TResource">The strongly-typed resource type derived from <see cref="DscConfigurationResourceBase"/>.</typeparam>
    /// <param name="resource">The typed resource instance to convert.</param>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TResource"/>.</param>
    /// <returns>An untyped <see cref="DscConfigurationResource"/> preserving all fields and properties.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resource"/> or <paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public static DscConfigurationResource FromResource<TResource>(TResource resource, JsonTypeInfo<TResource> jsonTypeInfo)
        where TResource : DscConfigurationResourceBase
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (resource is DscConfigurationResource untyped && resource.GetType() == typeof(DscConfigurationResource))
        {
            return untyped;
        }

        JsonElement element = JsonSerializer.SerializeToElement(resource, jsonTypeInfo);
        return JsonSerializer.Deserialize(element, DscJsonSerializerContext.Default.DscConfigurationResource)
            ?? throw new JsonException($"Failed to deserialize resource '{typeof(TResource)}' as {nameof(DscConfigurationResource)}.");
    }

    /// <summary>
    /// Returns a copy of this resource with <see cref="Properties"/> populated by serializing <paramref name="properties"/>.
    /// </summary>
    /// <typeparam name="TProperties">The strongly-typed properties type.</typeparam>
    /// <param name="properties">The properties value to serialize, or <see langword="null"/> to clear <see cref="Properties"/>.</param>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TProperties"/>.</param>
    /// <returns>A new <see cref="DscConfigurationResource"/> with updated <see cref="Properties"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public DscConfigurationResource WithProperties<TProperties>(TProperties? properties, JsonTypeInfo<TProperties> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        return this with
        {
            Properties = properties is null ? null : JsonSerializer.SerializeToElement(properties, jsonTypeInfo)
        };
    }

    /// <summary>
    /// Converts this <see cref="DscConfigurationResource"/> into a strongly-typed <typeparamref name="TResource"/>.
    /// </summary>
    /// <typeparam name="TResource">The target resource type derived from <see cref="DscConfigurationResourceBase"/>.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TResource"/>.</param>
    /// <returns>The strongly-typed <typeparamref name="TResource"/> instance.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public TResource ToResource<TResource>(JsonTypeInfo<TResource> jsonTypeInfo)
        where TResource : DscConfigurationResourceBase
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (this is TResource typed && GetType() == typeof(TResource))
        {
            return typed;
        }

        JsonElement element = JsonSerializer.SerializeToElement(this, DscJsonSerializerContext.Default.DscConfigurationResource);
        return JsonSerializer.Deserialize(element, jsonTypeInfo)
            ?? throw new JsonException($"Failed to deserialize resource as '{typeof(TResource)}'.");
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

    /// <inheritdoc/>
    public bool Equals(DscConfigurationResource? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.NullableJsonElementEquals(Properties, other.Properties)
            && DscEquality.SequenceEquals(Resources, other.Resources)
            && EqualityComparer<DscMetadata?>.Default.Equals(Metadata, other.Metadata);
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
}