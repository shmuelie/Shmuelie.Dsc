using System.Text;

namespace Shmuelie.Dsc.ResourceGen.Schema;

/// <summary>
/// Provides deterministic C# namespace, type, property, and enum-member naming helpers.
/// </summary>
internal static class NamingHelper
{
    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "record", "ref", "return", "sbyte",
        "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
        "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe",
        "ushort", "using", "virtual", "void", "volatile", "while"
    };

    private static readonly Dictionary<string, string> WellKnownPropertyNames = new(StringComparer.Ordinal)
    {
        ["$id"] = "SchemaId",
        ["$schema"] = "Schema",
        ["_exist"] = "Exist",
        ["_inDesiredState"] = "InDesiredState",
        ["_metadata"] = "ResourceMetadata",
        ["_name"] = "InstanceName",
        ["_purge"] = "Purge",
        ["_rebootRequested"] = "RebootRequested",
        ["_restartRequired"] = "RestartRequired"
    };

    /// <summary>
    /// Extracts the default sub-folder/sub-namespace segment and base class name from a canonical DSC resource type.
    /// </summary>
    internal static (string AreaSegment, string BaseName) ParseResourceType(string resourceType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);

        int slashIndex = resourceType.IndexOf('/');
        string ownerPart = slashIndex >= 0 ? resourceType[..slashIndex] : string.Empty;
        string namePart = slashIndex >= 0 ? resourceType[(slashIndex + 1)..] : resourceType;

        string baseName = ToPascalCase(namePart, fallback: "DscItem");
        if (string.IsNullOrWhiteSpace(ownerPart))
        {
            return ("Resources", baseName);
        }

        string[] segments = ownerPart.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string selectedSegment;
        if (segments.Length == 1)
        {
            selectedSegment = segments[0];
        }
        else if (string.Equals(segments[0], "Microsoft", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segments[0], "DSC", StringComparison.OrdinalIgnoreCase))
        {
            if (segments.Length >= 3 && string.Equals(segments[1], "DSC", StringComparison.OrdinalIgnoreCase))
            {
                selectedSegment = string.Join(string.Empty, segments.Skip(2).Select(s => ToPascalCase(s, "Dsc")));
            }
            else if (segments.Length >= 3 && string.Equals(segments[^1], "DSC", StringComparison.OrdinalIgnoreCase))
            {
                selectedSegment = ToPascalCase(segments[1], "Dsc");
            }
            else
            {
                selectedSegment = string.Join(string.Empty, segments.Skip(1).Select(s => ToPascalCase(s, "Dsc")));
            }
        }
        else
        {
            selectedSegment = string.Join(string.Empty, segments.Select(s => ToPascalCase(s, "Dsc")));
        }

        string area = ToIdentifier(selectedSegment, fallback: "Resources");
        return (area, baseName);
    }

    /// <summary>
    /// Converts a JSON property name to a valid PascalCase C# property identifier.
    /// </summary>
    internal static string ToPropertyName(string jsonName)
    {
        if (WellKnownPropertyNames.TryGetValue(jsonName, out string? mapped))
        {
            return mapped;
        }

        return ToPascalCase(jsonName, fallback: "Value");
    }

    /// <summary>
    /// Converts an arbitrary schema token or identifier into PascalCase without C# keyword collisions.
    /// </summary>
    internal static string ToPascalCase(string raw, string fallback = "Value")
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        StringBuilder builder = new(raw.Length);
        bool capitalizeNext = true;

        foreach (char ch in raw)
        {
            if (!char.IsLetterOrDigit(ch))
            {
                capitalizeNext = true;
                continue;
            }

            if (capitalizeNext)
            {
                builder.Append(char.ToUpperInvariant(ch));
                capitalizeNext = false;
            }
            else
            {
                builder.Append(ch);
            }
        }

        if (builder.Length == 0)
        {
            return fallback;
        }

        return ToIdentifier(builder.ToString(), fallback);
    }

    /// <summary>
    /// Ensures a string is a valid non-keyword C# identifier, prefixing <c>Value</c> if it begins with a digit.
    /// </summary>
    internal static string ToIdentifier(string candidate, string fallback = "Value")
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return fallback;
        }

        StringBuilder clean = new(candidate.Length);
        foreach (char ch in candidate)
        {
            if (char.IsLetterOrDigit(ch) || ch == '_')
            {
                clean.Append(ch);
            }
        }

        if (clean.Length == 0)
        {
            return fallback;
        }

        if (char.IsDigit(clean[0]))
        {
            clean.Insert(0, "Value");
        }

        string result = clean.ToString();
        return CSharpKeywords.Contains(result) ? $"@{result}" : result;
    }

    /// <summary>
    /// Ensures a valid non-keyword C# parameter or local variable name in camelCase.
    /// </summary>
    internal static string ToCamelCaseIdentifier(string candidate, string fallback = "value")
    {
        string pascal = ToPascalCase(candidate, fallback);
        if (pascal.StartsWith('@'))
        {
            pascal = pascal[1..];
        }

        if (pascal.Length == 0)
        {
            return fallback;
        }

        string camel = char.ToLowerInvariant(pascal[0]) + pascal[1..];
        return CSharpKeywords.Contains(camel) ? $"@{camel}" : camel;
    }

    /// <summary>
    /// Allocates a unique identifier by appending a numeric suffix when <paramref name="candidate"/> is already present in <paramref name="usedNames"/>.
    /// </summary>
    internal static string AllocateUniqueName(string candidate, ISet<string> usedNames)
    {
        if (usedNames.Add(candidate))
        {
            return candidate;
        }

        int suffix = 2;
        while (true)
        {
            string next = $"{candidate}{suffix}";
            if (usedNames.Add(next))
            {
                return next;
            }

            suffix++;
        }
    }

    /// <summary>
    /// Formats XML documentation summary text safely.
    /// </summary>
    internal static string EscapeXmlText(string text)
    {
        return text
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
    }
}
