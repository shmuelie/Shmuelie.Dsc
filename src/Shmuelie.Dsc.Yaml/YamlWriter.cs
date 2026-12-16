using System.Globalization;
using System.Text.Json;

namespace Shmuelie.Dsc.Yaml;

internal static class YamlWriter
{
    public static void WriteElement(TextWriter writer, JsonElement element, DscYamlWriterOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);
        int indentSize = options.IndentSize > 0 ? options.IndentSize : 2;

        if (options.EmitDocumentStart)
        {
            writer.WriteLine("---");
        }

        WriteValue(writer, element, indent: 0, indentSize, options, isRoot: true);
        writer.WriteLine();
    }

    private static void WriteValue(
        TextWriter writer,
        JsonElement element,
        int indent,
        int indentSize,
        DscYamlWriterOptions options,
        bool isRoot)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                writer.Write("null");
                break;

            case JsonValueKind.True:
                writer.Write("true");
                break;

            case JsonValueKind.False:
                writer.Write("false");
                break;

            case JsonValueKind.Number:
                writer.Write(element.GetRawText());
                break;

            case JsonValueKind.String:
                WriteString(writer, element.GetString()!, indent, indentSize, options);
                break;

            case JsonValueKind.Array:
                WriteArray(writer, element, indent, indentSize, options, isRoot);
                break;

            case JsonValueKind.Object:
                WriteObject(writer, element, indent, indentSize, options, isRoot);
                break;
        }
    }

    private static void WriteObject(
        TextWriter writer,
        JsonElement element,
        int indent,
        int indentSize,
        DscYamlWriterOptions options,
        bool isRoot,
        bool skipFirstIndent = false)
    {
        bool any = false;
        bool first = true;
        foreach (JsonProperty property in element.EnumerateObject())
        {
            any = true;
            if (!first)
            {
                writer.WriteLine();
            }

            if (!(first && skipFirstIndent))
            {
                WriteIndent(writer, indent);
            }

            WriteKey(writer, property.Name);
            writer.Write(':');

            JsonElement val = property.Value;
            if (val.ValueKind == JsonValueKind.Object && HasAnyProperties(val))
            {
                writer.WriteLine();
                WriteObject(writer, val, indent + indentSize, indentSize, options, isRoot: false);
            }
            else if (val.ValueKind == JsonValueKind.Array && val.GetArrayLength() > 0)
            {
                writer.WriteLine();
                WriteArray(writer, val, indent + indentSize, indentSize, options, isRoot: false);
            }
            else
            {
                writer.Write(' ');
                WriteValue(writer, val, indent + indentSize, indentSize, options, isRoot: false);
            }

            first = false;
        }

        if (!any)
        {
            if (isRoot)
            {
                WriteIndent(writer, indent);
            }

            writer.Write("{}");
        }
    }

    private static void WriteArray(
        TextWriter writer,
        JsonElement element,
        int indent,
        int indentSize,
        DscYamlWriterOptions options,
        bool isRoot)
    {
        if (element.GetArrayLength() == 0)
        {
            if (isRoot)
            {
                WriteIndent(writer, indent);
            }

            writer.Write("[]");
            return;
        }

        bool first = true;
        foreach (JsonElement item in element.EnumerateArray())
        {
            if (!first)
            {
                writer.WriteLine();
            }

            WriteIndent(writer, indent);
            writer.Write('-');

            if (item.ValueKind == JsonValueKind.Object && HasAnyProperties(item))
            {
                writer.Write(' ');
                WriteObject(writer, item, indent + 2, indentSize, options, isRoot: false, skipFirstIndent: true);
            }
            else if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() > 0)
            {
                writer.WriteLine();
                WriteArray(writer, item, indent + indentSize, indentSize, options, isRoot: false);
            }
            else
            {
                writer.Write(' ');
                WriteValue(writer, item, indent + 2, indentSize, options, isRoot: false);
            }

            first = false;
        }
    }

    private static void WriteKey(TextWriter writer, string key)
    {
        if (NeedsQuoting(key, isKey: true))
        {
            WriteQuotedString(writer, key);
        }
        else
        {
            writer.Write(key);
        }
    }

    private static void WriteString(TextWriter writer, string value, int indent, int indentSize, DscYamlWriterOptions options)
    {
        if (options.UseBlockScalarsForMultilineStrings && CanUseLiteralBlockScalar(value))
        {
            WriteLiteralBlockScalar(writer, value, indent);
            return;
        }

        if (NeedsQuoting(value, isKey: false))
        {
            WriteQuotedString(writer, value);
        }
        else
        {
            writer.Write(value);
        }
    }

    private static bool CanUseLiteralBlockScalar(string value)
    {
        if (!value.Contains('\n', StringComparison.Ordinal))
        {
            return false;
        }

        foreach (char c in value)
        {
            if (c == '\r' || (char.IsControl(c) && c != '\n' && c != '\t'))
            {
                return false;
            }
        }

        return true;
    }

    private static void WriteLiteralBlockScalar(TextWriter writer, string value, int contentIndent)
    {
        string chomp;
        string body;
        if (value.EndsWith("\n\n", StringComparison.Ordinal))
        {
            chomp = "+";
            body = value[..^1];
        }
        else if (value.EndsWith('\n'))
        {
            chomp = string.Empty;
            body = value[..^1];
        }
        else
        {
            chomp = "-";
            body = value;
        }

        string[] lines = body.Split('\n');
        bool firstNonEmptyStartsWithSpace = false;
        foreach (string line in lines)
        {
            if (line.Length > 0)
            {
                firstNonEmptyStartsWithSpace = line[0] == ' ';
                break;
            }
        }

        writer.Write('|');
        if (firstNonEmptyStartsWithSpace)
        {
            writer.Write('2');
        }

        writer.Write(chomp);
        foreach (string line in lines)
        {
            writer.WriteLine();
            if (line.Length > 0)
            {
                WriteIndent(writer, contentIndent);
                writer.Write(line);
            }
        }
    }

    private static bool NeedsQuoting(string value, bool isKey)
    {
        if (value.Length == 0)
        {
            return true;
        }

        if (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1]))
        {
            return true;
        }

        if (value is "null" or "Null" or "NULL" or "~"
            or "true" or "True" or "TRUE"
            or "false" or "False" or "FALSE"
            or "yes" or "Yes" or "YES"
            or "no" or "No" or "NO"
            or "on" or "On" or "ON"
            or "off" or "Off" or "OFF"
            or "---" or "...")
        {
            return true;
        }

        char first = value[0];
        if (first is '-' or '?' or ':' or ',' or '[' or ']' or '{' or '}' or '#' or '&' or '*' or '!' or '|' or '>' or '\'' or '"' or '%' or '@' or '`')
        {
            return true;
        }

        if (!isKey && LooksLikeNumber(value))
        {
            return true;
        }

        if (isKey && LooksLikeNumber(value))
        {
            return true;
        }

        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (char.IsControl(c))
            {
                return true;
            }

            if (c == ':' && (i + 1 == value.Length || value[i + 1] is ' ' or '\t'))
            {
                return true;
            }

            if (c == '#' && i > 0 && char.IsWhiteSpace(value[i - 1]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool LooksLikeNumber(string value)
    {
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) || value.StartsWith("0o", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
    }

    private static void WriteQuotedString(TextWriter writer, string value)
    {
        bool hasControl = false;
        foreach (char c in value)
        {
            if (char.IsControl(c) || c == '"')
            {
                hasControl = true;
                break;
            }
        }

        if (!hasControl && !value.Contains('\'', StringComparison.Ordinal))
        {
            writer.Write('\'');
            writer.Write(value);
            writer.Write('\'');
            return;
        }

        writer.Write('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': writer.Write("\\\""); break;
                case '\\': writer.Write("\\\\"); break;
                case '\b': writer.Write("\\b"); break;
                case '\f': writer.Write("\\f"); break;
                case '\n': writer.Write("\\n"); break;
                case '\r': writer.Write("\\r"); break;
                case '\t': writer.Write("\\t"); break;
                default:
                    if (char.IsControl(c))
                    {
                        writer.Write("\\u");
                        writer.Write(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        writer.Write(c);
                    }

                    break;
            }
        }

        writer.Write('"');
    }

    private static bool HasAnyProperties(JsonElement obj)
    {
        using JsonElement.ObjectEnumerator enumerator = obj.EnumerateObject();
        return enumerator.MoveNext();
    }

    private static void WriteIndent(TextWriter writer, int spaces)
    {
        for (int i = 0; i < spaces; i++)
        {
            writer.Write(' ');
        }
    }
}