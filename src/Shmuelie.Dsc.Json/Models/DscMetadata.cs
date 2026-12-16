using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the <c>metadata</c> object on a DSC document, resource, or operation result.
/// </summary>
public record DscMetadata
{
    /// <summary>
    /// Gets the nested <c>Microsoft.DSC</c> execution metadata, if present.
    /// </summary>
    [JsonPropertyName("Microsoft.DSC")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscExecutionInformation? MicrosoftDsc { get; init; }

    /// <summary>
    /// Gets or sets custom metadata properties attached to the document, resource, or operation result.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <summary>
    /// Converts a strongly-typed <typeparamref name="TMetadata"/> instance into a base <see cref="DscMetadata"/>.
    /// </summary>
    /// <typeparam name="TMetadata">The custom metadata type derived from <see cref="DscMetadata"/>.</typeparam>
    /// <param name="metadata">The typed metadata instance to convert.</param>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TMetadata"/>.</param>
    /// <returns>A <see cref="DscMetadata"/> instance preserving <see cref="MicrosoftDsc"/> and custom properties.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="metadata"/> or <paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public static DscMetadata FromMetadata<TMetadata>(TMetadata metadata, JsonTypeInfo<TMetadata> jsonTypeInfo)
        where TMetadata : DscMetadata
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (metadata.GetType() == typeof(DscMetadata))
        {
            return metadata;
        }

        JsonElement element = JsonSerializer.SerializeToElement(metadata, jsonTypeInfo);
        return JsonSerializer.Deserialize(element, DscJsonSerializerContext.Default.DscMetadata)
            ?? new DscMetadata();
    }

    /// <summary>
    /// Attempts to read and deserialize a custom property from <see cref="ExtensionData"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="T">The target property type.</typeparam>
    /// <param name="propertyName">The JSON property name inside <c>metadata</c>.</param>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="T"/>.</param>
    /// <param name="value">When this method returns <see langword="true"/>, contains the deserialized property value.</param>
    /// <returns><see langword="true"/> if <paramref name="propertyName"/> was present in <see cref="ExtensionData"/>; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public bool TryGetProperty<T>(string propertyName, JsonTypeInfo<T> jsonTypeInfo, out T? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (ExtensionData is null || !ExtensionData.TryGetValue(propertyName, out JsonElement element))
        {
            value = default;
            return false;
        }

        value = JsonSerializer.Deserialize(element, jsonTypeInfo);
        return true;
    }

    /// <summary>
    /// Serializes <paramref name="value"/> using <paramref name="jsonTypeInfo"/> and stores it in <see cref="ExtensionData"/> under <paramref name="propertyName"/>.
    /// </summary>
    /// <typeparam name="T">The property value type.</typeparam>
    /// <param name="propertyName">The JSON property name inside <c>metadata</c>.</param>
    /// <param name="value">The value to serialize and store.</param>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="T"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public void SetProperty<T>(string propertyName, T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        ExtensionData ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        ExtensionData[propertyName] = JsonSerializer.SerializeToElement(value, jsonTypeInfo);
    }

    /// <summary>
    /// Removes a custom property from <see cref="ExtensionData"/> if present.
    /// </summary>
    /// <param name="propertyName">The JSON property name to remove.</param>
    /// <returns><see langword="true"/> if the property was found and removed; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="propertyName"/> is <see langword="null"/> or empty.</exception>
    public bool RemoveProperty(string propertyName)
    {
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        return ExtensionData is not null && ExtensionData.Remove(propertyName);
    }

    /// <summary>
    /// Converts this <see cref="DscMetadata"/> instance into a strongly-typed <typeparamref name="TMetadata"/> POCO.
    /// </summary>
    /// <typeparam name="TMetadata">The target custom metadata type derived from <see cref="DscMetadata"/>.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TMetadata"/>.</param>
    /// <returns>The strongly-typed <typeparamref name="TMetadata"/> instance.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public TMetadata ToMetadata<TMetadata>(JsonTypeInfo<TMetadata> jsonTypeInfo)
        where TMetadata : DscMetadata
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (this is TMetadata typed && GetType() == typeof(TMetadata))
        {
            return typed;
        }

        JsonElement element = JsonSerializer.SerializeToElement(this, DscJsonSerializerContext.Default.DscMetadata);
        return JsonSerializer.Deserialize(element, jsonTypeInfo)
            ?? throw new JsonException($"Failed to deserialize metadata as '{typeof(TMetadata)}'.");
    }

    /// <inheritdoc/>
    public virtual bool Equals(DscMetadata? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || EqualityContract != other.EqualityContract)
        {
            return false;
        }

        return EqualityComparer<DscExecutionInformation?>.Default.Equals(MicrosoftDsc, other.MicrosoftDsc)
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            EqualityContract,
            MicrosoftDsc,
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}