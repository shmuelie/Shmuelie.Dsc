using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Shmuelie.Dsc.Yaml;

internal sealed class YamlParser
{
    private readonly string[] _lines;
    private readonly Dictionary<string, YamlNode> _anchors = new(StringComparer.Ordinal);
    private int _lineIndex;

    private YamlParser(string yaml)
    {
        if (yaml.Length > 0 && yaml[0] == '\uFEFF')
        {
            yaml = yaml[1..];
        }

        string normalized = yaml.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        _lines = normalized.Split('\n');
    }

    public static byte[] ParseToUtf8Json(string yaml)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        YamlParser parser = new(yaml);
        YamlNode root = parser.ParseDocument();

        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            WriteNode(writer, root);
        }

        return stream.ToArray();
    }

    private YamlNode ParseDocument()
    {
        SkipBlankAndCommentLines();
        if (_lineIndex < _lines.Length && IsDocumentStartMarker(_lines[_lineIndex]))
        {
            string rest = _lines[_lineIndex][3..].Trim();
            _lineIndex++;
            if (rest.Length > 0 && !rest.StartsWith('#'))
            {
                return ParseInlineValue(rest, _lineIndex, 4, parentIndent: -1);
            }

            SkipBlankAndCommentLines();
        }

        if (_lineIndex >= _lines.Length || IsDocumentEndMarker(_lines[_lineIndex]))
        {
            return YamlScalarNode.Null;
        }

        int indent = GetIndent(_lines[_lineIndex], _lineIndex + 1);
        YamlNode node = ParseBlockNode(indent);

        SkipBlankAndCommentLines();
        if (_lineIndex < _lines.Length && !IsDocumentEndMarker(_lines[_lineIndex]) && !IsDocumentStartMarker(_lines[_lineIndex]))
        {
            throw new DscYamlException("Unexpected trailing content in YAML document.", _lineIndex + 1, 1);
        }

        return node;
    }

    private YamlNode ParseBlockNode(int minIndent)
    {
        SkipBlankAndCommentLines();
        if (_lineIndex >= _lines.Length || IsDocumentEndMarker(_lines[_lineIndex]))
        {
            return YamlScalarNode.Null;
        }

        string line = _lines[_lineIndex];
        int indent = GetIndent(line, _lineIndex + 1);
        if (indent < minIndent)
        {
            return YamlScalarNode.Null;
        }

        string trimmed = line[indent..];
        if (IsSequenceEntry(trimmed))
        {
            return ParseBlockSequence(indent);
        }

        if (trimmed[0] is '{' or '[')
        {
            return ParseFlowFromCurrentLine(indent);
        }

        if (TryFindMappingColon(trimmed, out _))
        {
            return ParseBlockMapping(indent);
        }

        string content = trimmed;
        int lineNum = _lineIndex + 1;
        _lineIndex++;
        return ParseInlineValue(content, lineNum, indent + 1, indent);
    }

    private YamlSequenceNode ParseBlockSequence(int seqIndent)
    {
        List<YamlNode> items = [];

        while (_lineIndex < _lines.Length)
        {
            SkipBlankAndCommentLines();
            if (_lineIndex >= _lines.Length || IsDocumentEndMarker(_lines[_lineIndex]))
            {
                break;
            }

            string line = _lines[_lineIndex];
            int indent = GetIndent(line, _lineIndex + 1);
            if (indent < seqIndent)
            {
                break;
            }

            if (indent > seqIndent)
            {
                throw new DscYamlException($"Unexpected indentation ({indent} spaces; expected {seqIndent}).", _lineIndex + 1, indent + 1);
            }

            string trimmed = line[indent..];
            if (!IsSequenceEntry(trimmed))
            {
                break;
            }

            int lineNum = _lineIndex + 1;
            string afterDash = trimmed.Length > 1 ? trimmed[1..] : string.Empty;
            int spacesAfterDash = 0;
            while (spacesAfterDash < afterDash.Length && afterDash[spacesAfterDash] == ' ')
            {
                spacesAfterDash++;
            }

            string rest = afterDash[spacesAfterDash..];
            int contentColumn = indent + 1 + spacesAfterDash;
            _lineIndex++;

            if (rest.Length == 0 || rest[0] == '#')
            {
                SkipBlankAndCommentLines();
                if (_lineIndex >= _lines.Length || IsDocumentEndMarker(_lines[_lineIndex]))
                {
                    items.Add(YamlScalarNode.Null);
                }
                else
                {
                    int childIndent = GetIndent(_lines[_lineIndex], _lineIndex + 1);
                    items.Add(childIndent > seqIndent ? ParseBlockNode(childIndent) : YamlScalarNode.Null);
                }

                continue;
            }

            string? anchor = TryExtractLeadingAnchor(ref rest);
            if (rest.Length == 0 || rest[0] == '#')
            {
                YamlNode anchoredChild = ParseNestedAfterHeader(seqIndent);
                RegisterAnchor(anchor, anchoredChild);
                items.Add(anchoredChild);
                continue;
            }

            if (IsSequenceEntry(rest))
            {
                YamlNode nestedSeq = ParseInlineNestedSequence(rest, contentColumn, lineNum);
                RegisterAnchor(anchor, nestedSeq);
                items.Add(nestedSeq);
                continue;
            }

            if (rest[0] is '{' or '[')
            {
                YamlNode flow = ParseFlowValue(rest, lineNum, contentColumn + 1);
                RegisterAnchor(anchor, flow);
                items.Add(flow);
                continue;
            }

            if (TryFindMappingColon(rest, out _))
            {
                YamlMappingNode mapping = ParseBlockMappingWithFirstLine(contentColumn, rest, lineNum);
                RegisterAnchor(anchor, mapping);
                items.Add(mapping);
                continue;
            }

            YamlNode scalar = ParseInlineValue(rest, lineNum, contentColumn + 1, seqIndent);
            RegisterAnchor(anchor, scalar);
            items.Add(scalar);
        }

        return new YamlSequenceNode(items);
    }

    private YamlSequenceNode ParseInlineNestedSequence(string firstRest, int colIndent, int lineNum)
    {
        // Re-parse the current inline nested sequence starting at colIndent by temporarily synthesizing the entry
        List<YamlNode> items = [];
        string afterDash = firstRest.Length > 1 ? firstRest[1..] : string.Empty;
        int spaces = 0;
        while (spaces < afterDash.Length && afterDash[spaces] == ' ')
        {
            spaces++;
        }

        string rest = afterDash[spaces..];
        int innerCol = colIndent + 1 + spaces;

        if (rest.Length == 0 || rest[0] == '#')
        {
            items.Add(ParseNestedAfterHeader(colIndent));
        }
        else if (IsSequenceEntry(rest))
        {
            items.Add(ParseInlineNestedSequence(rest, innerCol, lineNum));
        }
        else if (TryFindMappingColon(rest, out _))
        {
            items.Add(ParseBlockMappingWithFirstLine(innerCol, rest, lineNum));
        }
        else
        {
            items.Add(ParseInlineValue(rest, lineNum, innerCol + 1, colIndent));
        }

        // Consume any subsequent entries aligned at colIndent
        SkipBlankAndCommentLines();
        if (_lineIndex < _lines.Length && !IsDocumentEndMarker(_lines[_lineIndex]))
        {
            int nextIndent = GetIndent(_lines[_lineIndex], _lineIndex + 1);
            if (nextIndent == colIndent && IsSequenceEntry(_lines[_lineIndex][nextIndent..]))
            {
                YamlSequenceNode tail = ParseBlockSequence(colIndent);
                items.AddRange(tail.Items);
            }
        }

        return new YamlSequenceNode(items);
    }

    private YamlMappingNode ParseBlockMapping(int mapIndent)
    {
        List<KeyValuePair<string, YamlNode>> entries = [];

        while (_lineIndex < _lines.Length)
        {
            SkipBlankAndCommentLines();
            if (_lineIndex >= _lines.Length || IsDocumentEndMarker(_lines[_lineIndex]))
            {
                break;
            }

            string line = _lines[_lineIndex];
            int indent = GetIndent(line, _lineIndex + 1);
            if (indent < mapIndent)
            {
                break;
            }

            if (indent > mapIndent)
            {
                throw new DscYamlException($"Unexpected indentation ({indent} spaces; expected {mapIndent}).", _lineIndex + 1, indent + 1);
            }

            string trimmed = line[indent..];
            if (IsSequenceEntry(trimmed))
            {
                break;
            }

            int lineNum = _lineIndex + 1;
            _lineIndex++;
            AddMappingEntry(entries, trimmed, mapIndent, lineNum);
        }

        return new YamlMappingNode(entries);
    }

    private YamlMappingNode ParseBlockMappingWithFirstLine(int mapIndent, string firstLineContent, int firstLineNum)
    {
        List<KeyValuePair<string, YamlNode>> entries = [];
        AddMappingEntry(entries, firstLineContent, mapIndent, firstLineNum);

        while (_lineIndex < _lines.Length)
        {
            SkipBlankAndCommentLines();
            if (_lineIndex >= _lines.Length || IsDocumentEndMarker(_lines[_lineIndex]))
            {
                break;
            }

            string line = _lines[_lineIndex];
            int indent = GetIndent(line, _lineIndex + 1);
            if (indent < mapIndent)
            {
                break;
            }

            if (indent > mapIndent)
            {
                throw new DscYamlException($"Unexpected indentation ({indent} spaces; expected {mapIndent}).", _lineIndex + 1, indent + 1);
            }

            string trimmed = line[indent..];
            if (IsSequenceEntry(trimmed))
            {
                break;
            }

            int lineNum = _lineIndex + 1;
            _lineIndex++;
            AddMappingEntry(entries, trimmed, mapIndent, lineNum);
        }

        return new YamlMappingNode(entries);
    }

    private void AddMappingEntry(List<KeyValuePair<string, YamlNode>> entries, string content, int mapIndent, int lineNum)
    {
        if (!TryFindMappingColon(content, out int colonIndex))
        {
            throw new DscYamlException($"Expected ':' in mapping entry '{content}'.", lineNum, mapIndent + 1);
        }

        string rawKey = content[..colonIndex].Trim();
        string key = ParseKeyScalar(rawKey, lineNum, mapIndent + 1);
        string rawValue = content[(colonIndex + 1)..].TrimStart();

        YamlNode value;
        if (rawValue.Length == 0 || rawValue[0] == '#')
        {
            value = ParseNestedAfterMappingKey(mapIndent);
        }
        else
        {
            string? anchor = TryExtractLeadingAnchor(ref rawValue);
            if (rawValue.Length == 0 || rawValue[0] == '#')
            {
                value = ParseNestedAfterMappingKey(mapIndent);
                RegisterAnchor(anchor, value);
            }
            else if (rawValue[0] is '{' or '[')
            {
                value = ParseFlowValue(rawValue, lineNum, mapIndent + colonIndex + 2);
                RegisterAnchor(anchor, value);
            }
            else
            {
                value = ParseInlineValue(rawValue, lineNum, mapIndent + colonIndex + 2, mapIndent);
                RegisterAnchor(anchor, value);
            }
        }

        if (string.Equals(key, "<<", StringComparison.Ordinal))
        {
            ApplyMergeKey(entries, value, lineNum, mapIndent + 1);
            return;
        }

        UpsertEntry(entries, key, value);
    }

    private static void ApplyMergeKey(List<KeyValuePair<string, YamlNode>> entries, YamlNode mergeValue, int lineNum, int col)
    {
        if (mergeValue is YamlMappingNode singleMap)
        {
            MergeFrom(entries, singleMap);
            return;
        }

        if (mergeValue is YamlSequenceNode seq)
        {
            foreach (YamlNode item in seq.Items)
            {
                if (item is not YamlMappingNode itemMap)
                {
                    throw new DscYamlException("YAML merge key '<<' sequence must contain only mappings.", lineNum, col);
                }

                MergeFrom(entries, itemMap);
            }

            return;
        }

        throw new DscYamlException("YAML merge key '<<' value must be a mapping or sequence of mappings.", lineNum, col);
    }

    private static void MergeFrom(List<KeyValuePair<string, YamlNode>> target, YamlMappingNode source)
    {
        HashSet<string> existing = new(target.Select(e => e.Key), StringComparer.Ordinal);
        foreach (KeyValuePair<string, YamlNode> kvp in source.Entries)
        {
            if (existing.Add(kvp.Key))
            {
                target.Add(kvp);
            }
        }
    }

    private static void UpsertEntry(List<KeyValuePair<string, YamlNode>> entries, string key, YamlNode value)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (string.Equals(entries[i].Key, key, StringComparison.Ordinal))
            {
                entries[i] = new KeyValuePair<string, YamlNode>(key, value);
                return;
            }
        }

        entries.Add(new KeyValuePair<string, YamlNode>(key, value));
    }

    private YamlNode ParseNestedAfterMappingKey(int mapIndent)
    {
        SkipBlankAndCommentLines();
        if (_lineIndex >= _lines.Length || IsDocumentEndMarker(_lines[_lineIndex]))
        {
            return YamlScalarNode.Null;
        }

        string nextLine = _lines[_lineIndex];
        int nextIndent = GetIndent(nextLine, _lineIndex + 1);
        if (nextIndent > mapIndent)
        {
            return ParseBlockNode(nextIndent);
        }

        if (nextIndent == mapIndent && IsSequenceEntry(nextLine[nextIndent..]))
        {
            return ParseBlockSequence(nextIndent);
        }

        return YamlScalarNode.Null;
    }

    private YamlNode ParseNestedAfterHeader(int parentIndent)
    {
        SkipBlankAndCommentLines();
        if (_lineIndex >= _lines.Length || IsDocumentEndMarker(_lines[_lineIndex]))
        {
            return YamlScalarNode.Null;
        }

        int nextIndent = GetIndent(_lines[_lineIndex], _lineIndex + 1);
        return nextIndent > parentIndent ? ParseBlockNode(nextIndent) : YamlScalarNode.Null;
    }

    private YamlNode ParseInlineValue(string raw, int lineNum, int col, int parentIndent)
    {
        string text = raw.TrimStart();
        string? anchor = TryExtractLeadingAnchor(ref text);
        string? explicitTag = TryExtractExplicitTag(ref text);

        if (text.Length == 0 || text[0] == '#')
        {
            YamlNode nested = ParseNestedAfterHeader(parentIndent);
            RegisterAnchor(anchor, nested);
            return nested;
        }

        if (text[0] == '*')
        {
            string aliasName = StripInlineComment(text[1..]).Trim();
            if (!_anchors.TryGetValue(aliasName, out YamlNode? target))
            {
                throw new DscYamlException($"Unknown YAML alias '*{aliasName}'.", lineNum, col);
            }

            return target;
        }

        if (text[0] is '|' or '>')
        {
            YamlScalarNode block = ParseBlockScalar(text, parentIndent, lineNum, col);
            RegisterAnchor(anchor, block);
            return block;
        }

        if (text[0] is '{' or '[')
        {
            YamlNode flow = ParseFlowValue(text, lineNum, col);
            RegisterAnchor(anchor, flow);
            return flow;
        }

        if (text[0] == '\'')
        {
            string value = ParseSingleQuotedScalar(text, lineNum, col, out string trailing);
            EnsureOnlyWhitespaceOrComment(trailing, lineNum, col);
            YamlScalarNode node = YamlScalarNode.String(value);
            RegisterAnchor(anchor, node);
            return node;
        }

        if (text[0] == '"')
        {
            string value = ParseDoubleQuotedScalar(text, lineNum, col, out string trailing);
            EnsureOnlyWhitespaceOrComment(trailing, lineNum, col);
            YamlScalarNode node = YamlScalarNode.String(value);
            RegisterAnchor(anchor, node);
            return node;
        }

        string plain = StripInlineComment(text).Trim();
        YamlScalarNode resolved = ResolvePlainScalar(plain, explicitTag, lineNum, col);
        RegisterAnchor(anchor, resolved);
        return resolved;
    }

    private YamlScalarNode ParseBlockScalar(string header, int parentIndent, int lineNum, int col)
    {
        bool folded = header[0] == '>';
        string indicators = StripInlineComment(header[1..]).Trim();
        ChompMode chomp = ChompMode.Clip;
        int explicitIndent = 0;

        foreach (char c in indicators)
        {
            if (c == '-')
            {
                chomp = ChompMode.Strip;
            }
            else if (c == '+')
            {
                chomp = ChompMode.Keep;
            }
            else if (c is >= '1' and <= '9')
            {
                explicitIndent = c - '0';
            }
            else
            {
                throw new DscYamlException($"Invalid block scalar header '{header}'.", lineNum, col);
            }
        }

        int blockIndent = explicitIndent > 0 ? Math.Max(0, parentIndent) + explicitIndent : -1;
        List<string> rawLines = [];

        while (_lineIndex < _lines.Length)
        {
            string current = _lines[_lineIndex];
            if (current.Length == 0 || IsAllSpaces(current))
            {
                rawLines.Add(current);
                _lineIndex++;
                continue;
            }

            int indent = GetIndent(current, _lineIndex + 1);
            if (blockIndent < 0)
            {
                if (indent <= parentIndent)
                {
                    break;
                }

                blockIndent = indent;
            }
            else if (indent < blockIndent)
            {
                break;
            }

            rawLines.Add(current);
            _lineIndex++;
        }

        if (blockIndent < 0)
        {
            blockIndent = Math.Max(0, parentIndent + 1);
        }

        // Trim trailing empty/space-only lines to track chomping
        int trailingBlankCount = 0;
        while (rawLines.Count > 0 && (rawLines[^1].Length == 0 || (IsAllSpaces(rawLines[^1]) && rawLines[^1].Length <= blockIndent)))
        {
            trailingBlankCount++;
            rawLines.RemoveAt(rawLines.Count - 1);
        }

        if (rawLines.Count == 0)
        {
            string emptyResult = chomp == ChompMode.Keep && trailingBlankCount > 0
                ? new string('\n', trailingBlankCount)
                : string.Empty;
            return YamlScalarNode.String(emptyResult);
        }

        List<string> contentLines = new(rawLines.Count);
        foreach (string rawLine in rawLines)
        {
            if (rawLine.Length <= blockIndent && IsAllSpaces(rawLine))
            {
                contentLines.Add(string.Empty);
            }
            else
            {
                contentLines.Add(rawLine[blockIndent..]);
            }
        }

        StringBuilder sb = new();
        if (!folded)
        {
            for (int i = 0; i < contentLines.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(contentLines[i]);
            }
        }
        else
        {
            for (int i = 0; i < contentLines.Count; i++)
            {
                string current = contentLines[i];
                if (i == 0)
                {
                    sb.Append(current);
                    continue;
                }

                string prev = contentLines[i - 1];
                bool currentMoreIndented = current.Length > 0 && current[0] is ' ' or '\t';
                bool prevMoreIndented = prev.Length > 0 && prev[0] is ' ' or '\t';

                if (current.Length == 0)
                {
                    sb.Append('\n');
                }
                else if (prev.Length == 0)
                {
                    sb.Append(current);
                }
                else if (currentMoreIndented || prevMoreIndented)
                {
                    sb.Append('\n');
                    sb.Append(current);
                }
                else
                {
                    sb.Append(' ');
                    sb.Append(current);
                }
            }
        }

        switch (chomp)
        {
            case ChompMode.Clip:
                sb.Append('\n');
                break;
            case ChompMode.Keep:
                sb.Append('\n');
                if (trailingBlankCount > 0)
                {
                    sb.Append('\n', trailingBlankCount);
                }
                break;
            case ChompMode.Strip:
                break;
        }

        return YamlScalarNode.String(sb.ToString());
    }

    private YamlNode ParseFlowFromCurrentLine(int indent)
    {
        int lineNum = _lineIndex + 1;
        string first = _lines[_lineIndex][indent..];
        _lineIndex++;
        return ParseFlowValue(first, lineNum, indent + 1);
    }

    private YamlNode ParseFlowValue(string firstFragment, int startLine, int startCol)
    {
        StringBuilder combined = new(firstFragment);
        while (!IsFlowBalanced(combined.ToString()))
        {
            if (_lineIndex >= _lines.Length)
            {
                throw new DscYamlException("Unterminated YAML flow collection.", startLine, startCol);
            }

            combined.Append('\n');
            combined.Append(_lines[_lineIndex]);
            _lineIndex++;
        }

        FlowReader reader = new(combined.ToString(), startLine, startCol, _anchors);
        YamlNode node = reader.ReadValue();
        reader.EnsureEnd();
        return node;
    }

    private static bool IsFlowBalanced(string text)
    {
        int depth = 0;
        bool inSingle = false;
        bool inDouble = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inSingle)
            {
                if (c == '\'')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\'')
                    {
                        i++;
                    }
                    else
                    {
                        inSingle = false;
                    }
                }

                continue;
            }

            if (inDouble)
            {
                if (c == '\\' && i + 1 < text.Length)
                {
                    i++;
                }
                else if (c == '"')
                {
                    inDouble = false;
                }

                continue;
            }

            if (c == '#')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    i++;
                }

                continue;
            }

            if (c == '\'')
            {
                inSingle = true;
            }
            else if (c == '"')
            {
                inDouble = true;
            }
            else if (c is '[' or '{')
            {
                depth++;
            }
            else if (c is ']' or '}')
            {
                depth--;
            }
        }

        return !inSingle && !inDouble && depth <= 0;
    }

    private static string ParseKeyScalar(string rawKey, int lineNum, int col)
    {
        if (rawKey.Length == 0)
        {
            return string.Empty;
        }

        if (rawKey[0] == '\'')
        {
            string val = ParseSingleQuotedScalar(rawKey, lineNum, col, out string trailing);
            if (!string.IsNullOrWhiteSpace(trailing))
            {
                throw new DscYamlException($"Unexpected characters after single-quoted key: '{trailing}'.", lineNum, col);
            }

            return val;
        }

        if (rawKey[0] == '"')
        {
            string val = ParseDoubleQuotedScalar(rawKey, lineNum, col, out string trailing);
            if (!string.IsNullOrWhiteSpace(trailing))
            {
                throw new DscYamlException($"Unexpected characters after double-quoted key: '{trailing}'.", lineNum, col);
            }

            return val;
        }

        return rawKey;
    }

    private static string ParseSingleQuotedScalar(string text, int lineNum, int col, out string trailing)
    {
        StringBuilder sb = new();
        for (int i = 1; i < text.Length; i++)
        {
            if (text[i] == '\'')
            {
                if (i + 1 < text.Length && text[i + 1] == '\'')
                {
                    sb.Append('\'');
                    i++;
                }
                else
                {
                    trailing = text[(i + 1)..];
                    return sb.ToString();
                }
            }
            else
            {
                sb.Append(text[i]);
            }
        }

        throw new DscYamlException("Unterminated single-quoted scalar.", lineNum, col);
    }

    internal static string ParseDoubleQuotedScalar(string text, int lineNum, int col, out string trailing)
    {
        StringBuilder sb = new();
        for (int i = 1; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                trailing = text[(i + 1)..];
                return sb.ToString();
            }

            if (c == '\\')
            {
                if (i + 1 >= text.Length)
                {
                    throw new DscYamlException("Unterminated escape sequence in double-quoted scalar.", lineNum, col + i);
                }

                char next = text[++i];
                switch (next)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case '0': sb.Append('\0'); break;
                    case 'a': sb.Append('\a'); break;
                    case 'b': sb.Append('\b'); break;
                    case 't':
                    case '\t': sb.Append('\t'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'v': sb.Append('\v'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'e': sb.Append('\u001B'); break;
                    case ' ': sb.Append(' '); break;
                    case 'x':
                        sb.Append((char)ParseHex(text, ref i, 2, lineNum, col));
                        break;
                    case 'u':
                        sb.Append((char)ParseHex(text, ref i, 4, lineNum, col));
                        break;
                    case 'U':
                        int cp = ParseHex(text, ref i, 8, lineNum, col);
                        sb.Append(char.ConvertFromUtf32(cp));
                        break;
                    default:
                        throw new DscYamlException($"Unsupported escape sequence '\\{next}' in double-quoted scalar.", lineNum, col + i);
                }
            }
            else
            {
                sb.Append(c);
            }
        }

        throw new DscYamlException("Unterminated double-quoted scalar.", lineNum, col);
    }

    private static int ParseHex(string text, ref int index, int count, int lineNum, int col)
    {
        if (index + count >= text.Length)
        {
            throw new DscYamlException("Incomplete Unicode/hex escape sequence.", lineNum, col + index);
        }

        ReadOnlySpan<char> hex = text.AsSpan(index + 1, count);
        if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int result))
        {
            throw new DscYamlException($"Invalid hex escape '{hex}'.", lineNum, col + index);
        }

        index += count;
        return result;
    }

    private static void EnsureOnlyWhitespaceOrComment(string trailing, int lineNum, int col)
    {
        string trimmed = trailing.TrimStart();
        if (trimmed.Length > 0 && trimmed[0] != '#')
        {
            throw new DscYamlException($"Unexpected trailing content '{trimmed}'.", lineNum, col);
        }
    }

    internal static YamlScalarNode ResolvePlainScalar(string value, string? explicitTag, int lineNum, int col)
    {
        if (string.Equals(explicitTag, "!!str", StringComparison.Ordinal))
        {
            return YamlScalarNode.String(value);
        }

        if (string.Equals(explicitTag, "!!null", StringComparison.Ordinal))
        {
            return YamlScalarNode.Null;
        }

        if (string.Equals(explicitTag, "!!bool", StringComparison.Ordinal))
        {
            return value switch
            {
                "true" or "True" or "TRUE" => YamlScalarNode.Boolean(true),
                "false" or "False" or "FALSE" => YamlScalarNode.Boolean(false),
                _ => throw new DscYamlException($"Invalid !!bool scalar '{value}'.", lineNum, col)
            };
        }

        if (string.Equals(explicitTag, "!!int", StringComparison.Ordinal))
        {
            if (TryParseYamlInteger(value, out long intVal, out ulong ulongVal, out bool isUnsigned))
            {
                return isUnsigned ? YamlScalarNode.UInt64(ulongVal) : YamlScalarNode.Int64(intVal);
            }

            throw new DscYamlException($"Invalid !!int scalar '{value}'.", lineNum, col);
        }

        if (string.Equals(explicitTag, "!!float", StringComparison.Ordinal))
        {
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double dbl) && double.IsFinite(dbl))
            {
                return YamlScalarNode.Float64(dbl);
            }

            throw new DscYamlException($"Invalid !!float scalar '{value}'.", lineNum, col);
        }

        if (value.Length == 0 || value is "null" or "Null" or "NULL" or "~")
        {
            return YamlScalarNode.Null;
        }

        if (value is "true" or "True" or "TRUE")
        {
            return YamlScalarNode.Boolean(true);
        }

        if (value is "false" or "False" or "FALSE")
        {
            return YamlScalarNode.Boolean(false);
        }

        if (TryParseYamlInteger(value, out long signed, out ulong unsigned, out bool useUnsigned))
        {
            return useUnsigned ? YamlScalarNode.UInt64(unsigned) : YamlScalarNode.Int64(signed);
        }

        if (IsYamlFloat(value) && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double floatVal) && double.IsFinite(floatVal))
        {
            return YamlScalarNode.Float64(floatVal);
        }

        return YamlScalarNode.String(value);
    }

    private static bool TryParseYamlInteger(string value, out long signed, out ulong unsigned, out bool useUnsigned)
    {
        signed = 0;
        unsigned = 0;
        useUnsigned = false;

        if (value.Length == 0)
        {
            return false;
        }

        if (value.StartsWith("0x", StringComparison.Ordinal) && value.Length > 2)
        {
            if (ulong.TryParse(value.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out unsigned))
            {
                if (unsigned <= long.MaxValue)
                {
                    signed = (long)unsigned;
                }
                else
                {
                    useUnsigned = true;
                }

                return true;
            }

            return false;
        }

        if (value.StartsWith("0o", StringComparison.Ordinal) && value.Length > 2)
        {
            try
            {
                unsigned = Convert.ToUInt64(value[2..], 8);
                if (unsigned <= long.MaxValue)
                {
                    signed = (long)unsigned;
                }
                else
                {
                    useUnsigned = true;
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        int start = value[0] is '+' or '-' ? 1 : 0;
        if (start >= value.Length)
        {
            return false;
        }

        for (int i = start; i < value.Length; i++)
        {
            if (value[i] is < '0' or > '9')
            {
                return false;
            }
        }

        if (long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out signed))
        {
            return true;
        }

        if (value[0] != '-' && ulong.TryParse(value.TrimStart('+'), NumberStyles.None, CultureInfo.InvariantCulture, out unsigned))
        {
            useUnsigned = true;
            return true;
        }

        return false;
    }

    private static bool IsYamlFloat(string value)
    {
        if (value.Length == 0)
        {
            return false;
        }

        int i = value[0] is '+' or '-' ? 1 : 0;
        if (i >= value.Length)
        {
            return false;
        }

        bool hasDigitsBeforeDot = false;
        bool hasDot = false;
        bool hasDigitsAfterDot = false;
        bool hasExp = false;

        while (i < value.Length && value[i] is >= '0' and <= '9')
        {
            hasDigitsBeforeDot = true;
            i++;
        }

        if (i < value.Length && value[i] == '.')
        {
            hasDot = true;
            i++;
            while (i < value.Length && value[i] is >= '0' and <= '9')
            {
                hasDigitsAfterDot = true;
                i++;
            }
        }

        if (!hasDigitsBeforeDot && !hasDigitsAfterDot)
        {
            return false;
        }

        if (i < value.Length && value[i] is 'e' or 'E')
        {
            hasExp = true;
            i++;
            if (i < value.Length && value[i] is '+' or '-')
            {
                i++;
            }

            bool hasExpDigits = false;
            while (i < value.Length && value[i] is >= '0' and <= '9')
            {
                hasExpDigits = true;
                i++;
            }

            if (!hasExpDigits)
            {
                return false;
            }
        }

        return i == value.Length && (hasDot || hasExp);
    }

    private static string? TryExtractLeadingAnchor(ref string text)
    {
        if (text.Length < 2 || text[0] != '&')
        {
            return null;
        }

        int end = 1;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not (',' or ']' or '}' or '[' or '{'))
        {
            end++;
        }

        if (end == 1)
        {
            return null;
        }

        string anchor = text[1..end];
        text = text[end..].TrimStart();
        return anchor;
    }

    private static string? TryExtractExplicitTag(ref string text)
    {
        if (text.Length < 3 || !text.StartsWith("!!", StringComparison.Ordinal))
        {
            return null;
        }

        int end = 2;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        string tag = text[..end];
        text = text[end..].TrimStart();
        return tag;
    }

    private void RegisterAnchor(string? anchor, YamlNode node)
    {
        if (!string.IsNullOrEmpty(anchor))
        {
            _anchors[anchor] = node;
        }
    }

    private static bool TryFindMappingColon(string text, out int colonIndex)
    {
        bool inSingle = false;
        bool inDouble = false;
        int flowDepth = 0;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inSingle)
            {
                if (c == '\'')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\'')
                    {
                        i++;
                    }
                    else
                    {
                        inSingle = false;
                    }
                }

                continue;
            }

            if (inDouble)
            {
                if (c == '\\' && i + 1 < text.Length)
                {
                    i++;
                }
                else if (c == '"')
                {
                    inDouble = false;
                }

                continue;
            }

            if (c == '#' && (i == 0 || char.IsWhiteSpace(text[i - 1])))
            {
                break;
            }

            if (c == '\'')
            {
                inSingle = true;
            }
            else if (c == '"')
            {
                inDouble = true;
            }
            else if (c is '[' or '{')
            {
                flowDepth++;
            }
            else if (c is ']' or '}')
            {
                flowDepth--;
            }
            else if (c == ':' && flowDepth == 0)
            {
                if (i + 1 == text.Length || text[i + 1] is ' ' or '\t')
                {
                    colonIndex = i;
                    return true;
                }
            }
        }

        colonIndex = -1;
        return false;
    }

    private static string StripInlineComment(string text)
    {
        bool inSingle = false;
        bool inDouble = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inSingle)
            {
                if (c == '\'')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\'')
                    {
                        i++;
                    }
                    else
                    {
                        inSingle = false;
                    }
                }

                continue;
            }

            if (inDouble)
            {
                if (c == '\\' && i + 1 < text.Length)
                {
                    i++;
                }
                else if (c == '"')
                {
                    inDouble = false;
                }

                continue;
            }

            if (c == '\'')
            {
                inSingle = true;
            }
            else if (c == '"')
            {
                inDouble = true;
            }
            else if (c == '#' && (i == 0 || char.IsWhiteSpace(text[i - 1])))
            {
                return text[..i];
            }
        }

        return text;
    }

    private void SkipBlankAndCommentLines()
    {
        while (_lineIndex < _lines.Length)
        {
            string line = _lines[_lineIndex];
            string trimmed = line.TrimStart(' ');
            if (trimmed.Length == 0 || trimmed[0] == '#')
            {
                _lineIndex++;
                continue;
            }

            break;
        }
    }

    private static int GetIndent(string line, int lineNum)
    {
        int count = 0;
        while (count < line.Length)
        {
            if (line[count] == ' ')
            {
                count++;
            }
            else if (line[count] == '\t')
            {
                throw new DscYamlException("Tab characters are not allowed for YAML indentation.", lineNum, count + 1);
            }
            else
            {
                break;
            }
        }

        return count;
    }

    private static bool IsAllSpaces(string s)
    {
        foreach (char c in s)
        {
            if (c != ' ')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSequenceEntry(string trimmed)
    {
        return trimmed.Length > 0 && trimmed[0] == '-' && (trimmed.Length == 1 || trimmed[1] is ' ' or '\t');
    }

    private static bool IsDocumentStartMarker(string line)
    {
        return line.StartsWith("---", StringComparison.Ordinal) && (line.Length == 3 || char.IsWhiteSpace(line[3]));
    }

    private static bool IsDocumentEndMarker(string line)
    {
        return line.StartsWith("...", StringComparison.Ordinal) && (line.Length == 3 || char.IsWhiteSpace(line[3]));
    }

    private static void WriteNode(Utf8JsonWriter writer, YamlNode node)
    {
        switch (node)
        {
            case YamlScalarNode scalar:
                scalar.WriteTo(writer);
                break;

            case YamlSequenceNode seq:
                writer.WriteStartArray();
                foreach (YamlNode item in seq.Items)
                {
                    WriteNode(writer, item);
                }

                writer.WriteEndArray();
                break;

            case YamlMappingNode map:
                writer.WriteStartObject();
                foreach (KeyValuePair<string, YamlNode> entry in map.Entries)
                {
                    writer.WritePropertyName(entry.Key);
                    WriteNode(writer, entry.Value);
                }

                writer.WriteEndObject();
                break;
        }
    }

    private enum ChompMode
    {
        Clip,
        Strip,
        Keep
    }

    internal abstract record YamlNode;

    internal sealed record YamlMappingNode(IReadOnlyList<KeyValuePair<string, YamlNode>> Entries) : YamlNode;

    internal sealed record YamlSequenceNode(IReadOnlyList<YamlNode> Items) : YamlNode;

    internal sealed record YamlScalarNode : YamlNode
    {
        private readonly ScalarKind _kind;
        private readonly string? _stringValue;
        private readonly bool _boolValue;
        private readonly long _int64Value;
        private readonly ulong _uint64Value;
        private readonly double _doubleValue;

        private YamlScalarNode(ScalarKind kind, string? s = null, bool b = false, long i = 0, ulong u = 0, double d = 0)
        {
            _kind = kind;
            _stringValue = s;
            _boolValue = b;
            _int64Value = i;
            _uint64Value = u;
            _doubleValue = d;
        }

        public static YamlScalarNode Null { get; } = new(ScalarKind.Null);

        public static YamlScalarNode String(string value) => new(ScalarKind.String, s: value);

        public static YamlScalarNode Boolean(bool value) => new(ScalarKind.Boolean, b: value);

        public static YamlScalarNode Int64(long value) => new(ScalarKind.Int64, i: value);

        public static YamlScalarNode UInt64(ulong value) => new(ScalarKind.UInt64, u: value);

        public static YamlScalarNode Float64(double value) => new(ScalarKind.Float64, d: value);

        public void WriteTo(Utf8JsonWriter writer)
        {
            switch (_kind)
            {
                case ScalarKind.Null:
                    writer.WriteNullValue();
                    break;
                case ScalarKind.String:
                    writer.WriteStringValue(_stringValue);
                    break;
                case ScalarKind.Boolean:
                    writer.WriteBooleanValue(_boolValue);
                    break;
                case ScalarKind.Int64:
                    writer.WriteNumberValue(_int64Value);
                    break;
                case ScalarKind.UInt64:
                    writer.WriteNumberValue(_uint64Value);
                    break;
                case ScalarKind.Float64:
                    writer.WriteNumberValue(_doubleValue);
                    break;
            }
        }

        private enum ScalarKind
        {
            Null,
            String,
            Boolean,
            Int64,
            UInt64,
            Float64
        }
    }

    private sealed class FlowReader
    {
        private readonly string _text;
        private readonly int _startLine;
        private readonly int _startCol;
        private readonly Dictionary<string, YamlNode> _anchors;
        private int _pos;

        public FlowReader(string text, int startLine, int startCol, Dictionary<string, YamlNode> anchors)
        {
            _text = text;
            _startLine = startLine;
            _startCol = startCol;
            _anchors = anchors;
        }

        public YamlNode ReadValue()
        {
            SkipWsAndComments();
            if (_pos >= _text.Length)
            {
                return YamlScalarNode.Null;
            }

            string? anchor = null;
            if (_text[_pos] == '&')
            {
                _pos++;
                int start = _pos;
                while (_pos < _text.Length && !char.IsWhiteSpace(_text[_pos]) && _text[_pos] is not (',' or ']' or '}' or '[' or '{'))
                {
                    _pos++;
                }

                anchor = _text[start.._pos];
                SkipWsAndComments();
            }

            YamlNode node;
            if (_pos >= _text.Length)
            {
                node = YamlScalarNode.Null;
            }
            else if (_text[_pos] == '[')
            {
                node = ReadFlowSequence();
            }
            else if (_text[_pos] == '{')
            {
                node = ReadFlowMapping();
            }
            else if (_text[_pos] == '*')
            {
                _pos++;
                int start = _pos;
                while (_pos < _text.Length && !char.IsWhiteSpace(_text[_pos]) && _text[_pos] is not (',' or ']' or '}'))
                {
                    _pos++;
                }

                string alias = _text[start.._pos];
                if (!_anchors.TryGetValue(alias, out YamlNode? resolved))
                {
                    throw new DscYamlException($"Unknown YAML alias '*{alias}'.", _startLine, _startCol + _pos);
                }

                node = resolved;
            }
            else if (_text[_pos] == '\'')
            {
                node = YamlScalarNode.String(ReadSingleQuoted());
            }
            else if (_text[_pos] == '"')
            {
                node = YamlScalarNode.String(ReadDoubleQuoted());
            }
            else
            {
                string? tag = null;
                if (_pos + 2 < _text.Length && _text[_pos] == '!' && _text[_pos + 1] == '!')
                {
                    int tagStart = _pos;
                    while (_pos < _text.Length && !char.IsWhiteSpace(_text[_pos]))
                    {
                        _pos++;
                    }

                    tag = _text[tagStart.._pos];
                    SkipWsAndComments();
                }

                string plain = ReadFlowPlainScalar(stopOnColon: false);
                node = ResolvePlainScalar(plain, tag, _startLine, _startCol + _pos);
            }

            if (!string.IsNullOrEmpty(anchor))
            {
                _anchors[anchor] = node;
            }

            return node;
        }

        public void EnsureEnd()
        {
            SkipWsAndComments();
            if (_pos < _text.Length)
            {
                throw new DscYamlException($"Unexpected trailing flow token '{_text[_pos]}'.", _startLine, _startCol + _pos);
            }
        }

        private YamlSequenceNode ReadFlowSequence()
        {
            _pos++; // skip '['
            List<YamlNode> items = [];

            while (true)
            {
                SkipWsAndComments();
                if (_pos >= _text.Length)
                {
                    throw new DscYamlException("Unterminated flow sequence '['.", _startLine, _startCol + _pos);
                }

                if (_text[_pos] == ']')
                {
                    _pos++;
                    return new YamlSequenceNode(items);
                }

                items.Add(ReadValue());
                SkipWsAndComments();
                if (_pos < _text.Length && _text[_pos] == ',')
                {
                    _pos++;
                    continue;
                }

                if (_pos < _text.Length && _text[_pos] == ']')
                {
                    _pos++;
                    return new YamlSequenceNode(items);
                }

                throw new DscYamlException("Expected ',' or ']' in flow sequence.", _startLine, _startCol + _pos);
            }
        }

        private YamlMappingNode ReadFlowMapping()
        {
            _pos++; // skip '{'
            List<KeyValuePair<string, YamlNode>> entries = [];

            while (true)
            {
                SkipWsAndComments();
                if (_pos >= _text.Length)
                {
                    throw new DscYamlException("Unterminated flow mapping '{'.", _startLine, _startCol + _pos);
                }

                if (_text[_pos] == '}')
                {
                    _pos++;
                    return new YamlMappingNode(entries);
                }

                string key;
                if (_text[_pos] == '\'')
                {
                    key = ReadSingleQuoted();
                }
                else if (_text[_pos] == '"')
                {
                    key = ReadDoubleQuoted();
                }
                else
                {
                    key = ReadFlowPlainScalar(stopOnColon: true);
                }

                SkipWsAndComments();
                if (_pos >= _text.Length || _text[_pos] != ':')
                {
                    throw new DscYamlException($"Expected ':' after flow mapping key '{key}'.", _startLine, _startCol + _pos);
                }

                _pos++; // skip ':'
                SkipWsAndComments();
                YamlNode val = (_pos < _text.Length && _text[_pos] is ',' or '}')
                    ? YamlScalarNode.Null
                    : ReadValue();

                if (string.Equals(key, "<<", StringComparison.Ordinal))
                {
                    ApplyMergeKey(entries, val, _startLine, _startCol + _pos);
                }
                else
                {
                    UpsertEntry(entries, key, val);
                }

                SkipWsAndComments();
                if (_pos < _text.Length && _text[_pos] == ',')
                {
                    _pos++;
                    continue;
                }

                if (_pos < _text.Length && _text[_pos] == '}')
                {
                    _pos++;
                    return new YamlMappingNode(entries);
                }

                throw new DscYamlException("Expected ',' or '}' in flow mapping.", _startLine, _startCol + _pos);
            }
        }

        private string ReadSingleQuoted()
        {
            int start = _pos;
            _pos++;
            StringBuilder sb = new();
            while (_pos < _text.Length)
            {
                if (_text[_pos] == '\'')
                {
                    if (_pos + 1 < _text.Length && _text[_pos + 1] == '\'')
                    {
                        sb.Append('\'');
                        _pos += 2;
                    }
                    else
                    {
                        _pos++;
                        return sb.ToString();
                    }
                }
                else
                {
                    sb.Append(_text[_pos++]);
                }
            }

            throw new DscYamlException("Unterminated single-quoted string in flow collection.", _startLine, _startCol + start);
        }

        private string ReadDoubleQuoted()
        {
            string slice = _text[_pos..];
            string value = ParseDoubleQuotedScalar(slice, _startLine, _startCol + _pos, out string trailing);
            _pos = _text.Length - trailing.Length;
            return value;
        }

        private string ReadFlowPlainScalar(bool stopOnColon)
        {
            int start = _pos;
            while (_pos < _text.Length)
            {
                char c = _text[_pos];
                if (c is ',' or ']' or '}' or '[' or '{')
                {
                    break;
                }

                if (stopOnColon && c == ':')
                {
                    break;
                }

                if (c == '#' && _pos > start && char.IsWhiteSpace(_text[_pos - 1]))
                {
                    break;
                }

                _pos++;
            }

            return _text[start.._pos].Trim();
        }

        private void SkipWsAndComments()
        {
            while (_pos < _text.Length)
            {
                char c = _text[_pos];
                if (char.IsWhiteSpace(c))
                {
                    _pos++;
                }
                else if (c == '#')
                {
                    while (_pos < _text.Length && _text[_pos] != '\n')
                    {
                        _pos++;
                    }
                }
                else
                {
                    break;
                }
            }
        }
    }
}