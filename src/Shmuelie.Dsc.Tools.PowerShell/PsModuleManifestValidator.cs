using System.Text;

namespace Shmuelie.Dsc.Tools.PowerShell;

internal static class PsModuleManifestValidator
{
    private static readonly string[] LocalModuleExtensions =
    [
        ".psm1",
        ".psd1",
        ".ps1",
        ".dll",
        ".cdxml",
        ".xaml",
    ];

    private static readonly string[] LocalAssemblyExtensions =
    [
        ".dll",
        ".exe",
    ];

    internal static bool IsManifestValidOnDisk(
        string manifestPath,
        SavePSResourceHandler.PsVersion? expectedDirectoryVersion)
    {
        if (!File.Exists(manifestPath))
        {
            return false;
        }

        string text;
        try
        {
            text = File.ReadAllText(manifestPath);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }

        if (!TryParseTopLevelHashtable(text, out Dictionary<string, ManifestValue> entries))
        {
            return false;
        }

        if (!entries.TryGetValue("ModuleVersion", out ManifestValue? moduleVersionValue)
            || moduleVersionValue.Strings.Count != 1
            || !SavePSResourceHandler.TryParsePsVersion(moduleVersionValue.Strings[0], out SavePSResourceHandler.PsVersion manifestVersion)
            || manifestVersion.IsPrerelease)
        {
            return false;
        }

        if (expectedDirectoryVersion is { } dirVer)
        {
            if (manifestVersion.Major != dirVer.Major
                || manifestVersion.Minor != dirVer.Minor
                || manifestVersion.Patch != dirVer.Patch
                || manifestVersion.Revision != dirVer.Revision)
            {
                return false;
            }
        }

        string? manifestDir = Path.GetDirectoryName(manifestPath);
        if (string.IsNullOrEmpty(manifestDir))
        {
            return false;
        }

        string manifestDirFull = Path.GetFullPath(manifestDir);
        string manifestDirPrefix = manifestDirFull.EndsWith(Path.DirectorySeparatorChar)
            ? manifestDirFull
            : manifestDirFull + Path.DirectorySeparatorChar;
        StringComparison pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        // Validate scalar RootModule / ModuleToProcess
        foreach (string key in (ReadOnlySpan<string>)["RootModule", "ModuleToProcess"])
        {
            if (!entries.TryGetValue(key, out ManifestValue? val) || val.Strings.Count == 0)
            {
                continue;
            }

            foreach (string rawPath in val.Strings)
            {
                if (string.IsNullOrWhiteSpace(rawPath))
                {
                    continue;
                }

                if (!ResolveLocalModuleFileExists(manifestDirFull, manifestDirPrefix, rawPath, allowImplicitModuleExtension: true, pathComparison))
                {
                    return false;
                }
            }
        }

        // Validate always-local list fields
        foreach (string key in (ReadOnlySpan<string>)["ScriptsToProcess", "TypesToProcess", "FormatsToProcess"])
        {
            if (!entries.TryGetValue(key, out ManifestValue? val) || val.Strings.Count == 0)
            {
                continue;
            }

            foreach (string rawPath in val.Strings)
            {
                if (string.IsNullOrWhiteSpace(rawPath))
                {
                    continue;
                }

                if (!ResolveLocalModuleFileExists(manifestDirFull, manifestDirPrefix, rawPath, allowImplicitModuleExtension: false, pathComparison))
                {
                    return false;
                }
            }
        }

        // Validate local file references in NestedModules
        if (entries.TryGetValue("NestedModules", out ManifestValue? nestedVal))
        {
            foreach (string rawPath in nestedVal.Strings)
            {
                if (!IsLocalFileReference(rawPath, LocalModuleExtensions))
                {
                    continue;
                }

                if (!ResolveLocalModuleFileExists(manifestDirFull, manifestDirPrefix, rawPath, allowImplicitModuleExtension: false, pathComparison))
                {
                    return false;
                }
            }
        }

        // Validate local file references in RequiredAssemblies
        if (entries.TryGetValue("RequiredAssemblies", out ManifestValue? assembliesVal))
        {
            foreach (string rawPath in assembliesVal.Strings)
            {
                if (!IsLocalFileReference(rawPath, LocalAssemblyExtensions))
                {
                    continue;
                }

                if (!ResolveLocalModuleFileExists(manifestDirFull, manifestDirPrefix, rawPath, allowImplicitModuleExtension: false, pathComparison))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsLocalFileReference(string value, string[] extensions)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string trimmed = value.Trim();
        if (trimmed.Contains(',', StringComparison.Ordinal))
        {
            return false;
        }

        if (trimmed.Contains('\\', StringComparison.Ordinal)
            || trimmed.Contains('/', StringComparison.Ordinal)
            || trimmed.StartsWith('.'))
        {
            return true;
        }

        foreach (string ext in extensions)
        {
            if (trimmed.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ResolveLocalModuleFileExists(
        string manifestDirFull,
        string manifestDirPrefix,
        string rawRelativePath,
        bool allowImplicitModuleExtension,
        StringComparison pathComparison)
    {
        string trimmed = rawRelativePath.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return true;
        }

        // Reject Windows drive-rooted or absolute paths on all platforms
        if (Path.IsPathRooted(trimmed)
            || (trimmed.Length >= 2 && char.IsAsciiLetter(trimmed[0]) && trimmed[1] == ':')
            || trimmed.StartsWith(@"\\", StringComparison.Ordinal)
            || trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }

        string normalizedRel = trimmed.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        if (TryCheckSinglePath(manifestDirFull, manifestDirPrefix, normalizedRel, pathComparison))
        {
            return true;
        }

        if (allowImplicitModuleExtension && string.IsNullOrEmpty(Path.GetExtension(normalizedRel)))
        {
            return TryCheckSinglePath(manifestDirFull, manifestDirPrefix, normalizedRel + ".psm1", pathComparison)
                || TryCheckSinglePath(manifestDirFull, manifestDirPrefix, normalizedRel + ".dll", pathComparison);
        }

        return false;
    }

    private static bool TryCheckSinglePath(
        string manifestDirFull,
        string manifestDirPrefix,
        string relativePath,
        StringComparison pathComparison)
    {
        string fullCandidate;
        try
        {
            fullCandidate = Path.GetFullPath(Path.Combine(manifestDirFull, relativePath));
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (PathTooLongException)
        {
            return false;
        }

        if (!fullCandidate.StartsWith(manifestDirPrefix, pathComparison))
        {
            return false;
        }

        return File.Exists(fullCandidate);
    }

    internal static bool TryParseTopLevelHashtable(string text, out Dictionary<string, ManifestValue> entries)
    {
        entries = new Dictionary<string, ManifestValue>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        Lexer lexer = new(text);
        lexer.SkipWhitespaceAndComments();
        if (!lexer.TryConsume("@{"))
        {
            return false;
        }

        while (true)
        {
            lexer.SkipWhitespaceAndComments();
            if (lexer.IsAtEnd)
            {
                return false;
            }

            if (lexer.Peek() == '}')
            {
                lexer.Advance();
                return true;
            }

            if (lexer.Peek() == ';')
            {
                lexer.Advance();
                continue;
            }

            if (!lexer.TryReadKey(out string key))
            {
                return false;
            }

            lexer.SkipWhitespaceAndComments();
            if (!lexer.TryConsumeChar('='))
            {
                return false;
            }

            if (!lexer.TryReadValue(out ManifestValue? value))
            {
                return false;
            }

            entries[key] = value;
        }
    }

    internal sealed record ManifestValue(List<string> Strings);

    private ref struct Lexer(string text)
    {
        private readonly string _text = text;
        private int _pos;

        public readonly bool IsAtEnd => _pos >= _text.Length;

        public readonly char Peek(int offset = 0) =>
            _pos + offset < _text.Length ? _text[_pos + offset] : '\0';

        public void Advance(int count = 1) => _pos += count;

        public bool TryConsume(string literal)
        {
            if (_pos + literal.Length > _text.Length)
            {
                return false;
            }

            if (!_text.AsSpan(_pos, literal.Length).Equals(literal.AsSpan(), StringComparison.Ordinal))
            {
                return false;
            }

            _pos += literal.Length;
            return true;
        }

        public bool TryConsumeChar(char ch)
        {
            if (IsAtEnd || _text[_pos] != ch)
            {
                return false;
            }

            _pos++;
            return true;
        }

        public void SkipWhitespaceAndComments()
        {
            while (!IsAtEnd)
            {
                char c = _text[_pos];
                if (char.IsWhiteSpace(c))
                {
                    _pos++;
                    continue;
                }

                if (c == '<' && Peek(1) == '#')
                {
                    _pos += 2;
                    while (!IsAtEnd && !(_text[_pos] == '#' && Peek(1) == '>'))
                    {
                        _pos++;
                    }

                    if (!IsAtEnd)
                    {
                        _pos += 2;
                    }

                    continue;
                }

                if (c == '#')
                {
                    while (!IsAtEnd && _text[_pos] != '\n')
                    {
                        _pos++;
                    }

                    continue;
                }

                break;
            }
        }

        public void SkipHorizontalWhitespaceAndBlockComments()
        {
            while (!IsAtEnd)
            {
                char c = _text[_pos];
                if (c is ' ' or '\t')
                {
                    _pos++;
                    continue;
                }

                if (c == '<' && Peek(1) == '#')
                {
                    _pos += 2;
                    while (!IsAtEnd && !(_text[_pos] == '#' && Peek(1) == '>'))
                    {
                        _pos++;
                    }

                    if (!IsAtEnd)
                    {
                        _pos += 2;
                    }

                    continue;
                }

                break;
            }
        }

        public bool TryReadKey(out string key)
        {
            key = string.Empty;
            if (IsAtEnd)
            {
                return false;
            }

            char c = _text[_pos];
            if (c is '\'' or '"')
            {
                return TryReadString(out key);
            }

            int start = _pos;
            while (!IsAtEnd && (char.IsLetterOrDigit(_text[_pos]) || _text[_pos] is '_' or '-'))
            {
                _pos++;
            }

            if (_pos == start)
            {
                return false;
            }

            key = _text[start.._pos];
            return true;
        }

        public bool TryReadValue(out ManifestValue value)
        {
            List<string> strings = [];
            value = new ManifestValue(strings);

            SkipWhitespaceAndComments();
            if (IsAtEnd)
            {
                return false;
            }

            if (!TryReadSingleExpression(strings))
            {
                return false;
            }

            // Support bare comma-separated lists like: ScriptsToProcess = 'a.ps1', 'b.ps1'
            while (true)
            {
                SkipHorizontalWhitespaceAndBlockComments();
                if (IsAtEnd || _text[_pos] != ',')
                {
                    break;
                }

                _pos++;
                SkipWhitespaceAndComments();
                if (!TryReadSingleExpression(strings))
                {
                    return false;
                }
            }

            return true;
        }

        private bool TryReadSingleExpression(List<string> targetStrings)
        {
            SkipWhitespaceAndComments();
            if (IsAtEnd)
            {
                return false;
            }

            char c = _text[_pos];
            if (c == '@')
            {
                char next = Peek(1);
                if (next == '(')
                {
                    _pos += 2;
                    return TryReadArrayBody(targetStrings);
                }

                if (next == '{')
                {
                    _pos += 2;
                    return SkipBalancedBlock('{', '}');
                }

                if (next is '\'' or '"')
                {
                    return TryReadHereString(out _);
                }
            }

            if (c is '\'' or '"')
            {
                if (!TryReadString(out string s))
                {
                    return false;
                }

                targetStrings.Add(s);
                return true;
            }

            if (c == '(')
            {
                _pos++;
                return SkipBalancedBlock('(', ')');
            }

            // Bare token such as $true, $false, $null, 1.0, [version]'1.0'
            int start = _pos;
            while (!IsAtEnd && _text[_pos] is not '\r' and not '\n' and not ';' and not '}' and not ')' and not ',' and not '#')
            {
                if (_text[_pos] is '\'' or '"')
                {
                    if (!TryReadString(out string s))
                    {
                        return false;
                    }

                    targetStrings.Add(s);
                    continue;
                }

                _pos++;
            }

            return _pos > start;
        }

        private bool TryReadArrayBody(List<string> targetStrings)
        {
            while (true)
            {
                SkipWhitespaceAndComments();
                if (IsAtEnd)
                {
                    return false;
                }

                char c = _text[_pos];
                if (c == ')')
                {
                    _pos++;
                    return true;
                }

                if (c is ',' or ';')
                {
                    _pos++;
                    continue;
                }

                if (c == '@' && Peek(1) == '{')
                {
                    // ModuleSpecification hashtable entry inside NestedModules/RequiredModules — skip without adding as local file path
                    _pos += 2;
                    if (!SkipBalancedBlock('{', '}'))
                    {
                        return false;
                    }

                    continue;
                }

                if (!TryReadSingleExpression(targetStrings))
                {
                    return false;
                }
            }
        }

        private bool SkipBalancedBlock(char openChar, char closeChar)
        {
            int depth = 1;
            while (!IsAtEnd && depth > 0)
            {
                SkipWhitespaceAndComments();
                if (IsAtEnd)
                {
                    return false;
                }

                char c = _text[_pos];
                if (c is '\'' or '"')
                {
                    if (!TryReadString(out _))
                    {
                        return false;
                    }

                    continue;
                }

                if (c == '@' && Peek(1) is '\'' or '"')
                {
                    if (!TryReadHereString(out _))
                    {
                        return false;
                    }

                    continue;
                }

                if (c == openChar)
                {
                    depth++;
                }
                else if (c == closeChar)
                {
                    depth--;
                }

                _pos++;
            }

            return depth == 0;
        }

        private bool TryReadString(out string result)
        {
            result = string.Empty;
            char quote = _text[_pos++];
            StringBuilder sb = new();
            while (!IsAtEnd)
            {
                char c = _text[_pos++];
                if (quote == '\'' && c == '\'')
                {
                    if (!IsAtEnd && _text[_pos] == '\'')
                    {
                        sb.Append('\'');
                        _pos++;
                        continue;
                    }

                    result = sb.ToString();
                    return true;
                }

                if (quote == '"')
                {
                    if (c == '`' && !IsAtEnd)
                    {
                        sb.Append(_text[_pos++]);
                        continue;
                    }

                    if (c == '"')
                    {
                        if (!IsAtEnd && _text[_pos] == '"')
                        {
                            sb.Append('"');
                            _pos++;
                            continue;
                        }

                        result = sb.ToString();
                        return true;
                    }
                }

                sb.Append(c);
            }

            return false;
        }

        private bool TryReadHereString(out string result)
        {
            result = string.Empty;
            char quote = _text[_pos + 1];
            _pos += 2;
            while (!IsAtEnd && _text[_pos] != '\n')
            {
                _pos++;
            }

            if (IsAtEnd)
            {
                return false;
            }

            _pos++;
            string terminator = quote == '\'' ? "'@" : "\"@";
            while (!IsAtEnd)
            {
                if (_text[_pos] == terminator[0] && Peek(1) == '@')
                {
                    _pos += 2;
                    return true;
                }

                while (!IsAtEnd && _text[_pos] != '\n')
                {
                    _pos++;
                }

                if (!IsAtEnd)
                {
                    _pos++;
                }
            }

            return false;
        }
    }
}