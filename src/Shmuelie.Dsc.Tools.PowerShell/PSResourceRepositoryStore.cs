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

internal sealed class PSResourceRepositoryStore(string storeFilePath)
{
    public string StoreFilePath { get; } = storeFilePath;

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
        if (string.IsNullOrWhiteSpace(uri))
        {
            return string.Empty;
        }

        return uri.Trim().TrimEnd('/');
    }

    public IReadOnlyList<PSResourceRepositoryEntry> ReadAll()
    {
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

    private void SaveDocument(XDocument doc)
    {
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