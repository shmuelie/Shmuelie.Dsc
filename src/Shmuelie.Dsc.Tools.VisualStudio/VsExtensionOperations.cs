using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;
using System.Xml.Linq;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Tools.VisualStudio;

internal sealed class VsGalleryQueryRequest
{
    [JsonPropertyName("filters")]
    public required List<VsGalleryFilter> Filters { get; init; }

    [JsonPropertyName("flags")]
    public int Flags { get; init; }
}

internal sealed class VsGalleryFilter
{
    [JsonPropertyName("criteria")]
    public required List<VsGalleryCriterion> Criteria { get; init; }
}

internal sealed class VsGalleryCriterion
{
    [JsonPropertyName("filterType")]
    public int FilterType { get; init; }

    [JsonPropertyName("value")]
    public required string Value { get; init; }
}

internal sealed class VsGalleryQueryResponse
{
    [JsonPropertyName("results")]
    public List<VsGalleryResult>? Results { get; init; }
}

internal sealed class VsGalleryResult
{
    [JsonPropertyName("extensions")]
    public List<VsGalleryExtension>? Extensions { get; init; }
}

internal sealed class VsGalleryExtension
{
    [JsonPropertyName("versions")]
    public List<VsGalleryVersion>? Versions { get; init; }
}

internal sealed class VsGalleryVersion
{
    [JsonPropertyName("files")]
    public List<VsGalleryFile>? Files { get; init; }
}

internal sealed class VsGalleryFile
{
    [JsonPropertyName("assetType")]
    public string? AssetType { get; init; }

    [JsonPropertyName("source")]
    public string? Source { get; init; }
}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(VsGalleryQueryRequest))]
[JsonSerializable(typeof(VsGalleryQueryResponse))]
internal sealed partial class VsGalleryJsonSerializerContext : JsonSerializerContext;

internal sealed class VsExtensionOperations(IDscToolProcessRunner processRunner, HttpClient? httpClient)
{
    private const string MarketplaceQueryUrl = "https://marketplace.visualstudio.com/_apis/public/gallery/extensionquery?api-version=7.2-preview.1";
    private static readonly Lazy<HttpClient> SharedHttpClient = new(() => new HttpClient { Timeout = TimeSpan.FromMinutes(5) });

    internal static (string Id, string Version)? ParseVsixManifestIdentity(string xmlContent)
    {
        if (string.IsNullOrWhiteSpace(xmlContent))
        {
            return null;
        }

        XDocument doc = XDocument.Parse(xmlContent);
        XElement? identity = doc.Descendants().FirstOrDefault(static e =>
            string.Equals(e.Name.LocalName, "Identity", StringComparison.OrdinalIgnoreCase));
        string? id = identity?.Attribute("Id")?.Value;
        return string.IsNullOrWhiteSpace(id) ? null : (id.Trim(), identity?.Attribute("Version")?.Value.Trim() ?? string.Empty);
    }

    internal static string? FindInstalledExtensionVersion(VsWhereHelper.VsInstanceInfo instance, string localAppDataDir, string extensionId)
    {
        List<string> roots = [Path.Combine(instance.InstallationPath, "Common7", "IDE", "Extensions")];
        string userRoot = Path.Combine(localAppDataDir, "Microsoft", "VisualStudio");
        if (Directory.Exists(userRoot))
        {
            foreach (string directory in Directory.EnumerateDirectories(userRoot))
            {
                string leaf = Path.GetFileName(directory);
                int separator = leaf.LastIndexOf('_');
                if (separator > 0 && leaf.AsSpan(separator + 1).Equals(instance.InstanceId.AsSpan(), StringComparison.OrdinalIgnoreCase))
                {
                    roots.Add(Path.Combine(directory, "Extensions"));
                }
            }
        }

        foreach (string root in roots.Where(Directory.Exists))
        {
            foreach (string manifest in Directory.EnumerateFiles(root, "extension.vsixmanifest", SearchOption.AllDirectories))
            {
                try
                {
                    if (ParseVsixManifestIdentity(File.ReadAllText(manifest)) is { } identity
                        && string.Equals(identity.Id, extensionId, StringComparison.OrdinalIgnoreCase))
                    {
                        return string.IsNullOrEmpty(identity.Version) ? "0.0.0" : identity.Version;
                    }
                }
                catch (XmlException)
                {
                    // Malformed unrelated manifests do not prevent extension discovery.
                }
            }
        }

        return null;
    }

    internal async Task InstallAsync(
        IReadOnlyList<VsWhereHelper.VsInstanceInfo> instances,
        string extensionId,
        string? vsixPath,
        string? marketplaceName,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        if (instances.Count == 0)
        {
            return;
        }

        string? download = null;
        try
        {
            string localVsix;
            if (vsixPath is not null && !IsDownloadUrl(vsixPath))
            {
                localVsix = Path.GetFullPath(vsixPath);
                if (!File.Exists(localVsix))
                {
                    throw new DscResourceInputException($"Local VSIX file '{vsixPath}' was not found.");
                }
            }
            else
            {
                string url = vsixPath ?? await ResolveMarketplaceVsixUrlAsync(
                    marketplaceName ?? extensionId, cancellationToken).ConfigureAwait(false);
                // A unique sibling download is removed even if installation or cancellation fails.
                download = Path.GetFullPath($"shmuelie-dsc-vsix-{Guid.NewGuid():N}.vsix");
                await DownloadVsixAsync(url, download, cancellationToken).ConfigureAwait(false);
                localVsix = download;
            }

            foreach (VsWhereHelper.VsInstanceInfo instance in instances)
            {
                await InvokeAsync(instance, extensionId, localVsix, context, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            if (download is not null && File.Exists(download))
            {
                File.Delete(download);
            }
        }
    }

    internal Task UninstallAsync(VsWhereHelper.VsInstanceInfo instance, string extensionId, DscResourceContext context, CancellationToken cancellationToken) =>
        InvokeAsync(instance, extensionId, null, context, cancellationToken);

    private async Task InvokeAsync(
        VsWhereHelper.VsInstanceInfo instance,
        string extensionId,
        string? localVsix,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateSingleLine(instance.InstanceId, "instanceId");
        string installer = Path.Combine(instance.InstallationPath, "Common7", "IDE", "VSIXInstaller.exe");
        DscToolProcessResult result = await processRunner.RunAsync(
            installer, ["/quiet", "/norepair", $"/instanceIds:{instance.InstanceId}", localVsix ?? $"/uninstall:{extensionId}"],
            TimeSpan.FromMinutes(10), cancellationToken).ConfigureAwait(false);
        if (!result.Found)
        {
            throw new InvalidOperationException($"Failed to start VSIXInstaller at '{installer}'.");
        }

        if (result.ExitCode == 3010)
        {
            await context.TraceAsync(DscMessageLevel.Warning,
                $"VSIXInstaller completed for '{extensionId}' on '{instance.InstanceId}' with exit code 3010 (restart required).",
                cancellationToken).ConfigureAwait(false);
        }
        else if (result.ExitCode != 0 && result.ExitCode != (localVsix is null ? 1002 : 1001))
        {
            throw new InvalidOperationException(
                $"VSIXInstaller failed {(localVsix is null ? "uninstalling" : "installing")} '{extensionId}' (exit {result.ExitCode}): {VisualStudioHostFactory.CombineOutput(result).Trim()}");
        }
    }

    internal static bool IsDownloadUrl(string path) =>
        Uri.TryCreate(path, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    internal static void ValidateSingleLine(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DscResourceInputException($"Parameter '{name}' must be a non-empty string.");
        }

        if (value.Any(char.IsControl))
        {
            throw new DscResourceInputException($"Parameter '{name}' contains disallowed control characters.");
        }
    }

    private async Task<string> ResolveMarketplaceVsixUrlAsync(string itemName, CancellationToken cancellationToken)
    {
        VsGalleryQueryRequest payload = new()
        {
            Filters = [new VsGalleryFilter { Criteria = [new VsGalleryCriterion { FilterType = 7, Value = itemName }] }],
            Flags = 0x103,
        };
        using HttpRequestMessage request = new(HttpMethod.Post, MarketplaceQueryUrl)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, VsGalleryJsonSerializerContext.Default.VsGalleryQueryRequest), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using HttpResponseMessage response = await (httpClient ?? SharedHttpClient.Value).SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Visual Studio Marketplace query for '{itemName}' failed (HTTP {(int)response.StatusCode}).");
        }

        VsGalleryQueryResponse? parsed = JsonSerializer.Deserialize(
            await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false),
            VsGalleryJsonSerializerContext.Default.VsGalleryQueryResponse);
        return parsed?.Results?.SelectMany(static r => r.Extensions ?? [])
            .SelectMany(static e => e.Versions ?? [])
            .SelectMany(static v => v.Files ?? [])
            .FirstOrDefault(static f => !string.IsNullOrWhiteSpace(f.Source)
                && (string.Equals(f.AssetType, "Microsoft.VisualStudio.Ide.Payload", StringComparison.OrdinalIgnoreCase)
                    || f.Source!.EndsWith(".vsix", StringComparison.OrdinalIgnoreCase)))?.Source
            ?? throw new InvalidOperationException($"No VSIX payload URL found in Visual Studio Marketplace response for '{itemName}'.");
    }

    private async Task DownloadVsixAsync(string url, string destination, CancellationToken cancellationToken)
    {
        if (!IsDownloadUrl(url))
        {
            throw new InvalidOperationException($"VSIX download URL '{url}' must use HTTP or HTTPS.");
        }

        using HttpResponseMessage response = await (httpClient ?? SharedHttpClient.Value)
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using FileStream target = new(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
    }
}