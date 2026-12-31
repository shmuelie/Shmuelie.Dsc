using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.PowerShell;

internal sealed record PSResourceRepositoryEntry(
    string Name,
    string Url,
    string ApiVersion,
    int Priority,
    bool Trusted,
    string CredentialProvider);

internal sealed record PSResourceRepositoryBatchChange(
    string Name,
    PSResourceRepositoryEntry? Entry,
    bool ReplaceCleanly);

internal sealed class PSResourceRepositoryStore(string storeFilePath)
{
    public string StoreFilePath { get; } = storeFilePath;

    internal int ReadCount { get; private set; }

    internal int WriteCount { get; private set; }

    public static string GetDefaultStorePath()
    {
        if (OperatingSystem.IsWindows())
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "PSResourceGet", "PSResourceRepository.xml");
        }

        string? xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        string configRoot = !string.IsNullOrWhiteSpace(xdg)
            ? xdg
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        return Path.Combine(configRoot, "powershell", "PSResourceGet", "PSResourceRepository.xml");
    }

    public static string NormalizeCredentialProvider(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || string.Equals(value.Trim(), "None", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        return value.Trim();
    }

    public static string NormalizeUriForComparison(string? uri)
    {
        if (TryNormalizeUriForComparison(uri, out string normalized, out _))
        {
            return normalized;
        }

        return string.IsNullOrWhiteSpace(uri) ? string.Empty : uri.Trim().TrimEnd('/');
    }

    public static bool AreUrisEquivalent(string? left, string? right)
    {
        bool leftParsed = TryNormalizeUriForComparison(left, out string leftNorm, out bool leftIsFile);
        bool rightParsed = TryNormalizeUriForComparison(right, out string rightNorm, out bool rightIsFile);

        if (leftParsed && rightParsed)
        {
            StringComparison comparison = leftIsFile && rightIsFile
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            return string.Equals(leftNorm, rightNorm, comparison);
        }

        return string.Equals(
            NormalizeUriForComparison(left),
            NormalizeUriForComparison(right),
            StringComparison.Ordinal);
    }

    public static bool TryNormalizeUriForComparison(string? uri, out string normalized, out bool isFileUri)
    {
        normalized = string.Empty;
        isFileUri = false;

        if (string.IsNullOrWhiteSpace(uri))
        {
            return false;
        }

        string trimmed = uri.Trim();
        foreach (char c in trimmed)
        {
            if (char.IsControl(c))
            {
                return false;
            }
        }

        // 1. Windows drive-letter absolute path (e.g. C:\Modules or c:/Modules)
        if (trimmed.Length >= 2 && char.IsAsciiLetter(trimmed[0]) && trimmed[1] == ':')
        {
            if (trimmed.Length < 3 || (trimmed[2] != '\\' && trimmed[2] != '/'))
            {
                // Drive-relative path like "C:foo" or bare "C:" is not an absolute repository URI/path.
                return false;
            }

            char drive = char.ToUpperInvariant(trimmed[0]);
            string rest = trimmed[2..].Replace('\\', '/');
            string candidate = $"file:///{drive}:{rest}";
            return TryNormalizeParsedFileUri(candidate, out normalized, out isFileUri);
        }

        // 2. Windows UNC path (e.g. \\server\share\repo)
        if (trimmed.StartsWith(@"\\", StringComparison.Ordinal))
        {
            string withoutPrefix = trimmed[2..].Replace('\\', '/');
            if (withoutPrefix.StartsWith('/'))
            {
                return false;
            }

            string[] segments = withoutPrefix.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length < 2)
            {
                // UNC path must include at least host and share name.
                return false;
            }

            string candidate = $"file://{withoutPrefix}";
            return TryNormalizeParsedFileUri(candidate, out normalized, out isFileUri);
        }

        // 3. POSIX absolute path (e.g. /opt/modules)
        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            string candidate = $"file://{trimmed}";
            return TryNormalizeParsedFileUri(candidate, out normalized, out isFileUri);
        }

        // 4. Explicit absolute URI
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? parsed))
        {
            return false;
        }

        if (string.Equals(parsed.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase))
        {
            return TryNormalizeFileUriObject(parsed, out normalized, out isFileUri);
        }

        // Require scheme://host form for network URIs (rejects ambiguous opaque strings like "foo:bar")
        if (!trimmed.Contains("://", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(parsed.Host))
        {
            return false;
        }

        string scheme = parsed.Scheme.ToLowerInvariant();
        string host = parsed.Host.ToLowerInvariant();
        string port = parsed.IsDefaultPort ? string.Empty : $":{parsed.Port.ToString(CultureInfo.InvariantCulture)}";
        string path = Uri.UnescapeDataString(parsed.AbsolutePath).TrimEnd('/');
        string query = parsed.Query;

        normalized = $"{scheme}://{host}{port}{path}{query}";
        isFileUri = false;
        return true;
    }

    private static bool TryNormalizeParsedFileUri(string candidate, out string normalized, out bool isFileUri)
    {
        normalized = string.Empty;
        isFileUri = false;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? parsed)
            || !string.Equals(parsed.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return TryNormalizeFileUriObject(parsed, out normalized, out isFileUri);
    }

    private static bool TryNormalizeFileUriObject(Uri parsed, out string normalized, out bool isFileUri)
    {
        normalized = string.Empty;
        isFileUri = false;

        string host = parsed.Host.ToLowerInvariant();
        if (string.Equals(host, "localhost", StringComparison.Ordinal))
        {
            host = string.Empty;
        }

        string unescapedPath = Uri.UnescapeDataString(parsed.AbsolutePath).Replace('\\', '/');
        if (string.IsNullOrEmpty(unescapedPath) || unescapedPath[0] != '/')
        {
            unescapedPath = "/" + unescapedPath;
        }

        // Reject bare "file://" or "file:///" with empty host and only "/" unless explicitly POSIX root "/"
        if (string.IsNullOrEmpty(host) && string.Equals(parsed.OriginalString.Trim(), "file://", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Normalize Windows drive letter in file:///c:/... -> /C:/...
        bool isWindowsDrivePath = unescapedPath.Length >= 3
            && unescapedPath[0] == '/'
            && char.IsAsciiLetter(unescapedPath[1])
            && unescapedPath[2] == ':'
            && (unescapedPath.Length == 3 || unescapedPath[3] == '/');

        if (isWindowsDrivePath)
        {
            char upperDrive = char.ToUpperInvariant(unescapedPath[1]);
            string afterColon = unescapedPath.Length == 3 ? "/" : unescapedPath[3..];
            unescapedPath = $"/{upperDrive}:{afterColon}";
        }

        // Collapse duplicate slashes in path
        while (unescapedPath.Contains("//", StringComparison.Ordinal))
        {
            unescapedPath = unescapedPath.Replace("//", "/", StringComparison.Ordinal);
        }

        // Strip trailing slashes except on root forms ("/" or "/C:/")
        if (isWindowsDrivePath)
        {
            if (unescapedPath.Length > 4)
            {
                unescapedPath = unescapedPath.TrimEnd('/');
                if (unescapedPath.Length == 3)
                {
                    unescapedPath += "/";
                }
            }
        }
        else if (unescapedPath.Length > 1)
        {
            unescapedPath = unescapedPath.TrimEnd('/');
            if (unescapedPath.Length == 0)
            {
                unescapedPath = "/";
            }
        }

        if (!string.IsNullOrEmpty(host) && string.Equals(unescapedPath, "/", StringComparison.Ordinal))
        {
            // UNC file://server without a share segment is invalid
            return false;
        }

        normalized = string.IsNullOrEmpty(host)
            ? $"file://{unescapedPath}"
            : $"file://{host}{unescapedPath}";
        isFileUri = true;
        return true;
    }

    public IReadOnlyList<PSResourceRepositoryEntry> ReadAll()
    {
        ReadCount++;
        if (!File.Exists(StoreFilePath))
        {
            return [];
        }

        XDocument doc = XDocument.Load(StoreFilePath);
        XElement? root = doc.Root;
        if (root is null)
        {
            return [];
        }

        List<PSResourceRepositoryEntry> entries = [];
        foreach (XElement repo in root.Elements("Repository"))
        {
            string? name = repo.Attribute("Name")?.Value;
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            string url = repo.Attribute("Url")?.Value ?? string.Empty;
            string apiVersion = repo.Attribute("APIVersion")?.Value ?? "Auto";
            int priority = int.TryParse(repo.Attribute("Priority")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) ? p : 50;
            bool trusted = bool.TryParse(repo.Attribute("Trusted")?.Value, out bool t) && t;
            string credProvider = NormalizeCredentialProvider(repo.Attribute("CredentialProvider")?.Value);

            entries.Add(new PSResourceRepositoryEntry(name, url, apiVersion, priority, trusted, credProvider));
        }

        return entries;
    }

    public PSResourceRepositoryEntry? Find(string name)
    {
        foreach (PSResourceRepositoryEntry entry in ReadAll())
        {
            if (string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    public void Upsert(PSResourceRepositoryEntry entry)
    {
        XDocument doc = File.Exists(StoreFilePath)
            ? XDocument.Load(StoreFilePath)
            : new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("configuration"));

        XElement root = doc.Root ?? new XElement("configuration");
        if (doc.Root is null)
        {
            doc.Add(root);
        }

        XElement? existing = root.Elements("Repository")
            .FirstOrDefault(e => string.Equals(e.Attribute("Name")?.Value, entry.Name, StringComparison.OrdinalIgnoreCase));

        string credAttrValue = string.IsNullOrEmpty(entry.CredentialProvider) ? "None" : entry.CredentialProvider;
        XElement replacement = new(
            "Repository",
            new XAttribute("Name", entry.Name),
            new XAttribute("Url", entry.Url),
            new XAttribute("APIVersion", entry.ApiVersion),
            new XAttribute("Priority", entry.Priority.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("Trusted", entry.Trusted ? "True" : "False"),
            new XAttribute("CredentialProvider", credAttrValue));

        if (existing is not null)
        {
            existing.ReplaceWith(replacement);
        }
        else
        {
            root.Add(replacement);
        }

        SaveDocument(doc);
    }

    public bool Remove(string name)
    {
        if (!File.Exists(StoreFilePath))
        {
            return false;
        }

        XDocument doc = XDocument.Load(StoreFilePath);
        XElement? root = doc.Root;
        if (root is null)
        {
            return false;
        }

        XElement? existing = root.Elements("Repository")
            .FirstOrDefault(e => string.Equals(e.Attribute("Name")?.Value, name, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            return false;
        }

        existing.Remove();
        SaveDocument(doc);
        return true;
    }

    public void ApplyBatch(IReadOnlyList<PSResourceRepositoryBatchChange> changes)
    {
        if (changes.Count == 0)
        {
            return;
        }

        bool fileExists = File.Exists(StoreFilePath);
        bool hasAnyUpsert = false;
        foreach (PSResourceRepositoryBatchChange change in changes)
        {
            if (change.Entry is not null)
            {
                hasAnyUpsert = true;
                break;
            }
        }

        if (!fileExists && !hasAnyUpsert)
        {
            return;
        }

        XDocument doc = fileExists
            ? XDocument.Load(StoreFilePath)
            : new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("configuration"));

        XElement root = doc.Root ?? new XElement("configuration");
        if (doc.Root is null)
        {
            doc.Add(root);
        }

        bool modified = false;
        foreach (PSResourceRepositoryBatchChange change in changes)
        {
            XElement? existing = root.Elements("Repository")
                .FirstOrDefault(e => string.Equals(e.Attribute("Name")?.Value, change.Name, StringComparison.OrdinalIgnoreCase));

            if (change.Entry is null)
            {
                if (existing is not null)
                {
                    existing.Remove();
                    modified = true;
                }

                continue;
            }

            PSResourceRepositoryEntry entry = change.Entry;
            string credAttrValue = string.IsNullOrEmpty(entry.CredentialProvider) ? "None" : entry.CredentialProvider;
            XElement replacement = new(
                "Repository",
                new XAttribute("Name", entry.Name),
                new XAttribute("Url", entry.Url),
                new XAttribute("APIVersion", entry.ApiVersion),
                new XAttribute("Priority", entry.Priority.ToString(CultureInfo.InvariantCulture)),
                new XAttribute("Trusted", entry.Trusted ? "True" : "False"),
                new XAttribute("CredentialProvider", credAttrValue));

            if (existing is not null)
            {
                if (change.ReplaceCleanly)
                {
                    existing.Remove();
                    root.Add(replacement);
                }
                else
                {
                    existing.ReplaceWith(replacement);
                }
            }
            else
            {
                root.Add(replacement);
            }

            modified = true;
        }

        if (modified)
        {
            SaveDocument(doc);
        }
    }

    private void SaveDocument(XDocument doc)
    {
        WriteCount++;
        string? parent = Path.GetDirectoryName(StoreFilePath);
        if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
        {
            Directory.CreateDirectory(parent);
        }

        XmlWriterSettings settings = new()
        {
            Indent = true,
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            OmitXmlDeclaration = false,
            NewLineChars = "\n",
        };
        using MemoryStream ms = new();
        using (XmlWriter writer = XmlWriter.Create(ms, settings))
        {
            doc.Save(writer);
        }

        string xml = Encoding.UTF8.GetString(ms.ToArray()) + "\n";
        DscFileUtilities.WriteAllTextUtf8NoBomAtomic(StoreFilePath, xml);
    }
}