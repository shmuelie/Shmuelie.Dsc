using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a typed parameter declaration in a DSC configuration document.
/// </summary>
public sealed record DscParameter
{
    /// <summary>
    /// Gets the parameter data type.
    /// </summary>
    [JsonPropertyName("type")]
    public required DscDataType Type { get; init; }

    /// <summary>
    /// Gets the optional default value of the parameter.
    /// </summary>
    [JsonPropertyName("defaultValue")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? DefaultValue { get; init; }

    /// <summary>
    /// Gets the optional list of allowed parameter values.
    /// </summary>
    [JsonPropertyName("allowedValues")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<JsonElement>? AllowedValues { get; init; }

    /// <summary>
    /// Gets the optional inclusive minimum integer value.
    /// </summary>
    [JsonPropertyName("minValue")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? MinValue { get; init; }

    /// <summary>
    /// Gets the optional inclusive maximum integer value.
    /// </summary>
    [JsonPropertyName("maxValue")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? MaxValue { get; init; }

    /// <summary>
    /// Gets the optional minimum length for string or array values.
    /// </summary>
    [JsonPropertyName("minLength")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? MinLength { get; init; }

    /// <summary>
    /// Gets the optional maximum length for string or array values.
    /// </summary>
    [JsonPropertyName("maxLength")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? MaxLength { get; init; }

    /// <summary>
    /// Gets the optional human-readable parameter description.
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    /// <summary>
    /// Gets optional custom metadata attached to the parameter definition.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, JsonElement>? Metadata { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscParameter? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return Type == other.Type
            && DscEquality.NullableJsonElementEquals(DefaultValue, other.DefaultValue)
            && DscEquality.JsonSequenceEquals(AllowedValues, other.AllowedValues)
            && MinValue == other.MinValue
            && MaxValue == other.MaxValue
            && MinLength == other.MinLength
            && MaxLength == other.MaxLength
            && string.Equals(Description, other.Description, StringComparison.Ordinal)
            && DscEquality.JsonDictionaryEquals(Metadata, other.Metadata);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Type);
        hash.Add(DscEquality.GetNullableJsonElementHashCode(DefaultValue));
        hash.Add(DscEquality.GetJsonSequenceHashCode(AllowedValues));
        hash.Add(MinValue);
        hash.Add(MaxValue);
        hash.Add(MinLength);
        hash.Add(MaxLength);
        hash.Add(Description, StringComparer.Ordinal);
        hash.Add(DscEquality.GetJsonDictionaryHashCode(Metadata));
        return hash.ToHashCode();
    }
}