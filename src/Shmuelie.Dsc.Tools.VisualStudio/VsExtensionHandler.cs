using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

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

internal sealed class VsExtensionHandler(
    IVisualStudioPlatform platform,
    IDscToolProcessRunner processRunner,
    IVsEnvironment vsEnvironment,
    HttpClient? httpClient = null)
    : DscSchemaResourceHandlerBase<VsExtensionProperties>(
        ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionProperties)
{
    private const string MarketplaceQueryUrl = "https://marketplace.visualstudio.com/_apis/public/gallery/extensionquery?api-version=7.2-preview.1";
    private const int ExitAlreadyInstalled = 1001;
    private const int ExitNotInstalled = 1002;
    private const int ExitRestartRequired = 3010;
    private static readonly Lazy<HttpClient> SharedHttpClient = new(() => new HttpClient { Timeout = TimeSpan.FromMinutes(5) });

    public override string ResourceType => VsExtensionResource.ResourceType;

    public override string CommandName => "vs-extension";

    public override string Description => "Manage a Visual Studio VSIX extension via vswhere and VSIXInstaller.";

    public override IReadOnlyList<string> Tags => ["Windows", "VisualStudio", "VSIX", "Extension"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete;

    public override bool HandlesExist => true;

    internal static (string Id, string Version)? ParseVsixManifestIdentity(string xmlContent)
    {
        if (string.IsNullOrWhiteSpace(xmlContent))
        {
            return null;
        }

        XDocument doc = XDocument.Parse(xmlContent);
        XElement? identity = doc.Descendants().FirstOrDefault(static e =>
            string.Equals(e.Name.LocalName, "Identity", StringComparison.OrdinalIgnoreCase));
        if (identity is null)
        {
            return null;
        }

        string? id = identity.Attribute("Id")?.Value;
        string? version = identity.Attribute("Version")?.Value;
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return (id.Trim(), version?.Trim() ?? string.Empty);
    }

    internal static string? FindInstalledExtensionVersion(
        VsSettingsHandler.VsInstanceInfo instance,
        string localAppDataDir,
        string extensionId)
    {
        List<string> searchRoots =
        [
            Path.Combine(instance.InstallationPath, "Common7", "IDE", "Extensions"),
        ];

        string vsUserRoot = Path.Combine(localAppDataDir, "Microsoft", "VisualStudio");
        if (Directory.Exists(vsUserRoot))
        {
            foreach (string dir in Directory.EnumerateDirectories(vsUserRoot))
            {
                string leaf = Path.GetFileName(dir);
                if (leaf.Contains(instance.InstanceId, StringComparison.OrdinalIgnoreCase))
                {
                    searchRoots.Add(Path.Combine(dir, "Extensions"));
                }
            }
        }

        foreach (string root in searchRoots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (string manifestPath in Directory.EnumerateFiles(root, "extension.vsixmanifest", SearchOption.AllDirectories))
            {
                try
                {
                    (string Id, string Version)? parsed = ParseVsixManifestIdentity(File.ReadAllText(manifestPath));
                    if (parsed is { } info && string.Equals(info.Id, extensionId, StringComparison.OrdinalIgnoreCase))
                    {
                        return string.IsNullOrEmpty(info.Version) ? "0.0.0" : info.Version;
                    }
                }
                catch
                {
                    // Ignore malformed unrelated manifests
                }
            }
        }

        return null;
    }

    protected override async Task<VsExtensionProperties> GetCoreAsync(
        VsExtensionProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);

        VsSettingsHandler.VsInstanceInfo? instance = await ResolveInstanceAsync(desired, cancellationToken).ConfigureAwait(false);
        if (instance is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "Target Visual Studio instance was not found via vswhere; reporting _exist=false.", cancellationToken).ConfigureAwait(false);
            return CreateAbsentState(desired);
        }

        string? installedVersion = FindInstalledExtensionVersion(
            instance,
            vsEnvironment.GetDefaultLocalAppDataDir(),
            desired.ExtensionId);

        if (installedVersion is null)
        {
            return CreateAbsentState(desired);
        }

        return new VsExtensionProperties
        {
            ExtensionId = desired.ExtensionId,
            MarketplaceName = desired.MarketplaceName,
            VsixPath = desired.VsixPath,
            ProductId = desired.ProductId,
            ChannelId = desired.ChannelId,
            Exist = true,
            InstalledVersion = installedVersion,
        };
    }

    protected override async Task<DscResourceTestResult<VsExtensionProperties>> TestCoreAsync(
        VsExtensionProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VsExtensionProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;
        bool inDesiredState = (actual.Exist == true) == desiredExist;
        return new DscResourceTestResult<VsExtensionProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["_exist"]);
    }

    protected override async Task<DscResourceSetResult<VsExtensionProperties>> SetCoreAsync(
        VsExtensionProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);
        DscResourceTestResult<VsExtensionProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<VsExtensionProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            VsExtensionProperties simulated = test.ActualState with { Exist = desiredExist };
            return new DscResourceSetResult<VsExtensionProperties>(test.ActualState, simulated, ["_exist"]);
        }

        VsSettingsHandler.VsInstanceInfo instance = await ResolveInstanceAsync(desired, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("No matching Visual Studio installation was found via vswhere.exe.");

        string vsixInstaller = ResolveVsixInstallerPath(instance);
        if (desiredExist)
        {
            await InstallExtensionAsync(vsixInstaller, instance.InstanceId, desired, context, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await UninstallExtensionAsync(vsixInstaller, instance.InstanceId, desired.ExtensionId, context, cancellationToken).ConfigureAwait(false);
        }

        VsExtensionProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<VsExtensionProperties>(test.ActualState, after, ["_exist"]);
    }

    protected override async Task DeleteCoreAsync(
        VsExtensionProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);
        VsExtensionProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.Exist != true)
        {
            return;
        }

        VsSettingsHandler.VsInstanceInfo instance = await ResolveInstanceAsync(desired, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("No matching Visual Studio installation was found via vswhere.exe.");

        string vsixInstaller = ResolveVsixInstallerPath(instance);
        await UninstallExtensionAsync(vsixInstaller, instance.InstanceId, desired.ExtensionId, context, cancellationToken).ConfigureAwait(false);
    }

    private async Task InstallExtensionAsync(
        string vsixInstaller,
        string instanceId,
        VsExtensionProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? tempDownload = null;
        try
        {
            string localVsix;
            if (!string.IsNullOrWhiteSpace(desired.VsixPath))
            {
                if (Uri.TryCreate(desired.VsixPath, UriKind.Absolute, out Uri? uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                {
                    tempDownload = Path.Combine(Path.GetTempPath(), $"shmuelie-dsc-vsix-{Guid.NewGuid():N}.vsix");
                    await DownloadVsixAsync(desired.VsixPath, tempDownload, cancellationToken).ConfigureAwait(false);
                    localVsix = tempDownload;
                }
                else
                {
                    localVsix = Path.GetFullPath(desired.VsixPath);
                    if (!File.Exists(localVsix))
                    {
                        throw new FileNotFoundException($"Local VSIX file '{desired.VsixPath}' was not found.", localVsix);
                    }
                }
            }
            else
            {
                string itemName = desired.MarketplaceName ?? desired.ExtensionId;
                string downloadUrl = await ResolveMarketplaceVsixUrlAsync(itemName, cancellationToken).ConfigureAwait(false);
                tempDownload = Path.Combine(Path.GetTempPath(), $"shmuelie-dsc-vsix-{Guid.NewGuid():N}.vsix");
                await DownloadVsixAsync(downloadUrl, tempDownload, cancellationToken).ConfigureAwait(false);
                localVsix = tempDownload;
            }

            DscToolProcessResult result = await processRunner.RunAsync(
                vsixInstaller,
                ["/quiet", "/norepair", $"/instanceIds:{instanceId}", localVsix],
                timeout: TimeSpan.FromMinutes(10),
                cancellationToken).ConfigureAwait(false);

            if (!result.Found)
            {
                throw new InvalidOperationException($"Failed to start VSIXInstaller at '{vsixInstaller}'.");
            }

            if (result.ExitCode is 0 or ExitAlreadyInstalled)
            {
                return;
            }

            if (result.ExitCode == ExitRestartRequired)
            {
                await context.TraceAsync(DscMessageLevel.Warning, $"VSIXInstaller completed for '{desired.ExtensionId}' with exit code 3010 (restart required).", cancellationToken).ConfigureAwait(false);
                return;
            }

            throw new InvalidOperationException(
                $"VSIXInstaller failed installing '{desired.ExtensionId}' (exit {result.ExitCode}): {VisualStudioHostFactory.CombineOutput(result).Trim()}");
        }
        finally
        {
            if (tempDownload is not null && File.Exists(tempDownload))
            {
                File.Delete(tempDownload);
            }
        }
    }

    private async Task UninstallExtensionAsync(
        string vsixInstaller,
        string instanceId,
        string extensionId,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(
            vsixInstaller,
            ["/quiet", "/norepair", $"/instanceIds:{instanceId}", $"/uninstall:{extensionId}"],
            timeout: TimeSpan.FromMinutes(10),
            cancellationToken).ConfigureAwait(false);

        if (!result.Found)
        {
            throw new InvalidOperationException($"Failed to start VSIXInstaller at '{vsixInstaller}'.");
        }

        if (result.ExitCode is 0 or ExitNotInstalled)
        {
            return;
        }

        if (result.ExitCode == ExitRestartRequired)
        {
            await context.TraceAsync(DscMessageLevel.Warning, $"VSIXInstaller uninstalled '{extensionId}' with exit code 3010 (restart required).", cancellationToken).ConfigureAwait(false);
            return;
        }

        throw new InvalidOperationException(
            $"VSIXInstaller failed uninstalling '{extensionId}' (exit {result.ExitCode}): {VisualStudioHostFactory.CombineOutput(result).Trim()}");
    }

    private async Task<string> ResolveMarketplaceVsixUrlAsync(string itemName, CancellationToken cancellationToken)
    {
        HttpClient client = httpClient ?? SharedHttpClient.Value;
        VsGalleryQueryRequest payload = new()
        {
            Filters =
            [
                new VsGalleryFilter
                {
                    Criteria =
                    [
                        new VsGalleryCriterion { FilterType = 7, Value = itemName },
                    ],
                },
            ],
            Flags = 0x103,
        };

        string requestJson = JsonSerializer.Serialize(payload, VsGalleryJsonSerializerContext.Default.VsGalleryQueryRequest);
        using HttpRequestMessage req = new(HttpMethod.Post, MarketplaceQueryUrl)
        {
            Content = new StringContent(requestJson, Encoding.UTF8, "application/json"),
        };
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using HttpResponseMessage resp = await client.SendAsync(req, cancellationToken).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Visual Studio Marketplace query for '{itemName}' failed (HTTP {(int)resp.StatusCode}).");
        }

        string respJson = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        VsGalleryQueryResponse? parsed = JsonSerializer.Deserialize(respJson, VsGalleryJsonSerializerContext.Default.VsGalleryQueryResponse);
        VsGalleryFile? vsixFile = parsed?.Results?
            .SelectMany(static r => r.Extensions ?? [])
            .SelectMany(static e => e.Versions ?? [])
            .SelectMany(static v => v.Files ?? [])
            .FirstOrDefault(static f =>
                !string.IsNullOrWhiteSpace(f.Source)
                && (string.Equals(f.AssetType, "Microsoft.VisualStudio.Ide.Payload", StringComparison.OrdinalIgnoreCase)
                    || (f.Source?.EndsWith(".vsix", StringComparison.OrdinalIgnoreCase) == true)));

        return vsixFile?.Source
            ?? throw new InvalidOperationException($"No VSIX payload URL found in Visual Studio Marketplace response for '{itemName}'.");
    }

    private async Task DownloadVsixAsync(string url, string destPath, CancellationToken cancellationToken)
    {
        HttpClient client = httpClient ?? SharedHttpClient.Value;
        using HttpResponseMessage resp = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Failed to download VSIX from '{url}' (HTTP {(int)resp.StatusCode}).");
        }

        await using Stream src = await resp.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using FileStream dst = new(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await src.CopyToAsync(dst, cancellationToken).ConfigureAwait(false);
    }

    private async Task<VsSettingsHandler.VsInstanceInfo?> ResolveInstanceAsync(
        VsExtensionProperties desired,
        CancellationToken cancellationToken)
    {
        string? vswhere = vsEnvironment.ResolveVsWherePath();
        if (vswhere is null)
        {
            return null;
        }

        List<string> args = ["-all", "-prerelease", "-format", "json"];
        if (!string.IsNullOrWhiteSpace(desired.ProductId))
        {
            args.Add("-products");
            args.Add(desired.ProductId);
        }
        else
        {
            args.Add("-products");
            args.Add("*");
        }

        DscToolProcessResult result = await processRunner.RunAsync(vswhere, args, TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0 || string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(desired.ChannelId))
        {
            return VsSettingsHandler.SelectBestInstance(result.StandardOutput, desired.ChannelId);
        }

        // Select newest launchable complete instance across all channels when channelId is omitted.
        return SelectNewestInstance(result.StandardOutput);
    }

    private static VsSettingsHandler.VsInstanceInfo? SelectNewestInstance(string vsWhereJson)
    {
        string clean = DscToolProcessRunner.StripAnsiSequences(vsWhereJson).Trim();
        if (clean.Length == 0)
        {
            return null;
        }

        using JsonDocument doc = JsonDocument.Parse(clean);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        List<VsSettingsHandler.VsInstanceInfo> all = [];
        foreach (JsonElement inst in doc.RootElement.EnumerateArray())
        {
            if (inst.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string? instanceId = inst.TryGetProperty("instanceId", out JsonElement idEl) && idEl.ValueKind == JsonValueKind.String ? idEl.GetString() : null;
            string? installPath = inst.TryGetProperty("installationPath", out JsonElement pEl) && pEl.ValueKind == JsonValueKind.String ? pEl.GetString() : null;
            string? verText = inst.TryGetProperty("installationVersion", out JsonElement vEl) && vEl.ValueKind == JsonValueKind.String ? vEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(instanceId) || string.IsNullOrWhiteSpace(installPath) || !Version.TryParse(verText, out Version? ver))
            {
                continue;
            }

            string channel = inst.TryGetProperty("channelId", out JsonElement cEl) && cEl.ValueKind == JsonValueKind.String ? cEl.GetString() ?? string.Empty : string.Empty;
            string productPath = inst.TryGetProperty("productPath", out JsonElement prodEl) && prodEl.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(prodEl.GetString())
                ? prodEl.GetString()!
                : Path.Combine(installPath, "Common7", "IDE", "devenv.exe");
            bool isComplete = !inst.TryGetProperty("isComplete", out JsonElement compEl) || compEl.ValueKind != JsonValueKind.False;
            bool isLaunchable = !inst.TryGetProperty("isLaunchable", out JsonElement launchEl) || launchEl.ValueKind != JsonValueKind.False;
            bool isReboot = inst.TryGetProperty("isRebootRequired", out JsonElement rebEl) && rebEl.ValueKind == JsonValueKind.True;

            all.Add(new VsSettingsHandler.VsInstanceInfo(instanceId, installPath, ver, channel, productPath, isComplete, isLaunchable, isReboot));
        }

        return all.Count == 0
            ? null
            : all.OrderByDescending(static m => m.IsComplete && !m.IsRebootRequired && m.IsLaunchable)
                .ThenByDescending(static m => m.InstallationVersion)
                .First();
    }

    private static string ResolveVsixInstallerPath(VsSettingsHandler.VsInstanceInfo instance) =>
        Path.Combine(instance.InstallationPath, "Common7", "IDE", "VSIXInstaller.exe");

    private static VsExtensionProperties CreateAbsentState(VsExtensionProperties desired) =>
        new()
        {
            ExtensionId = desired.ExtensionId,
            MarketplaceName = desired.MarketplaceName,
            VsixPath = desired.VsixPath,
            ProductId = desired.ProductId,
            ChannelId = desired.ChannelId,
            Exist = false,
        };

    private static void ValidateInput(VsExtensionProperties desired)
    {
        ValidateSingleLine(desired.ExtensionId, "extensionId");
        if (desired.ExtensionId.TrimStart().StartsWith('-'))
        {
            throw new DscResourceInputException("Parameter 'extensionId' cannot start with '-'.");
        }

        if (!string.IsNullOrWhiteSpace(desired.MarketplaceName) && !string.IsNullOrWhiteSpace(desired.VsixPath))
        {
            throw new DscResourceInputException("Parameters 'marketplaceName' and 'vsixPath' are mutually exclusive.");
        }

        if (desired.MarketplaceName is not null)
        {
            ValidateSingleLine(desired.MarketplaceName, "marketplaceName");
        }

        if (desired.VsixPath is not null)
        {
            ValidateSingleLine(desired.VsixPath, "vsixPath");
        }

        if (desired.ProductId is not null)
        {
            ValidateSingleLine(desired.ProductId, "productId");
        }

        if (desired.ChannelId is not null)
        {
            ValidateSingleLine(desired.ChannelId, "channelId");
        }
    }

    private static void ValidateSingleLine(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DscResourceInputException($"Parameter '{name}' must be a non-empty string.");
        }

        foreach (char c in value)
        {
            if (char.IsControl(c))
            {
                throw new DscResourceInputException($"Parameter '{name}' contains disallowed control characters.");
            }
        }
    }
}