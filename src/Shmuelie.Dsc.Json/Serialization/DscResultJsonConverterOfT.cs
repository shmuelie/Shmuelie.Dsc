using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Shmuelie.Dsc.Json.Serialization;

/// <summary>
/// Reflection-free <see cref="JsonConverter{T}"/> for <see cref="DscResult{TResponse}"/> unions.
/// Register closed instances in <see cref="JsonSerializerOptions.Converters"/> when deserializing or serializing
/// operation results with custom <typeparamref name="TResponse"/> types (such as <see cref="DscGetResponse{TState}"/>).
/// </summary>
/// <typeparam name="TResponse">The leaf response type corresponding to the DSC operation.</typeparam>
public sealed class DscResultJsonConverter<TResponse> : JsonConverter<DscResult<TResponse>>
    where TResponse : DscResponse
{
    /// <inheritdoc/>
    public override DscResult<TResponse>? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.StartObject => new DscLeafResult<TResponse>(
                JsonSerializer.Deserialize(ref reader, GetTypeInfo<TResponse>(options))
                ?? throw new JsonException("Expected a response object.")),
            JsonTokenType.StartArray => new DscChildResults<TResponse>(
                JsonSerializer.Deserialize(ref reader, GetTypeInfo<IReadOnlyList<DscResourceResult<TResponse>>>(options))
                ?? throw new JsonException("Expected an array of resource results.")),
            _ => throw new JsonException("Expected a response object or an array of resource results.")
        };
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, DscResult<TResponse> value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case DscLeafResult<TResponse> leaf:
                JsonSerializer.Serialize(writer, leaf.Response, GetTypeInfo<TResponse>(options));
                break;
            case DscChildResults<TResponse> children:
                JsonSerializer.Serialize(writer, children.Results, GetTypeInfo<IReadOnlyList<DscResourceResult<TResponse>>>(options));
                break;
            default:
                throw new JsonException($"Unsupported result type '{value.GetType()}'.");
        }
    }

    private static JsonTypeInfo<T> GetTypeInfo<T>(JsonSerializerOptions options)
    {
        return options.TryGetTypeInfo(typeof(T), out JsonTypeInfo? typeInfo) && typeInfo is JsonTypeInfo<T> typed
            ? typed
            : throw new JsonException(
                $"No JsonTypeInfo registered for '{typeof(T)}'. Ensure DscJsonSerializerContext and your custom JsonSerializerContext are configured on JsonSerializerOptions.");
    }
}