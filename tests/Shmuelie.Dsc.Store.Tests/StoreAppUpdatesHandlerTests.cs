using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Store;
using Shmuelie.Dsc.Tools.Store;

namespace Shmuelie.Dsc.Store.Tests;

public sealed class StoreAppUpdatesHandlerTests
{
    private static readonly DscResourceContext ActualContext = new(
        StoreAppUpdatesResource.ResourceType,
        DscExecutionKind.Actual,
        (_, _, _) => Task.CompletedTask,
        (_, _, _) => Task.CompletedTask);

    private static readonly DscResourceContext WhatIfContext = new(
        StoreAppUpdatesResource.ResourceType,
        DscExecutionKind.WhatIf,
        (_, _, _) => Task.CompletedTask,
        (_, _, _) => Task.CompletedTask);

    private const string OnePendingUpdateJsonl =
        """
        {"schemaVersion":1,"command":"updates","type":"item","data":{"storeId":null,"packageId":"Microsoft.WindowsStore_8wekyb3d8bbwe","displayName":"Microsoft Store","publisher":"Microsoft Corporation","version":"22612.1223.0.0","status":"StoreUpdateAvailable"}}
        {"schemaVersion":1,"command":"updates","type":"completed","data":{"status":"succeeded","count":1,"partial":false}}
        """;

    private const string ZeroUpdatesJsonl =
        """{"schemaVersion":1,"command":"updates","type":"completed","data":{"status":"succeeded","count":0,"partial":false}}""";

    [Fact]
    public async Task PendingUpdates_WithFilter_AppliesAndRequeries()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("store.exe", @"C:\WindowsApps\store.exe")
            .EnqueueResult(0, OnePendingUpdateJsonl)
            .EnqueueResult(0, """{"schemaVersion":1,"command":"updates","type":"completed","data":{"status":"succeeded","count":1,"partial":false}}""")
            .EnqueueResult(0, ZeroUpdatesJsonl);

        StoreAppUpdatesHandler handler = new(new FakeStorePlatform(true), runner);
        JsonElement input = JsonSerializer.SerializeToElement(
            new StoreAppUpdatesProperties { Filter = "Microsoft" },
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesProperties);

        DscSetResponse response = await handler.SetAsync(input, ActualContext, TestContext.Current.CancellationToken);
        Assert.False(response.BeforeState.GetProperty("upToDate").GetBoolean());
        Assert.Equal(1, response.BeforeState.GetProperty("pendingCount").GetInt32());
        Assert.True(response.AfterState.GetProperty("upToDate").GetBoolean());
        Assert.Equal(0, response.AfterState.GetProperty("pendingCount").GetInt32());
        Assert.Equal(["upToDate"], response.ChangedProperties);

        Assert.Equal(["updates", "--format", "jsonl", "--filter", "Microsoft"], runner.Invocations[0].Arguments);
        Assert.Equal(["updates", "--apply", "--format", "jsonl", "--filter", "Microsoft"], runner.Invocations[1].Arguments);
        Assert.Equal(["updates", "--format", "jsonl", "--filter", "Microsoft"], runner.Invocations[2].Arguments);
    }

    [Fact]
    public async Task ApplyFalse_AndWhatIf_DoNotRunApply()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("store.exe", @"C:\WindowsApps\store.exe")
            .EnqueueResult(0, OnePendingUpdateJsonl)
            .EnqueueResult(0, OnePendingUpdateJsonl);

        StoreAppUpdatesHandler handler = new(new FakeStorePlatform(true), runner);

        JsonElement auditOnly = JsonSerializer.SerializeToElement(
            new StoreAppUpdatesProperties { Apply = false },
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesProperties);
        DscSetResponse auditResult = await handler.SetAsync(auditOnly, ActualContext, TestContext.Current.CancellationToken);
        Assert.Empty(auditResult.ChangedProperties!);
        Assert.Single(runner.Invocations);

        JsonElement applyTrue = JsonSerializer.SerializeToElement(
            new StoreAppUpdatesProperties(),
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesProperties);
        DscSetResponse whatIfResult = await handler.SetAsync(applyTrue, WhatIfContext, TestContext.Current.CancellationToken);
        Assert.True(whatIfResult.AfterState.GetProperty("upToDate").GetBoolean());
        Assert.Equal(["upToDate"], whatIfResult.ChangedProperties);
        Assert.Equal(2, runner.Invocations.Count);
    }

    [Fact]
    public async Task PartialUpdateCompletion_Throws()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("store.exe", @"C:\WindowsApps\store.exe")
            .EnqueueResult(0, OnePendingUpdateJsonl)
            .EnqueueResult(0, """{"schemaVersion":1,"command":"updates","type":"completed","data":{"status":"succeeded","count":1,"partial":true}}""");

        StoreAppUpdatesHandler handler = new(new FakeStorePlatform(true), runner);
        JsonElement input = JsonSerializer.SerializeToElement(
            new StoreAppUpdatesProperties(),
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesProperties);

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.SetAsync(input, ActualContext, TestContext.Current.CancellationToken));
        Assert.Contains("partial", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task NonWindows_ThrowsUnsupported()
    {
        StoreAppUpdatesHandler handler = new(new FakeStorePlatform(false), new FakeProcessRunner());
        JsonElement input = JsonSerializer.SerializeToElement(
            new StoreAppUpdatesProperties(),
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesProperties);

        await Assert.ThrowsAsync<DscResourceUnsupportedException>(() =>
            handler.TestAsync(input, ActualContext, TestContext.Current.CancellationToken));
    }
}