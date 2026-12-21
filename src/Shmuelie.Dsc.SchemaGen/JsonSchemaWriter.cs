using System.Globalization;
using System.Text;

namespace Shmuelie.Dsc.SchemaGen;

internal static class JsonSchemaWriter
{
    public static string Write(SchemaDocumentModel document)
    {
        StringBuilder sb = new();
        sb.Append("{\n");
        bool hasEntry = false;

        WriteKeyValue(sb, ref hasEntry, 1, "$schema", document.SchemaUri);
        WriteKeyValue(sb, ref hasEntry, 1, "title", document.Title);
        if (!string.IsNullOrWhiteSpace(document.Description))
        {
            WriteKeyValue(sb, ref hasEntry, 1, "description", document.Description!);
        }

        if (!document.RootOneOfRefNames.IsEmpty)
        {
            WriteCommaAndNewline(sb, ref hasEntry);
            WriteIndent(sb, 1);
            sb.Append("\"oneOf\": [\n");
            for (int i = 0; i < document.RootOneOfRefNames.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(",\n");
                }

                WriteIndent(sb, 2);
                sb.Append("{ \"$ref\": ");
                WriteJsonString(sb, "#/$defs/" + document.RootOneOfRefNames[i]);
                sb.Append(" }");
            }

            sb.Append('\n');
            WriteIndent(sb, 1);
            sb.Append(']');
        }
        else
        {
            WriteObjectBody(
                sb,
                ref hasEntry,
                1,
                document.AdditionalProperties,
                document.ExtensionDataValueType,
                document.Properties,
                discriminatorPropertyName: null,
                discriminatorConstantValue: null);
        }

        if (!document.Definitions.IsEmpty)
        {
            WriteCommaAndNewline(sb, ref hasEntry);
            WriteIndent(sb, 1);
            sb.Append("\"$defs\": {\n");
            for (int i = 0; i < document.Definitions.Length; i++)
            {
                SchemaDefinitionModel def = document.Definitions[i];
                if (i > 0)
                {
                    sb.Append(",\n");
                }

                WriteIndent(sb, 2);
                WriteJsonString(sb, def.DefName);
                sb.Append(": {\n");
                bool defEntry = false;
                if (!string.IsNullOrWhiteSpace(def.Description))
                {
                    WriteKeyValue(sb, ref defEntry, 3, "description", def.Description!);
                }

                WriteObjectBody(
                    sb,
                    ref defEntry,
                    3,
                    def.AdditionalProperties,
                    def.ExtensionDataValueType,
                    def.Properties,
                    def.DiscriminatorPropertyName,
                    def.DiscriminatorConstantValue);

                sb.Append('\n');
                WriteIndent(sb, 2);
                sb.Append('}');
            }

            sb.Append('\n');
            WriteIndent(sb, 1);
            sb.Append('}');
        }

        sb.Append("\n}");
        return sb.ToString();
    }

    private static void WriteObjectBody(
        StringBuilder sb,
        ref bool hasEntry,
        int indent,
        bool additionalProperties,
        SchemaTypeModel? extensionDataValueType,
        EquatableArray<SchemaPropertyModel> properties,
        string? discriminatorPropertyName,
        string? discriminatorConstantValue)
    {
        WriteKeyValue(sb, ref hasEntry, indent, "type", "object");

        if (extensionDataValueType is not null)
        {
            WriteCommaAndNewline(sb, ref hasEntry);
            WriteIndent(sb, indent);
            sb.Append("\"additionalProperties\": {\n");
            bool extEntry = false;
            WriteTypeKeywords(sb, ref extEntry, indent + 1, extensionDataValueType, prop: null);
            sb.Append('\n');
            WriteIndent(sb, indent);
            sb.Append('}');
        }
        else
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "additionalProperties", additionalProperties ? "true" : "false");
        }

        List<string> required = [];
        if (!string.IsNullOrEmpty(discriminatorPropertyName))
        {
            required.Add(discriminatorPropertyName!);
        }

        foreach (SchemaPropertyModel prop in properties)
        {
            if (prop.IsRequired && !prop.ReadOnly && !string.Equals(prop.JsonName, discriminatorPropertyName, StringComparison.Ordinal))
            {
                required.Add(prop.JsonName);
            }
        }

        if (required.Count > 0)
        {
            WriteCommaAndNewline(sb, ref hasEntry);
            WriteIndent(sb, indent);
            sb.Append("\"required\": [");
            for (int i = 0; i < required.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                WriteJsonString(sb, required[i]);
            }

            sb.Append(']');
        }

        WriteCommaAndNewline(sb, ref hasEntry);
        WriteIndent(sb, indent);
        sb.Append("\"properties\": {");

        bool hasProp = false;
        if (!string.IsNullOrEmpty(discriminatorPropertyName) && discriminatorConstantValue is not null)
        {
            sb.Append('\n');
            WriteIndent(sb, indent + 1);
            WriteJsonString(sb, discriminatorPropertyName!);
            sb.Append(": { \"const\": ");
            WriteJsonString(sb, discriminatorConstantValue);
            sb.Append(" }");
            hasProp = true;
        }

        foreach (SchemaPropertyModel prop in properties)
        {
            if (string.Equals(prop.JsonName, discriminatorPropertyName, StringComparison.Ordinal))
            {
                continue;
            }

            if (hasProp)
            {
                sb.Append(",\n");
            }
            else
            {
                sb.Append('\n');
            }

            hasProp = true;
            WriteIndent(sb, indent + 1);
            WriteJsonString(sb, prop.JsonName);
            sb.Append(": {\n");
            bool propEntry = false;
            WriteTypeKeywords(sb, ref propEntry, indent + 2, prop.Type, prop);
            WritePropertyAnnotations(sb, ref propEntry, indent + 2, prop);
            sb.Append('\n');
            WriteIndent(sb, indent + 1);
            sb.Append('}');
        }

        if (hasProp)
        {
            sb.Append('\n');
            WriteIndent(sb, indent);
        }

        sb.Append('}');
    }

    private static void WriteTypeKeywords(
        StringBuilder sb,
        ref bool hasEntry,
        int indent,
        SchemaTypeModel type,
        SchemaPropertyModel? prop)
    {
        if (type.Kind == SchemaNodeKind.ObjectRef && type.RefName is not null)
        {
            if (type.EmitNullInTypeUnion)
            {
                WriteCommaAndNewline(sb, ref hasEntry);
                WriteIndent(sb, indent);
                sb.Append("\"anyOf\": [\n");
                WriteIndent(sb, indent + 1);
                sb.Append("{ \"$ref\": ");
                WriteJsonString(sb, "#/$defs/" + type.RefName);
                sb.Append(" },\n");
                WriteIndent(sb, indent + 1);
                sb.Append("{ \"type\": \"null\" }\n");
                WriteIndent(sb, indent);
                sb.Append(']');
            }
            else
            {
                WriteKeyValue(sb, ref hasEntry, indent, "$ref", "#/$defs/" + type.RefName);
            }

            return;
        }

        if (type.Kind == SchemaNodeKind.PolymorphicOneOf && !type.PolymorphicRefNames.IsEmpty)
        {
            WriteCommaAndNewline(sb, ref hasEntry);
            WriteIndent(sb, indent);
            sb.Append("\"oneOf\": [\n");
            int idx = 0;
            for (int i = 0; i < type.PolymorphicRefNames.Length; i++)
            {
                if (idx++ > 0)
                {
                    sb.Append(",\n");
                }

                WriteIndent(sb, indent + 1);
                sb.Append("{ \"$ref\": ");
                WriteJsonString(sb, "#/$defs/" + type.PolymorphicRefNames[i]);
                sb.Append(" }");
            }

            if (type.EmitNullInTypeUnion)
            {
                if (idx > 0)
                {
                    sb.Append(",\n");
                }

                WriteIndent(sb, indent + 1);
                sb.Append("{ \"type\": \"null\" }");
            }

            sb.Append('\n');
            WriteIndent(sb, indent);
            sb.Append(']');
            return;
        }

        string? jsonType = type.Kind switch
        {
            SchemaNodeKind.String => "string",
            SchemaNodeKind.Boolean => "boolean",
            SchemaNodeKind.Integer => "integer",
            SchemaNodeKind.Number => "number",
            SchemaNodeKind.Array => "array",
            SchemaNodeKind.Dictionary => "object",
            SchemaNodeKind.AnyObject => "object",
            _ => null,
        };

        if (jsonType is not null)
        {
            if (type.EmitNullInTypeUnion)
            {
                WriteKeyRawValue(sb, ref hasEntry, indent, "type", "[\"" + jsonType + "\", \"null\"]");
            }
            else
            {
                WriteKeyValue(sb, ref hasEntry, indent, "type", jsonType);
            }
        }

        string? format = !string.IsNullOrWhiteSpace(prop?.FormatOverride) ? prop!.FormatOverride : type.Format;
        if (!string.IsNullOrWhiteSpace(format))
        {
            WriteKeyValue(sb, ref hasEntry, indent, "format", format!);
        }

        if (prop is not null && !prop.AllowedValues.IsEmpty)
        {
            WriteStringEnum(sb, ref hasEntry, indent, prop.AllowedValues);
        }
        else if (!type.EnumStringValues.IsEmpty)
        {
            WriteStringEnum(sb, ref hasEntry, indent, type.EnumStringValues);
        }
        else if (!type.EnumIntValues.IsEmpty)
        {
            WriteCommaAndNewline(sb, ref hasEntry);
            WriteIndent(sb, indent);
            sb.Append("\"enum\": [");
            for (int i = 0; i < type.EnumIntValues.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(type.EnumIntValues[i].ToString(CultureInfo.InvariantCulture));
            }

            sb.Append(']');
        }

        if (type.Kind == SchemaNodeKind.Array && type.ItemType is not null)
        {
            WriteCommaAndNewline(sb, ref hasEntry);
            WriteIndent(sb, indent);
            sb.Append("\"items\": {\n");
            bool itemEntry = false;
            WriteTypeKeywords(sb, ref itemEntry, indent + 1, type.ItemType, prop: null);
            sb.Append('\n');
            WriteIndent(sb, indent);
            sb.Append('}');
        }

        if (type.Kind == SchemaNodeKind.Dictionary)
        {
            if (type.DictionaryValueType is not null && type.DictionaryValueType.Kind != SchemaNodeKind.Any)
            {
                WriteCommaAndNewline(sb, ref hasEntry);
                WriteIndent(sb, indent);
                sb.Append("\"additionalProperties\": {\n");
                bool dictEntry = false;
                WriteTypeKeywords(sb, ref dictEntry, indent + 1, type.DictionaryValueType, prop: null);
                sb.Append('\n');
                WriteIndent(sb, indent);
                sb.Append('}');
            }
            else
            {
                WriteKeyRawValue(sb, ref hasEntry, indent, "additionalProperties", "true");
            }
        }
    }

    private static void WritePropertyAnnotations(
        StringBuilder sb,
        ref bool hasEntry,
        int indent,
        SchemaPropertyModel prop)
    {
        if (prop.MinLength.HasValue)
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "minLength", prop.MinLength.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (prop.MaxLength.HasValue)
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "maxLength", prop.MaxLength.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (!string.IsNullOrEmpty(prop.Pattern))
        {
            WriteKeyValue(sb, ref hasEntry, indent, "pattern", prop.Pattern!);
        }

        if (prop.Minimum.HasValue)
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "minimum", FormatNumber(prop.Minimum.Value));
        }

        if (prop.Maximum.HasValue)
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "maximum", FormatNumber(prop.Maximum.Value));
        }

        if (prop.MinItems.HasValue)
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "minItems", prop.MinItems.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (prop.MaxItems.HasValue)
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "maxItems", prop.MaxItems.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (prop.UniqueItems)
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "uniqueItems", "true");
        }

        if (prop.ReadOnly)
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "readOnly", "true");
        }

        if (prop.WriteOnly)
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "writeOnly", "true");
        }

        if (!string.IsNullOrWhiteSpace(prop.DefaultJson))
        {
            WriteKeyRawValue(sb, ref hasEntry, indent, "default", prop.DefaultJson!.Trim());
        }

        if (!string.IsNullOrWhiteSpace(prop.Description))
        {
            WriteKeyValue(sb, ref hasEntry, indent, "description", prop.Description!);
        }
    }

    private static void WriteStringEnum(StringBuilder sb, ref bool hasEntry, int indent, EquatableArray<string> values)
    {
        WriteCommaAndNewline(sb, ref hasEntry);
        WriteIndent(sb, indent);
        sb.Append("\"enum\": [");
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            WriteJsonString(sb, values[i]);
        }

        sb.Append(']');
    }

    private static string FormatNumber(double value)
    {
        if (Math.Floor(value) == value && value >= long.MinValue && value <= long.MaxValue)
        {
            return ((long)value).ToString(CultureInfo.InvariantCulture);
        }

        return value.ToString("G17", CultureInfo.InvariantCulture);
    }

    private static void WriteKeyValue(StringBuilder sb, ref bool hasEntry, int indent, string key, string value)
    {
        WriteCommaAndNewline(sb, ref hasEntry);
        WriteIndent(sb, indent);
        WriteJsonString(sb, key);
        sb.Append(": ");
        WriteJsonString(sb, value);
    }

    private static void WriteKeyRawValue(StringBuilder sb, ref bool hasEntry, int indent, string key, string rawJsonValue)
    {
        WriteCommaAndNewline(sb, ref hasEntry);
        WriteIndent(sb, indent);
        WriteJsonString(sb, key);
        sb.Append(": ");
        sb.Append(rawJsonValue);
    }

    private static void WriteCommaAndNewline(StringBuilder sb, ref bool hasEntry)
    {
        if (hasEntry)
        {
            sb.Append(",\n");
        }

        hasEntry = true;
    }

    private static void WriteIndent(StringBuilder sb, int level)
    {
        for (int i = 0; i < level; i++)
        {
            sb.Append("  ");
        }
    }

    private static void WriteJsonString(StringBuilder sb, string value)
    {
        sb.Append('"');
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            switch (c)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '\b':
                    sb.Append("\\b");
                    break;
                case '\f':
                    sb.Append("\\f");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                default:
                    if (c < 0x20)
                    {
                        sb.Append("\\u");
                        sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(c);
                    }

                    break;
            }
        }

        sb.Append('"');
    }
}