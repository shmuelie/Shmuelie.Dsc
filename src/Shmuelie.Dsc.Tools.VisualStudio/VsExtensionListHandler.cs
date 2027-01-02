using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

namespace Shmuelie.Dsc.Tools.VisualStudio;

internal sealed class VsExtensionManifest
{
    [JsonPropertyName("extensions")]
    public List<VsExtensionManifestEntry?>? Extensions { get; init; }
}

internal sealed class VsExtensionManifestEntry
{
    [JsonPropertyName("vsixId")]
    public string? VsixId { get; init; }

    [JsonPropertyName("moreInfoUrl")]
    public string? MoreInfoUrl { get; init; }

    [JsonPropertyName("downloadUrl")]
    public string? DownloadUrl { get; init; }
}

[JsonSourceGenerationOptions(RespectNullableAnnotations = true)]
[JsonSerializable(typeof(VsExtensionManifest))]
internal sealed partial class VsExtensionManifestJsonSerializerContext : JsonSerializerContext;

internal sealed class VsExtensionListHandler(
    IVisualStudioPlatform platform,
    IDscToolProcessRunner processRunner,
    IVsEnvironment vsEnvironment,
    HttpClient? httpClient = null)
    : DscSchemaResourceHandlerBase<VsExtensionListProperties>(
        ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListProperties)
{
    private readonly VsWhereHelper _discovery = new(processRunner, vsEnvironment);
    private readonly VsExtensionOperations _operations = new(processRunner, httpClient);

    public override string ResourceType => VsExtensionListResource.ResourceType;

    public override string CommandName => "vs-extension-list";

    public override string Description => "Manage a .vsext manifest or inline extension list across matching Visual Studio instances.";

    public override IReadOnlyList<string> Tags => ["Windows", "VisualStudio", "VSIX", "Extension"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf | DscResourceCapabilities.Delete;

    public override bool HandlesExist => true;

    internal static IReadOnlyList<VsExtensionListEntry> LoadEntries(VsExtensionListProperties desired)
    {
        foreach ((string? value, string name) in new[]
        {
            (desired.VsextPath, "vsextPath"), (desired.ProductId, "productId"), (desired.ChannelId, "channelId"),
        })
        {
            if (value is not null)
            {
                VsExtensionOperations.ValidateSingleLine(value, name);
            }
        }

        Dictionary<string, VsExtensionListEntry> merged = new(StringComparer.OrdinalIgnoreCase);
        if (desired.VsextPath is not null)
        {
            VsExtensionManifest manifest;
            try
            {
                manifest = JsonSerializer.Deserialize(File.ReadAllText(desired.VsextPath),
                    VsExtensionManifestJsonSerializerContext.Default.VsExtensionManifest)
                    ?? throw new DscResourceInputException("The .vsext manifest must be a JSON object.");
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                throw new DscResourceInputException($"Cannot read .vsext manifest '{desired.VsextPath}': {ex.Message}");
            }

            if (manifest.Extensions is null)
            {
                throw new DscResourceInputException("The .vsext manifest must contain an 'extensions' array.");
            }

            foreach (VsExtensionManifestEntry? entry in manifest.Extensions)
            {
                if (entry is null || string.IsNullOrWhiteSpace(entry.VsixId))
                {
                    throw new DscResourceInputException("Each .vsext extension must provide a non-empty 'vsixId'.");
                }

                AddEntry(new VsExtensionListEntry
                {
                    VsixId = entry.VsixId,
                    VsixPath = entry.DownloadUrl,
                    MarketplaceName = entry.DownloadUrl is null ? ExtractMarketplaceName(entry.MoreInfoUrl) : null,
                });
            }
        }

        if (desired.Extensions is not null)
        {
            foreach (VsExtensionListEntry entry in desired.Extensions)
            {
                AddEntry(entry);
            }
        }

        if (merged.Count == 0)
        {
            throw new DscResourceInputException("Provide a non-empty 'vsextPath' manifest or 'extensions' list.");
        }

        return merged.Values.ToArray();

        void AddEntry(VsExtensionListEntry? entry)
        {
            if (entry is null)
            {
                throw new DscResourceInputException("Extension list entries cannot be null.");
            }

            VsExtensionHandler.ValidateInput(new VsExtensionProperties
            {
                ExtensionId = entry.VsixId,
                VsixPath = entry.VsixPath,
                MarketplaceName = entry.VsixPath is null ? entry.MarketplaceName : null,
            });
            if (entry.MarketplaceName is not null)
            {
                VsExtensionOperations.ValidateSingleLine(entry.MarketplaceName, "marketplaceName");
            }

            // Inline entries override manifest entries with the same case-insensitive identity.
            merged[entry.VsixId] = entry;
        }
    }

    private static string? ExtractMarketplaceName(string? moreInfoUrl)
    {
        if (moreInfoUrl is null)
        {
            return null;
        }

        if (!Uri.TryCreate(moreInfoUrl, UriKind.Absolute, out Uri? uri)
            || !VsExtensionOperations.IsDownloadUrl(moreInfoUrl))
        {
            throw new DscResourceInputException("The .vsext 'moreInfoUrl' must be an HTTP or HTTPS URL.");
        }

        foreach (string parameter in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = parameter.Split('=', 2);
            if (pair.Length == 2 && string.Equals(Uri.UnescapeDataString(pair[0]), "itemName", StringComparison.OrdinalIgnoreCase))
            {
                string itemName = Uri.UnescapeDataString(pair[1].Replace("+", " ", StringComparison.Ordinal));
                VsExtensionOperations.ValidateSingleLine(itemName, "itemName");
                return itemName;
            }
        }

        return null;
    }

    protected override async Task<VsExtensionListProperties> GetCoreAsync(
        VsExtensionListProperties desired, DscResourceContext context, CancellationToken cancellationToken) =>
        CreateState(desired, await InspectAsync(desired, cancellationToken).ConfigureAwait(false));

    protected override async Task<DscResourceTestResult<VsExtensionListProperties>> TestCoreAsync(
        VsExtensionListProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        VsExtensionListProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool compliant = actual.MissingExtensions!.Count == 0;
        return new(actual, compliant, compliant ? [] : ["missingExtensions"]);
    }

    protected override async Task<DscResourceSetResult<VsExtensionListProperties>> SetCoreAsync(
        VsExtensionListProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        Snapshot snapshot = await InspectAsync(desired, cancellationToken).ConfigureAwait(false);
        VsExtensionListProperties before = CreateState(desired, snapshot);
        if (before.MissingExtensions!.Count == 0)
        {
            return new(before, before, []);
        }

        bool exist = desired.Exist ?? true;
        if (context.ExecutionType != DscExecutionKind.WhatIf)
        {
            if (snapshot.Instances.Count == 0)
            {
                throw new InvalidOperationException("No matching Visual Studio installation was found via vswhere.exe.");
            }

            foreach (VsExtensionListEntry entry in snapshot.Entries)
            {
                VsWhereHelper.VsInstanceInfo[] needed = snapshot.Instances.Where(instance =>
                    snapshot.Installed.Contains((instance.InstanceId, entry.VsixId)) != exist).ToArray();
                if (needed.Length == 0)
                {
                    continue;
                }

                if (exist)
                {
                    await _operations.InstallAsync(needed, entry.VsixId, entry.VsixPath, entry.MarketplaceName, context, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    foreach (VsWhereHelper.VsInstanceInfo instance in needed)
                    {
                        await _operations.UninstallAsync(instance, entry.VsixId, context, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
        }

        VsExtensionListProperties after = before with
        {
            Exist = exist && snapshot.Instances.Count > 0,
            InstalledCount = exist ? snapshot.Instances.Count * snapshot.Entries.Count : 0,
            MissingExtensions = exist && snapshot.Instances.Count == 0 ? before.MissingExtensions : [],
        };
        return new(before, after, ["_exist", "missingExtensions", "installedCount"]);
    }

    protected override async Task DeleteCoreAsync(
        VsExtensionListProperties desired, DscResourceContext context, CancellationToken cancellationToken) =>
        _ = await SetCoreAsync(desired with { Exist = false }, context, cancellationToken).ConfigureAwait(false);

    private async Task<Snapshot> InspectAsync(VsExtensionListProperties desired, CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
        IReadOnlyList<VsExtensionListEntry> entries = LoadEntries(desired);
        IReadOnlyList<VsWhereHelper.VsInstanceInfo> instances = await _discovery.FindInstancesAsync(
            desired.ProductId, desired.ChannelId, desired.AllInstances ?? true, cancellationToken).ConfigureAwait(false);
        HashSet<(string InstanceId, string VsixId)> installed = [];
        foreach (VsWhereHelper.VsInstanceInfo instance in instances)
        {
            foreach (VsExtensionListEntry entry in entries)
            {
                if (VsExtensionOperations.FindInstalledExtensionVersion(
                    instance, vsEnvironment.GetDefaultLocalAppDataDir(), entry.VsixId) is not null)
                {
                    installed.Add((instance.InstanceId, entry.VsixId));
                }
            }
        }

        return new(entries, instances, installed);
    }

    private static VsExtensionListProperties CreateState(VsExtensionListProperties desired, Snapshot snapshot)
    {
        bool exist = desired.Exist ?? true;
        string[] missing = snapshot.Entries.Where(entry => exist
                ? snapshot.Instances.Count == 0 || snapshot.Instances.Any(instance => !snapshot.Installed.Contains((instance.InstanceId, entry.VsixId)))
                : snapshot.Instances.Any(instance => snapshot.Installed.Contains((instance.InstanceId, entry.VsixId))))
            .Select(entry => entry.VsixId).ToArray();
        return desired with
        {
            Extensions = snapshot.Entries,
            Exist = snapshot.Instances.Count > 0 && snapshot.Installed.Count == snapshot.Instances.Count * snapshot.Entries.Count,
            TargetInstanceIds = snapshot.Instances.Select(instance => instance.InstanceId).ToArray(),
            MissingExtensions = missing,
            InstalledCount = snapshot.Installed.Count,
        };
    }

    private sealed record Snapshot(
        IReadOnlyList<VsExtensionListEntry> Entries,
        IReadOnlyList<VsWhereHelper.VsInstanceInfo> Instances,
        HashSet<(string InstanceId, string VsixId)> Installed);
}