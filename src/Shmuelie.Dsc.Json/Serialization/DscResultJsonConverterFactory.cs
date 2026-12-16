using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json.Serialization;

/// <summary>
/// Reflection-free <see cref="JsonConverterFactory"/> for <see cref="DscResult{TResponse}"/> and <see cref="DscResult{TResponse, TResourceMetadata}"/> unions.
/// </summary>
public sealed class DscResultJsonConverterFactory : JsonConverterFactory
{
    /// <inheritdoc/>
    public override bool CanConvert(Type typeToConvert)
    {
        return typeToConvert.IsGenericType
            && (typeToConvert.GetGenericTypeDefinition() == typeof(DscResult<>)
                || typeToConvert.GetGenericTypeDefinition() == typeof(DscResult<,>));
    }

    /// <inheritdoc/>
    public override JsonConverter? CreateConverter(Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
    {
        if (typeToConvert == typeof(DscResult<DscGetResponse>))
        {
            return new DscResultJsonConverter<DscGetResponse>();
        }

        if (typeToConvert == typeof(DscResult<DscTestResponse>))
        {
            return new DscResultJsonConverter<DscTestResponse>();
        }

        if (typeToConvert == typeof(DscResult<DscSetResponse>))
        {
            return new DscResultJsonConverter<DscSetResponse>();
        }

        if (typeToConvert == typeof(DscResult<DscGetResponse, DscMetadata>))
        {
            return new DscResultJsonConverter<DscGetResponse, DscMetadata>();
        }

        if (typeToConvert == typeof(DscResult<DscTestResponse, DscMetadata>))
        {
            return new DscResultJsonConverter<DscTestResponse, DscMetadata>();
        }

        if (typeToConvert == typeof(DscResult<DscSetResponse, DscMetadata>))
        {
            return new DscResultJsonConverter<DscSetResponse, DscMetadata>();
        }

        if (typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(DscResult<>))
        {
            Type[] arguments = typeToConvert.GetGenericArguments();
            throw new InvalidOperationException(
                $"No converter is registered for '{typeToConvert}'. Register 'new DscResultJsonConverter<{arguments[0].Name}>()' in JsonSerializerOptions.Converters for AOT-safe serialization.");
        }

        if (typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(DscResult<,>))
        {
            Type[] arguments = typeToConvert.GetGenericArguments();
            throw new InvalidOperationException(
                $"No converter is registered for '{typeToConvert}'. Register 'new DscResultJsonConverter<{arguments[0].Name}, {arguments[1].Name}>()' in JsonSerializerOptions.Converters for AOT-safe serialization.");
        }

        return null;
    }
}