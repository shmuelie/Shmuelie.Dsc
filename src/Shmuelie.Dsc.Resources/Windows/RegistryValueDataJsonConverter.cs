using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Reflection-free <see cref="JsonConverter{T}"/> for <see cref="RegistryValueData"/>.
/// </summary>
internal sealed class RegistryValueDataJsonConverter : JsonConverter<RegistryValueData>
{
    /// <inheritdoc/>
    public override RegistryValueData? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            string? token = reader.GetString();
            if (string.Equals(token, "None", StringComparison.Ordinal))
            {
                return RegistryNoneValueData.Instance;
            }

            throw new JsonException($"Unsupported registry valueData string '{token}'. Expected 'None'.");
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected 'None' or an object representing registry valueData.");
        }

        RegistryValueData? result = null;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return result ?? throw new JsonException("Registry valueData object must contain exactly one property.");
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected property name in registry valueData object.");
            }

            if (result is not null)
            {
                throw new JsonException("Registry valueData object must contain only a single property.");
            }

            string propertyName = reader.GetString()!;
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON while reading registry valueData.");
            }

            result = propertyName switch
            {
                "String" => new RegistryStringValueData(
                    reader.TokenType == JsonTokenType.String
                        ? reader.GetString()!
                        : throw new JsonException("Expected string for Registry String valueData.")),
                "ExpandString" => new RegistryExpandStringValueData(
                    reader.TokenType == JsonTokenType.String
                        ? reader.GetString()!
                        : throw new JsonException("Expected string for Registry ExpandString valueData.")),
                "MultiString" => new RegistryMultiStringValueData(
                    JsonSerializer.Deserialize(ref reader, DscBuiltinResourcesJsonSerializerContext.Default.IReadOnlyListString)
                    ?? throw new JsonException("Expected string array for Registry MultiString valueData.")),
                "Binary" => new RegistryBinaryValueData(
                    JsonSerializer.Deserialize(ref reader, DscBuiltinResourcesJsonSerializerContext.Default.IReadOnlyListByte)
                    ?? throw new JsonException("Expected byte array for Registry Binary valueData.")),
                "DWord" => reader.TokenType == JsonTokenType.Number && reader.TryGetUInt32(out uint dword)
                    ? new RegistryDWordValueData(dword)
                    : throw new JsonException("Expected unsigned 32-bit integer for Registry DWord valueData."),
                "QWord" => reader.TokenType == JsonTokenType.Number && reader.TryGetUInt64(out ulong qword)
                    ? new RegistryQWordValueData(qword)
                    : throw new JsonException("Expected unsigned 64-bit integer for Registry QWord valueData."),
                _ => throw new JsonException($"Unsupported registry valueData kind '{propertyName}'.")
            };
        }

        throw new JsonException("Unexpected end of JSON while reading registry valueData.");
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, RegistryValueData value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case RegistryNoneValueData:
                writer.WriteStringValue("None");
                break;
            case RegistryStringValueData stringData:
                writer.WriteStartObject();
                writer.WriteString("String", stringData.Value);
                writer.WriteEndObject();
                break;
            case RegistryExpandStringValueData expandData:
                writer.WriteStartObject();
                writer.WriteString("ExpandString", expandData.Value);
                writer.WriteEndObject();
                break;
            case RegistryMultiStringValueData multiData:
                writer.WriteStartObject();
                writer.WritePropertyName("MultiString");
                JsonSerializer.Serialize(writer, multiData.Value, DscBuiltinResourcesJsonSerializerContext.Default.IReadOnlyListString);
                writer.WriteEndObject();
                break;
            case RegistryBinaryValueData binaryData:
                writer.WriteStartObject();
                writer.WritePropertyName("Binary");
                JsonSerializer.Serialize(writer, binaryData.Value, DscBuiltinResourcesJsonSerializerContext.Default.IReadOnlyListByte);
                writer.WriteEndObject();
                break;
            case RegistryDWordValueData dwordData:
                writer.WriteStartObject();
                writer.WriteNumber("DWord", dwordData.Value);
                writer.WriteEndObject();
                break;
            case RegistryQWordValueData qwordData:
                writer.WriteStartObject();
                writer.WriteNumber("QWord", qwordData.Value);
                writer.WriteEndObject();
                break;
            default:
                throw new JsonException($"Unsupported RegistryValueData type '{value.GetType()}'.");
        }
    }
}