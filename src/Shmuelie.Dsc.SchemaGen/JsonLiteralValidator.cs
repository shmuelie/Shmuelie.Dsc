namespace Shmuelie.Dsc.SchemaGen;

/// <summary>
/// Minimal, zero-dependency RFC 8259 JSON value validator for validating <c>DefaultJson</c> literals at compile time on <c>netstandard2.0</c>.
/// </summary>
internal static class JsonLiteralValidator
{
    public static bool TryValidate(string json, out string? error)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "JSON literal must not be empty.";
            return false;
        }

        int pos = 0;
        SkipWhitespace(json, ref pos);
        if (!TryParseValue(json, ref pos, 0, out error))
        {
            return false;
        }

        SkipWhitespace(json, ref pos);
        if (pos != json.Length)
        {
            error = $"Unexpected trailing character '{json[pos]}' at index {pos}.";
            return false;
        }

        error = null;
        return true;
    }

    private static bool TryParseValue(string s, ref int pos, int depth, out string? error)
    {
        if (depth > 32)
        {
            error = "JSON nesting depth exceeded.";
            return false;
        }

        SkipWhitespace(s, ref pos);
        if (pos >= s.Length)
        {
            error = "Unexpected end of JSON input.";
            return false;
        }

        char c = s[pos];
        if (c == '"')
        {
            return TryParseString(s, ref pos, out error);
        }

        if (c == '{')
        {
            return TryParseObject(s, ref pos, depth + 1, out error);
        }

        if (c == '[')
        {
            return TryParseArray(s, ref pos, depth + 1, out error);
        }

        if (c == 't')
        {
            return TryParseKeyword(s, ref pos, "true", out error);
        }

        if (c == 'f')
        {
            return TryParseKeyword(s, ref pos, "false", out error);
        }

        if (c == 'n')
        {
            return TryParseKeyword(s, ref pos, "null", out error);
        }

        if (c == '-' || (c >= '0' && c <= '9'))
        {
            return TryParseNumber(s, ref pos, out error);
        }

        error = $"Unexpected token '{c}' at index {pos}.";
        return false;
    }

    private static bool TryParseKeyword(string s, ref int pos, string keyword, out string? error)
    {
        if (pos + keyword.Length <= s.Length && string.CompareOrdinal(s, pos, keyword, 0, keyword.Length) == 0)
        {
            pos += keyword.Length;
            error = null;
            return true;
        }

        error = $"Expected '{keyword}' at index {pos}.";
        return false;
    }

    private static bool TryParseString(string s, ref int pos, out string? error)
    {
        pos++; // opening quote
        while (pos < s.Length)
        {
            char c = s[pos++];
            if (c == '"')
            {
                error = null;
                return true;
            }

            if (c < 0x20)
            {
                error = "Unescaped control character in JSON string.";
                return false;
            }

            if (c == '\\')
            {
                if (pos >= s.Length)
                {
                    error = "Unterminated escape sequence in JSON string.";
                    return false;
                }

                char esc = s[pos++];
                if (esc is '"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't')
                {
                    continue;
                }

                if (esc == 'u')
                {
                    if (pos + 4 > s.Length)
                    {
                        error = "Truncated \\uXXXX escape in JSON string.";
                        return false;
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        char hex = s[pos++];
                        bool isHex = (hex >= '0' && hex <= '9') || (hex >= 'a' && hex <= 'f') || (hex >= 'A' && hex <= 'F');
                        if (!isHex)
                        {
                            error = "Invalid hex digit in \\uXXXX escape.";
                            return false;
                        }
                    }

                    continue;
                }

                error = $"Invalid escape '\\{esc}' in JSON string.";
                return false;
            }
        }

        error = "Unterminated JSON string.";
        return false;
    }

    private static bool TryParseNumber(string s, ref int pos, out string? error)
    {
        if (s[pos] == '-')
        {
            pos++;
            if (pos >= s.Length)
            {
                error = "Incomplete negative number.";
                return false;
            }
        }

        if (s[pos] == '0')
        {
            pos++;
        }
        else if (s[pos] >= '1' && s[pos] <= '9')
        {
            while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9')
            {
                pos++;
            }
        }
        else
        {
            error = $"Invalid number at index {pos}.";
            return false;
        }

        if (pos < s.Length && s[pos] == '.')
        {
            pos++;
            if (pos >= s.Length || s[pos] < '0' || s[pos] > '9')
            {
                error = "Expected digit after decimal point.";
                return false;
            }

            while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9')
            {
                pos++;
            }
        }

        if (pos < s.Length && (s[pos] == 'e' || s[pos] == 'E'))
        {
            pos++;
            if (pos < s.Length && (s[pos] == '+' || s[pos] == '-'))
            {
                pos++;
            }

            if (pos >= s.Length || s[pos] < '0' || s[pos] > '9')
            {
                error = "Expected digit in exponent.";
                return false;
            }

            while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9')
            {
                pos++;
            }
        }

        error = null;
        return true;
    }

    private static bool TryParseArray(string s, ref int pos, int depth, out string? error)
    {
        pos++; // '['
        SkipWhitespace(s, ref pos);
        if (pos < s.Length && s[pos] == ']')
        {
            pos++;
            error = null;
            return true;
        }

        while (true)
        {
            if (!TryParseValue(s, ref pos, depth, out error))
            {
                return false;
            }

            SkipWhitespace(s, ref pos);
            if (pos >= s.Length)
            {
                error = "Unterminated JSON array.";
                return false;
            }

            if (s[pos] == ']')
            {
                pos++;
                error = null;
                return true;
            }

            if (s[pos] != ',')
            {
                error = $"Expected ',' or ']' in JSON array at index {pos}.";
                return false;
            }

            pos++;
        }
    }

    private static bool TryParseObject(string s, ref int pos, int depth, out string? error)
    {
        pos++; // '{'
        SkipWhitespace(s, ref pos);
        if (pos < s.Length && s[pos] == '}')
        {
            pos++;
            error = null;
            return true;
        }

        while (true)
        {
            SkipWhitespace(s, ref pos);
            if (pos >= s.Length || s[pos] != '"')
            {
                error = $"Expected property name string in JSON object at index {pos}.";
                return false;
            }

            if (!TryParseString(s, ref pos, out error))
            {
                return false;
            }

            SkipWhitespace(s, ref pos);
            if (pos >= s.Length || s[pos] != ':')
            {
                error = $"Expected ':' after property name at index {pos}.";
                return false;
            }

            pos++;
            if (!TryParseValue(s, ref pos, depth, out error))
            {
                return false;
            }

            SkipWhitespace(s, ref pos);
            if (pos >= s.Length)
            {
                error = "Unterminated JSON object.";
                return false;
            }

            if (s[pos] == '}')
            {
                pos++;
                error = null;
                return true;
            }

            if (s[pos] != ',')
            {
                error = $"Expected ',' or '}}' in JSON object at index {pos}.";
                return false;
            }

            pos++;
        }
    }

    private static void SkipWhitespace(string s, ref int pos)
    {
        while (pos < s.Length && s[pos] is ' ' or '\t' or '\r' or '\n')
        {
            pos++;
        }
    }
}