using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Fluent builder for constructing <see cref="DscParameter"/> definitions.
/// </summary>
public sealed class DscParameterBuilder
{
    private readonly DscDataType _type;
    private JsonElement? _defaultValue;
    private List<JsonElement>? _allowedValues;
    private long? _minValue;
    private long? _maxValue;
    private long? _minLength;
    private long? _maxLength;
    private string? _description;
    private Dictionary<string, JsonElement>? _metadata;

    /// <summary>
    /// Initializes a new <see cref="DscParameterBuilder"/> for the specified <paramref name="type"/>.
    /// </summary>
    /// <param name="type">The parameter data type.</param>
    public DscParameterBuilder(DscDataType type)
    {
        _type = type;
    }

    /// <summary>
    /// Sets the parameter default value from a raw <see cref="JsonElement"/>.
    /// </summary>
    public DscParameterBuilder WithDefaultValue(JsonElement value)
    {
        _defaultValue = value.Clone();
        return this;
    }

    /// <summary>
    /// Sets the parameter default value from a string.
    /// </summary>
    public DscParameterBuilder WithDefaultValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _defaultValue = DscBuilderJson.SerializeString(value);
        return this;
    }

    /// <summary>
    /// Sets the parameter default value from an integer.
    /// </summary>
    public DscParameterBuilder WithDefaultValue(long value)
    {
        _defaultValue = DscBuilderJson.SerializeInt64(value);
        return this;
    }

    /// <summary>
    /// Sets the parameter default value from a boolean.
    /// </summary>
    public DscParameterBuilder WithDefaultValue(bool value)
    {
        _defaultValue = DscBuilderJson.SerializeBoolean(value);
        return this;
    }

    /// <summary>
    /// Sets the parameter default value by serializing <paramref name="value"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscParameterBuilder WithDefaultValue<T>(T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        _defaultValue = JsonSerializer.SerializeToElement(value, jsonTypeInfo).Clone();
        return this;
    }

    /// <summary>
    /// Adds allowed parameter values from raw <see cref="JsonElement"/> entries.
    /// </summary>
    public DscParameterBuilder WithAllowedValues(params ReadOnlySpan<JsonElement> values)
    {
        _allowedValues ??= [];
        foreach (JsonElement value in values)
        {
            _allowedValues.Add(value.Clone());
        }

        return this;
    }

    /// <summary>
    /// Adds allowed string parameter values.
    /// </summary>
    public DscParameterBuilder WithAllowedValues(params ReadOnlySpan<string> values)
    {
        _allowedValues ??= [];
        foreach (string value in values)
        {
            ArgumentNullException.ThrowIfNull(value);
            _allowedValues.Add(DscBuilderJson.SerializeString(value));
        }

        return this;
    }

    /// <summary>
    /// Adds allowed parameter values serialized using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscParameterBuilder WithAllowedValues<T>(IEnumerable<T> values, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        _allowedValues ??= [];
        foreach (T value in values)
        {
            _allowedValues.Add(JsonSerializer.SerializeToElement(value, jsonTypeInfo).Clone());
        }

        return this;
    }

    /// <summary>
    /// Sets the inclusive minimum integer value.
    /// </summary>
    public DscParameterBuilder WithMinValue(long minValue)
    {
        _minValue = minValue;
        return this;
    }

    /// <summary>
    /// Sets the inclusive maximum integer value.
    /// </summary>
    public DscParameterBuilder WithMaxValue(long maxValue)
    {
        _maxValue = maxValue;
        return this;
    }

    /// <summary>
    /// Sets the minimum length for string or array parameters.
    /// </summary>
    public DscParameterBuilder WithMinLength(long minLength)
    {
        _minLength = minLength;
        return this;
    }

    /// <summary>
    /// Sets the maximum length for string or array parameters.
    /// </summary>
    public DscParameterBuilder WithMaxLength(long maxLength)
    {
        _maxLength = maxLength;
        return this;
    }

    /// <summary>
    /// Sets the human-readable parameter description.
    /// </summary>
    public DscParameterBuilder WithDescription(string description)
    {
        ArgumentNullException.ThrowIfNull(description);
        _description = description;
        return this;
    }

    /// <summary>
    /// Attaches a custom metadata property to the parameter definition.
    /// </summary>
    public DscParameterBuilder WithMetadata(string key, JsonElement value)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        _metadata ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        _metadata[key] = value.Clone();
        return this;
    }

    /// <summary>
    /// Attaches a custom metadata property serialized with <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscParameterBuilder WithMetadata<T>(string key, T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        _metadata ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        _metadata[key] = JsonSerializer.SerializeToElement(value, jsonTypeInfo).Clone();
        return this;
    }

    /// <summary>
    /// Builds the configured <see cref="DscParameter"/>.
    /// </summary>
    public DscParameter Build()
    {
        return new DscParameter
        {
            Type = _type,
            DefaultValue = _defaultValue,
            AllowedValues = _allowedValues?.ToArray(),
            MinValue = _minValue,
            MaxValue = _maxValue,
            MinLength = _minLength,
            MaxLength = _maxLength,
            Description = _description,
            Metadata = _metadata is null ? null : new Dictionary<string, JsonElement>(_metadata, StringComparer.Ordinal)
        };
    }
}

/// <summary>
/// Fluent builder for constructing <see cref="DscOutput"/> definitions.
/// </summary>
public sealed class DscOutputBuilder
{
    private readonly DscDataType _type;
    private string? _value;
    private string? _condition;
    private DscCopy? _copy;

    /// <summary>
    /// Initializes a new <see cref="DscOutputBuilder"/> for the specified <paramref name="type"/>.
    /// </summary>
    public DscOutputBuilder(DscDataType type, string? valueExpression = null)
    {
        _type = type;
        _value = valueExpression;
    }

    /// <summary>
    /// Sets the output expression value.
    /// </summary>
    public DscOutputBuilder WithValue(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        _value = expression;
        return this;
    }

    /// <summary>
    /// Sets the optional condition controlling whether this output is evaluated.
    /// </summary>
    public DscOutputBuilder WithCondition(string condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _condition = condition;
        return this;
    }

    /// <summary>
    /// Sets the optional copy-loop specification for generating array outputs.
    /// </summary>
    public DscOutputBuilder WithCopy(DscCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        _copy = copy;
        return this;
    }

    /// <summary>
    /// Builds the configured <see cref="DscOutput"/>.
    /// </summary>
    public DscOutput Build()
    {
        return new DscOutput
        {
            Type = _type,
            Value = _value,
            Condition = _condition,
            Copy = _copy
        };
    }
}

internal static class DscBuilderJson
{
    public static JsonElement SerializeString(string value)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStringValue(value);
        }

        using JsonDocument doc = JsonDocument.Parse(stream.ToArray());
        return doc.RootElement.Clone();
    }

    public static JsonElement SerializeInt64(long value)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteNumberValue(value);
        }

        using JsonDocument doc = JsonDocument.Parse(stream.ToArray());
        return doc.RootElement.Clone();
    }

    public static JsonElement SerializeBoolean(bool value)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteBooleanValue(value);
        }

        using JsonDocument doc = JsonDocument.Parse(stream.ToArray());
        return doc.RootElement.Clone();
    }
}