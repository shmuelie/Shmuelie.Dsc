using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json.Serialization;

/// <summary>
/// NativeAOT-safe JSON converter for polymorphic <see cref="DscCommandArgument"/> manifest entries.
/// </summary>
public sealed class DscCommandArgumentJsonConverter : JsonConverter<DscCommandArgument>
{
    /// <inheritdoc/>
    public override DscCommandArgument Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return new DscStringCommandArgument(reader.GetString()!);
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"Expected string or object token for DSC command argument, but found '{reader.TokenType}'.");
        }

        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
        JsonElement root = doc.RootElement;

        if (root.TryGetProperty("jsonInputArg", out JsonElement jsonInput) && jsonInput.ValueKind == JsonValueKind.String)
        {
            bool? mandatory = null;
            if (root.TryGetProperty("mandatory", out JsonElement mandatoryElement))
            {
                if (mandatoryElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    mandatory = mandatoryElement.GetBoolean();
                }
                else if (mandatoryElement.ValueKind != JsonValueKind.Null)
                {
                    throw new JsonException("Expected boolean or null for 'mandatory' in jsonInputArg.");
                }
            }

            return new DscJsonInputCommandArgument
            {
                JsonInputArg = jsonInput.GetString()!,
                Mandatory = mandatory
            };
        }

        if (root.TryGetProperty("adaptedContentArg", out JsonElement adapted) && adapted.ValueKind == JsonValueKind.String)
        {
            return new DscAdaptedContentCommandArgument(adapted.GetString()!);
        }

        if (root.TryGetProperty("whatIfArg", out JsonElement whatIf) && whatIf.ValueKind == JsonValueKind.String)
        {
            return new DscWhatIfCommandArgument(whatIf.GetString()!);
        }

        if (root.TryGetProperty("resourcePathArg", out JsonElement resourcePath) && resourcePath.ValueKind == JsonValueKind.String)
        {
            bool? includeQuotes = null;
            if (root.TryGetProperty("includeQuotes", out JsonElement quotesElement))
            {
                if (quotesElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    includeQuotes = quotesElement.GetBoolean();
                }
                else if (quotesElement.ValueKind != JsonValueKind.Null)
                {
                    throw new JsonException("Expected boolean or null for 'includeQuotes' in resourcePathArg.");
                }
            }

            return new DscResourcePathCommandArgument
            {
                ResourcePathArg = resourcePath.GetString()!,
                IncludeQuotes = includeQuotes
            };
        }

        if (root.TryGetProperty("resourceTypeArg", out JsonElement resourceType) && resourceType.ValueKind == JsonValueKind.String)
        {
            return new DscResourceTypeCommandArgument(resourceType.GetString()!);
        }

        if (root.TryGetProperty("resourceVersionArg", out JsonElement resourceVersion) && resourceVersion.ValueKind == JsonValueKind.String)
        {
            return new DscResourceVersionCommandArgument(resourceVersion.GetString()!);
        }

        return new DscCustomCommandArgument { RawValue = root.Clone() };
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, DscCommandArgument value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        switch (value)
        {
            case DscStringCommandArgument str:
                writer.WriteStringValue(str.Value);
                break;

            case DscJsonInputCommandArgument jsonInput:
                writer.WriteStartObject();
                writer.WriteString("jsonInputArg", jsonInput.JsonInputArg);
                if (jsonInput.Mandatory is { } mandatory)
                {
                    writer.WriteBoolean("mandatory", mandatory);
                }
                writer.WriteEndObject();
                break;

            case DscAdaptedContentCommandArgument adapted:
                writer.WriteStartObject();
                writer.WriteString("adaptedContentArg", adapted.AdaptedContentArg);
                writer.WriteEndObject();
                break;

            case DscWhatIfCommandArgument whatIf:
                writer.WriteStartObject();
                writer.WriteString("whatIfArg", whatIf.WhatIfArg);
                writer.WriteEndObject();
                break;

            case DscResourcePathCommandArgument resourcePath:
                writer.WriteStartObject();
                writer.WriteString("resourcePathArg", resourcePath.ResourcePathArg);
                if (resourcePath.IncludeQuotes is { } includeQuotes)
                {
                    writer.WriteBoolean("includeQuotes", includeQuotes);
                }
                writer.WriteEndObject();
                break;

            case DscResourceTypeCommandArgument resourceType:
                writer.WriteStartObject();
                writer.WriteString("resourceTypeArg", resourceType.ResourceTypeArg);
                writer.WriteEndObject();
                break;

            case DscResourceVersionCommandArgument resourceVersion:
                writer.WriteStartObject();
                writer.WriteString("resourceVersionArg", resourceVersion.ResourceVersionArg);
                writer.WriteEndObject();
                break;

            case DscCustomCommandArgument custom:
                custom.RawValue.WriteTo(writer);
                break;

            default:
                throw new JsonException($"Unsupported command argument type '{value.GetType()}'.");
        }
    }
}