using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Yaml;

/// <summary>
/// Provides reflection-free, NativeAOT-compatible YAML 1.2 serialization and deserialization for
/// <c>Shmuelie.Dsc.Json</c> models using <see cref="JsonTypeInfo{T}"/>.
/// </summary>
public static class DscYamlSerializer
{
    /// <summary>
    /// Deserializes a YAML string into <typeparamref name="T"/> using the provided source-generated <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="T">The target model type.</typeparam>
    /// <param name="yaml">The YAML 1.2 text to deserialize.</param>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="T"/>.</param>
    /// <returns>The deserialized <typeparamref name="T"/> instance, or <see langword="default"/> for a YAML null document.</returns>
    public static T? Deserialize<T>(string yaml, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        byte[] utf8Json = YamlParser.ParseToUtf8Json(yaml);
        return JsonSerializer.Deserialize(utf8Json, jsonTypeInfo);
    }

    /// <summary>
    /// Deserializes YAML from <paramref name="reader"/> into <typeparamref name="T"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public static T? Deserialize<T>(TextReader reader, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        return Deserialize(reader.ReadToEnd(), jsonTypeInfo);
    }

    /// <summary>
    /// Deserializes a <c>.dsc.yaml</c> configuration document into <see cref="DscConfigurationDocument"/>.
    /// </summary>
    public static DscConfigurationDocument? DeserializeDocument(string yaml)
    {
        return Deserialize(yaml, DscJsonSerializerContext.Default.DscConfigurationDocument);
    }

    /// <summary>
    /// Deserializes a YAML <c>dsc config get</c> result into <see cref="DscConfigurationGetResult"/>.
    /// </summary>
    public static DscConfigurationGetResult? DeserializeGetResult(string yaml)
    {
        return Deserialize(yaml, DscJsonSerializerContext.Default.DscConfigurationGetResult);
    }

    /// <summary>
    /// Deserializes a YAML <c>dsc config test</c> result into <see cref="DscConfigurationTestResult"/>.
    /// </summary>
    public static DscConfigurationTestResult? DeserializeTestResult(string yaml)
    {
        return Deserialize(yaml, DscJsonSerializerContext.Default.DscConfigurationTestResult);
    }

    /// <summary>
    /// Deserializes a YAML <c>dsc config set</c> result into <see cref="DscConfigurationSetResult"/>.
    /// </summary>
    public static DscConfigurationSetResult? DeserializeSetResult(string yaml)
    {
        return Deserialize(yaml, DscJsonSerializerContext.Default.DscConfigurationSetResult);
    }

    /// <summary>
    /// Parses a YAML 1.2 document into a detached <see cref="JsonElement"/>.
    /// </summary>
    public static JsonElement ToJsonElement(string yaml)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        byte[] utf8Json = YamlParser.ParseToUtf8Json(yaml);
        using JsonDocument doc = JsonDocument.Parse(utf8Json);
        return doc.RootElement.Clone();
    }

    /// <summary>
    /// Converts a YAML 1.2 document into a JSON string.
    /// </summary>
    public static string ToJson(string yaml, bool indented = false)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        byte[] utf8Json = YamlParser.ParseToUtf8Json(yaml);
        if (!indented)
        {
            return Encoding.UTF8.GetString(utf8Json);
        }

        using JsonDocument doc = JsonDocument.Parse(utf8Json);
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            doc.RootElement.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Serializes <paramref name="value"/> to clean, idiomatic YAML using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public static string Serialize<T>(T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        return Serialize(value, jsonTypeInfo, options: null);
    }

    /// <summary>
    /// Serializes <paramref name="value"/> to clean, idiomatic YAML using <paramref name="jsonTypeInfo"/> and optional writer <paramref name="options"/>.
    /// </summary>
    public static string Serialize<T>(T value, JsonTypeInfo<T> jsonTypeInfo, DscYamlWriterOptions? options)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        using StringWriter writer = new();
        Serialize(writer, value, jsonTypeInfo, options);
        return writer.ToString();
    }

    /// <summary>
    /// Serializes <paramref name="value"/> as YAML into <paramref name="writer"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public static void Serialize<T>(TextWriter writer, T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        Serialize(writer, value, jsonTypeInfo, options: null);
    }

    /// <summary>
    /// Serializes <paramref name="value"/> as YAML into <paramref name="writer"/> using <paramref name="jsonTypeInfo"/> and optional writer <paramref name="options"/>.
    /// </summary>
    public static void Serialize<T>(TextWriter writer, T value, JsonTypeInfo<T> jsonTypeInfo, DscYamlWriterOptions? options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        JsonElement element = JsonSerializer.SerializeToElement(value, jsonTypeInfo);
        YamlWriter.WriteElement(writer, element, options ?? DscYamlWriterOptions.Default);
    }

    /// <summary>
    /// Serializes a <see cref="DscConfigurationDocument"/> to YAML.
    /// </summary>
    public static string SerializeDocument(DscConfigurationDocument document, DscYamlWriterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument, options);
    }

    /// <summary>
    /// Converts a <see cref="JsonElement"/> to YAML.
    /// </summary>
    public static string FromJsonElement(JsonElement element, DscYamlWriterOptions? options = null)
    {
        using StringWriter writer = new();
        YamlWriter.WriteElement(writer, element, options ?? DscYamlWriterOptions.Default);
        return writer.ToString();
    }

    /// <summary>
    /// Converts a JSON string to YAML.
    /// </summary>
    public static string FromJson(string json, DscYamlWriterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        using JsonDocument doc = JsonDocument.Parse(json);
        return FromJsonElement(doc.RootElement, options);
    }
}