using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Store;

namespace Shmuelie.Dsc.Tools.Store;

internal sealed class StoreAppUpdatesHandler(IStorePlatform platform, IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<StoreAppUpdatesProperties>(
        ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesProperties)
{
    public override string ResourceType => StoreAppUpdatesResource.ResourceType;

    public override string CommandName => "app-updates";

    public override string Description => "Check and apply pending Microsoft Store app updates via store.exe updates.";

    public override IReadOnlyList<string> Tags => ["Windows", "MicrosoftStore", "Store", "Updates"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf;

    protected override async Task<StoreAppUpdatesProperties> GetCoreAsync(
        StoreAppUpdatesProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        StoreHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);

        string? storeCli = StoreHostFactory.ResolveStoreCli(processRunner);
        if (storeCli is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "store.exe CLI was not found on PATH; reporting upToDate=false.", cancellationToken).ConfigureAwait(false);
            return new StoreAppUpdatesProperties
            {
                Filter = desired.Filter,
                Apply = desired.Apply,
                UpToDate = false,
                PendingCount = 0,
                PendingApps = [],
            };
        }

        List<string> args = ["updates", "--format", "jsonl"];
        if (desired.Filter is not null)
        {
            args.Add("--filter");
            args.Add(desired.Filter);
        }

        DscToolProcessResult result = await processRunner.RunAsync(storeCli, args, timeout: null, cancellationToken).ConfigureAwait(false);
        StoreCliParsedOutput parsed = StoreCliJsonlParser.ParseAndValidate(result, "updates");

        List<string> pending = new(parsed.Items.Count);
        foreach (StoreCliItem item in parsed.Items)
        {
            string? id = !string.IsNullOrWhiteSpace(item.PackageId)
                ? item.PackageId
                : (!string.IsNullOrWhiteSpace(item.DisplayName) ? item.DisplayName : item.StoreId);
            if (!string.IsNullOrWhiteSpace(id))
            {
                pending.Add(id);
            }
        }

        return new StoreAppUpdatesProperties
        {
            Filter = desired.Filter,
            Apply = desired.Apply,
            UpToDate = pending.Count == 0,
            PendingCount = pending.Count,
            PendingApps = pending,
        };
    }

    protected override async Task<DscResourceTestResult<StoreAppUpdatesProperties>> TestCoreAsync(
        StoreAppUpdatesProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        StoreAppUpdatesProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.UpToDate == true;
        return new DscResourceTestResult<StoreAppUpdatesProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["upToDate"]);
    }

    protected override async Task<DscResourceSetResult<StoreAppUpdatesProperties>> SetCoreAsync(
        StoreAppUpdatesProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        StoreHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);

        DscResourceTestResult<StoreAppUpdatesProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool shouldApply = desired.Apply ?? true;
        if (test.InDesiredState || !shouldApply)
        {
            return new DscResourceSetResult<StoreAppUpdatesProperties>(test.ActualState, test.ActualState, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            StoreAppUpdatesProperties simulated = new()
            {
                Filter = desired.Filter,
                Apply = desired.Apply,
                UpToDate = true,
                PendingCount = 0,
                PendingApps = [],
            };
            return new DscResourceSetResult<StoreAppUpdatesProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        string storeCli = StoreHostFactory.ResolveStoreCli(processRunner)
            ?? throw new InvalidOperationException("store.exe CLI was not found on PATH.");

        List<string> args = ["updates", "--apply", "--format", "jsonl"];
        if (desired.Filter is not null)
        {
            args.Add("--filter");
            args.Add(desired.Filter);
        }

        DscToolProcessResult applyResult = await processRunner.RunAsync(storeCli, args, timeout: null, cancellationToken).ConfigureAwait(false);
        StoreCliParsedOutput parsed = StoreCliJsonlParser.ParseAndValidate(applyResult, "updates --apply");
        if (parsed.Completed?.Partial == true)
        {
            throw new InvalidOperationException(
                "store.exe 'updates --apply' reported a partial update run (some app updates did not complete).");
        }

        StoreAppUpdatesProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<StoreAppUpdatesProperties>(test.ActualState, after, test.DifferingProperties);
    }

    private static void ValidateInput(StoreAppUpdatesProperties desired)
    {
        if (desired.Filter is not null)
        {
            StoreHostFactory.ValidateParameter(desired.Filter, "filter");
        }
    }
}