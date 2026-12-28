using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Store;

namespace Shmuelie.Dsc.Tools.Store;

internal sealed class StoreAppHandler(IStorePlatform platform, IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<StoreAppProperties>(
        ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties)
{
    public override string ResourceType => StoreAppResource.ResourceType;

    public override string CommandName => "app";

    public override string Description => "Ensure a Microsoft Store app is installed (and optionally up to date) via store.exe.";

    public override IReadOnlyList<string> Tags => ["Windows", "MicrosoftStore", "Store", "App"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Export;

    internal static StoreCliItem? FindInstalledApp(IReadOnlyList<StoreCliItem> items, string product, string? packageId)
    {
        if (!string.IsNullOrWhiteSpace(packageId))
        {
            foreach (StoreCliItem item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.PackageId)
                    && StringComparer.OrdinalIgnoreCase.Equals(item.PackageId, packageId))
                {
                    return item;
                }
            }
        }

        foreach (StoreCliItem item in items)
        {
            if ((!string.IsNullOrWhiteSpace(item.StoreId) && StringComparer.OrdinalIgnoreCase.Equals(item.StoreId, product))
                || (!string.IsNullOrWhiteSpace(item.PackageId) && StringComparer.OrdinalIgnoreCase.Equals(item.PackageId, product))
                || (!string.IsNullOrWhiteSpace(item.DisplayName) && StringComparer.OrdinalIgnoreCase.Equals(item.DisplayName, product)))
            {
                return item;
            }
        }

        return null;
    }

    internal static bool HasPendingUpdate(IReadOnlyList<StoreCliItem> updateItems)
    {
        foreach (StoreCliItem item in updateItems)
        {
            if (string.IsNullOrWhiteSpace(item.Status))
            {
                return true;
            }

            if (item.Status.Contains("UpdateAvailable", StringComparison.OrdinalIgnoreCase)
                || StringComparer.OrdinalIgnoreCase.Equals(item.Status, "Available"))
            {
                return true;
            }
        }

        return false;
    }

    protected override async Task<StoreAppProperties> GetCoreAsync(
        StoreAppProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        StoreHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);

        string? storeCli = StoreHostFactory.ResolveStoreCli(processRunner);
        if (storeCli is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "store.exe CLI was not found on PATH; reporting installed=false.", cancellationToken).ConfigureAwait(false);
            return new StoreAppProperties
            {
                Product = desired.Product,
                PackageId = desired.PackageId,
                EnsureLatest = desired.EnsureLatest,
                Installed = false,
            };
        }

        DscToolProcessResult listResult = await processRunner.RunAsync(
            storeCli,
            ["installed", "--format", "jsonl"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);
        StoreCliParsedOutput parsedInstalled = StoreCliJsonlParser.ParseAndValidate(listResult, "installed");
        StoreCliItem? match = FindInstalledApp(parsedInstalled.Items, desired.Product, desired.PackageId);

        if (match is null)
        {
            return new StoreAppProperties
            {
                Product = desired.Product,
                PackageId = desired.PackageId,
                EnsureLatest = desired.EnsureLatest,
                Installed = false,
            };
        }

        bool? updateAvailable = null;
        if (desired.EnsureLatest == true)
        {
            DscToolProcessResult updateResult = await processRunner.RunAsync(
                storeCli,
                ["update", desired.Product, "--format", "jsonl"],
                timeout: null,
                cancellationToken).ConfigureAwait(false);
            StoreCliParsedOutput parsedUpdate = StoreCliJsonlParser.ParseAndValidate(updateResult, "update");
            updateAvailable = HasPendingUpdate(parsedUpdate.Items);
        }

        return new StoreAppProperties
        {
            Product = desired.Product,
            PackageId = string.IsNullOrWhiteSpace(match.PackageId) ? desired.PackageId : match.PackageId,
            EnsureLatest = desired.EnsureLatest,
            Installed = true,
            Version = string.IsNullOrWhiteSpace(match.Version) ? null : match.Version,
            UpdateAvailable = updateAvailable,
        };
    }

    protected override async Task<DscResourceTestResult<StoreAppProperties>> TestCoreAsync(
        StoreAppProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        StoreAppProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        List<string> diff = [];
        if (actual.Installed != true)
        {
            diff.Add("installed");
        }
        else if (desired.EnsureLatest == true && actual.UpdateAvailable == true)
        {
            diff.Add("updateAvailable");
        }

        return new DscResourceTestResult<StoreAppProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<StoreAppProperties>> SetCoreAsync(
        StoreAppProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        StoreHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);

        DscResourceTestResult<StoreAppProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<StoreAppProperties>(test.ActualState, test.ActualState, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            StoreAppProperties simulated = new()
            {
                Product = desired.Product,
                PackageId = test.ActualState.PackageId ?? desired.PackageId,
                EnsureLatest = desired.EnsureLatest,
                Installed = true,
                Version = test.ActualState.Version,
                UpdateAvailable = desired.EnsureLatest == true ? false : null,
            };
            return new DscResourceSetResult<StoreAppProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        string storeCli = StoreHostFactory.ResolveStoreCli(processRunner)
            ?? throw new InvalidOperationException("store.exe CLI was not found on PATH.");

        if (test.ActualState.Installed != true)
        {
            DscToolProcessResult installResult = await processRunner.RunAsync(
                storeCli,
                ["install", desired.Product, "--format", "jsonl"],
                timeout: null,
                cancellationToken).ConfigureAwait(false);
            StoreCliJsonlParser.ParseAndValidate(installResult, "install");
        }
        else if (desired.EnsureLatest == true && test.ActualState.UpdateAvailable == true)
        {
            DscToolProcessResult updateResult = await processRunner.RunAsync(
                storeCli,
                ["update", desired.Product, "--apply", "--format", "jsonl"],
                timeout: null,
                cancellationToken).ConfigureAwait(false);
            StoreCliJsonlParser.ParseAndValidate(updateResult, "update --apply");
        }

        StoreAppProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<StoreAppProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override async Task<DscConfigurationDocument> ExportCoreAsync(
        StoreAppProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        StoreHostFactory.EnsureWindows(platform, ResourceType);

        string? storeCli = StoreHostFactory.ResolveStoreCli(processRunner);
        if (storeCli is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "store.exe CLI was not found on PATH; exporting 0 apps.", cancellationToken).ConfigureAwait(false);
            return new DscConfigurationDocument
            {
                Schema = StoreHostFactory.ExportDocumentSchemaUri,
                Resources = [],
            };
        }

        DscToolProcessResult listResult = await processRunner.RunAsync(
            storeCli,
            ["installed", "--format", "jsonl"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);
        StoreCliParsedOutput parsed = StoreCliJsonlParser.ParseAndValidate(listResult, "installed");

        List<DscConfigurationResource> resources = new(parsed.Items.Count);
        int index = 0;
        foreach (StoreCliItem item in parsed.Items)
        {
            string? product = !string.IsNullOrWhiteSpace(item.StoreId)
                ? item.StoreId
                : (!string.IsNullOrWhiteSpace(item.DisplayName) ? item.DisplayName : item.PackageId);
            if (string.IsNullOrWhiteSpace(product))
            {
                continue;
            }

            index++;
            string name = !string.IsNullOrWhiteSpace(item.PackageId)
                ? $"store-app-{item.PackageId}"
                : $"store-app-{index}";

            StoreAppResource resource = new()
            {
                Name = name,
                Properties = new StoreAppProperties
                {
                    Product = product,
                    PackageId = string.IsNullOrWhiteSpace(item.PackageId) ? null : item.PackageId,
                    Installed = true,
                    Version = string.IsNullOrWhiteSpace(item.Version) ? null : item.Version,
                },
            };

            resources.Add(DscConfigurationResource.FromResource(
                resource,
                ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppResource));
        }

        return new DscConfigurationDocument
        {
            Schema = StoreHostFactory.ExportDocumentSchemaUri,
            Resources = resources,
        };
    }

    private static void ValidateInput(StoreAppProperties desired)
    {
        StoreHostFactory.ValidateParameter(desired.Product, "product");
        if (desired.PackageId is not null)
        {
            StoreHostFactory.ValidateParameter(desired.PackageId, "packageId");
        }
    }
}