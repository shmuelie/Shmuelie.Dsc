using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Store;
using Shmuelie.Dsc.Tools.Store;

namespace Shmuelie.Dsc.Store.Tests;

public sealed class StoreAppHandlerTests
{
    private static readonly DscResourceContext ActualContext = new(
        StoreAppResource.ResourceType,
        DscExecutionKind.Actual,
        (_, _, _) => Task.CompletedTask,
        (_, _, _) => Task.CompletedTask);

    private static readonly DscResourceContext WhatIfContext = new(
        StoreAppResource.ResourceType,
        DscExecutionKind.WhatIf,
        (_, _, _) => Task.CompletedTask,
        (_, _, _) => Task.CompletedTask);

    private const string TerminalInstalledJsonl =
        """
        {"schemaVersion":1,"command":"installed","type":"item","data":{"storeId":"9N0DX20HK701","packageId":"Microsoft.WindowsTerminal_8wekyb3d8bbwe","displayName":"Windows Terminal","publisher":"Microsoft Corporation","version":"1.22.10352.0","status":"Installed"}}
        {"schemaVersion":1,"command":"installed","type":"completed","data":{"status":"succeeded","count":1,"partial":false}}
        """;

    private const string EmptyInstalledJsonl =
        """{"schemaVersion":1,"command":"installed","type":"completed","data":{"status":"succeeded","count":0,"partial":false}}""";

    [Fact]
    public async Task InstallAbsentApp_RunsStoreInstallAndRequeriesState()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("store.exe", @"C:\WindowsApps\store.exe")
            .EnqueueResult(0, EmptyInstalledJsonl)
            .EnqueueResult(0, """{"schemaVersion":1,"command":"install","type":"completed","data":{"status":"succeeded","count":1,"partial":false}}""")
            .EnqueueResult(0, TerminalInstalledJsonl);

        StoreAppHandler handler = new(new FakeStorePlatform(true), runner);
        JsonElement input = JsonSerializer.SerializeToElement(
            new StoreAppProperties { Product = "9N0DX20HK701", PackageId = "Microsoft.WindowsTerminal_8wekyb3d8bbwe" },
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties);

        DscSetResponse response = await handler.SetAsync(input, ActualContext, TestContext.Current.CancellationToken);
        Assert.False(response.BeforeState.GetProperty("installed").GetBoolean());
        Assert.True(response.AfterState.GetProperty("installed").GetBoolean());
        Assert.Equal("1.22.10352.0", response.AfterState.GetProperty("version").GetString());
        Assert.Equal(["installed"], response.ChangedProperties);

        Assert.Equal(3, runner.Invocations.Count);
        Assert.Equal(["installed", "--format", "jsonl"], runner.Invocations[0].Arguments);
        Assert.Equal(["install", "9N0DX20HK701", "--format", "jsonl"], runner.Invocations[1].Arguments);
        Assert.Equal(["installed", "--format", "jsonl"], runner.Invocations[2].Arguments);
    }

    [Fact]
    public async Task EnsureLatest_ChecksAndAppliesUpdateWhenAvailable()
    {
        const string updateAvailableJsonl =
            """
            {"schemaVersion":1,"command":"update","type":"item","data":{"storeId":"9N0DX20HK701","packageId":"Microsoft.WindowsTerminal_8wekyb3d8bbwe","displayName":"Windows Terminal","version":"1.22.10352.0","status":"StoreUpdateAvailable"}}
            {"schemaVersion":1,"command":"update","type":"completed","data":{"status":"succeeded","count":1,"partial":false}}
            """;
        const string noUpdateJsonl =
            """{"schemaVersion":1,"command":"update","type":"completed","data":{"status":"succeeded","count":0,"partial":false}}""";
        const string updatedInstalledJsonl =
            """
            {"schemaVersion":1,"command":"installed","type":"item","data":{"storeId":"9N0DX20HK701","packageId":"Microsoft.WindowsTerminal_8wekyb3d8bbwe","displayName":"Windows Terminal","version":"1.23.10000.0","status":"Installed"}}
            {"schemaVersion":1,"command":"installed","type":"completed","data":{"status":"succeeded","count":1,"partial":false}}
            """;

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("store.exe", @"C:\WindowsApps\store.exe")
            .EnqueueResult(0, TerminalInstalledJsonl)
            .EnqueueResult(0, updateAvailableJsonl)
            .EnqueueResult(0, """{"schemaVersion":1,"command":"update","type":"completed","data":{"status":"succeeded","count":1,"partial":false}}""")
            .EnqueueResult(0, updatedInstalledJsonl)
            .EnqueueResult(0, noUpdateJsonl);

        StoreAppHandler handler = new(new FakeStorePlatform(true), runner);
        JsonElement input = JsonSerializer.SerializeToElement(
            new StoreAppProperties { Product = "9N0DX20HK701", EnsureLatest = true },
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties);

        DscSetResponse response = await handler.SetAsync(input, ActualContext, TestContext.Current.CancellationToken);
        Assert.True(response.BeforeState.GetProperty("updateAvailable").GetBoolean());
        Assert.False(response.AfterState.GetProperty("updateAvailable").GetBoolean());
        Assert.Equal("1.23.10000.0", response.AfterState.GetProperty("version").GetString());
        Assert.Equal(["updateAvailable"], response.ChangedProperties);
        Assert.Equal(["update", "9N0DX20HK701", "--apply", "--format", "jsonl"], runner.Invocations[2].Arguments);
    }

    [Fact]
    public async Task WhatIf_DoesNotInvokeInstallOrUpdate()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("store.exe", @"C:\WindowsApps\store.exe")
            .EnqueueResult(0, EmptyInstalledJsonl);

        StoreAppHandler handler = new(new FakeStorePlatform(true), runner);
        JsonElement input = JsonSerializer.SerializeToElement(
            new StoreAppProperties { Product = "Windows Terminal", EnsureLatest = true },
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties);

        DscSetResponse whatIf = await handler.SetAsync(input, WhatIfContext, TestContext.Current.CancellationToken);
        Assert.False(whatIf.BeforeState.GetProperty("installed").GetBoolean());
        Assert.True(whatIf.AfterState.GetProperty("installed").GetBoolean());
        Assert.False(whatIf.AfterState.GetProperty("updateAvailable").GetBoolean());
        Assert.Equal(["installed"], whatIf.ChangedProperties);
        Assert.Single(runner.Invocations);
    }

    [Fact]
    public async Task Export_EmitsAllInstalledStoreApps()
    {
        const string multiInstalled =
            """
            {"schemaVersion":1,"command":"installed","type":"item","data":{"storeId":"9N0DX20HK701","packageId":"Microsoft.WindowsTerminal_8wekyb3d8bbwe","displayName":"Windows Terminal","version":"1.22.10352.0","status":"Installed"}}
            {"schemaVersion":1,"command":"installed","type":"item","data":{"storeId":null,"packageId":"Microsoft.DesktopAppInstaller_8wekyb3d8bbwe","displayName":"App Installer","version":"1.31.70.0","status":"Installed"}}
            {"schemaVersion":1,"command":"installed","type":"completed","data":{"status":"succeeded","count":2,"partial":false}}
            """;

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("store.exe", @"C:\WindowsApps\store.exe")
            .EnqueueResult(0, multiInstalled);

        StoreAppHandler handler = new(new FakeStorePlatform(true), runner);
        DscConfigurationDocument exported = await handler.ExportAsync(null, ActualContext, TestContext.Current.CancellationToken);

        Assert.Equal(2, exported.Resources.Count);
        Assert.Equal("9N0DX20HK701", exported.Resources[0].Properties!.Value.GetProperty("product").GetString());
        Assert.Equal("App Installer", exported.Resources[1].Properties!.Value.GetProperty("product").GetString());
        Assert.Equal("Microsoft.DesktopAppInstaller_8wekyb3d8bbwe", exported.Resources[1].Properties!.Value.GetProperty("packageId").GetString());
    }

    [Fact]
    public async Task MissingCli_NonWindows_AndUnsupportedFormatOption_HandledCleanly()
    {
        FakeProcessRunner missingRunner = new();
        StoreAppHandler missingHandler = new(new FakeStorePlatform(true), missingRunner);
        JsonElement input = JsonSerializer.SerializeToElement(
            new StoreAppProperties { Product = "9N0DX20HK701" },
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties);

        DscGetResponse absent = await missingHandler.GetAsync(input, ActualContext, TestContext.Current.CancellationToken);
        Assert.False(absent.ActualState.GetProperty("installed").GetBoolean());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            missingHandler.SetAsync(input, ActualContext, TestContext.Current.CancellationToken));

        StoreAppHandler linuxHandler = new(new FakeStorePlatform(false), new FakeProcessRunner());
        await Assert.ThrowsAsync<DscResourceUnsupportedException>(() =>
            linuxHandler.GetAsync(input, ActualContext, TestContext.Current.CancellationToken));

        FakeProcessRunner oldStoreRunner = new FakeProcessRunner()
            .WithCommand("store.exe", @"C:\WindowsApps\store.exe")
            .EnqueueResult(2, "", "Unknown parameter(s): format");
        StoreAppHandler oldStoreHandler = new(new FakeStorePlatform(true), oldStoreRunner);
        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            oldStoreHandler.GetAsync(input, ActualContext, TestContext.Current.CancellationToken));
        Assert.Contains("--format jsonl", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectsFlagLikeProductOrPackageId()
    {
        StoreAppHandler handler = new(new FakeStorePlatform(true), new FakeProcessRunner());
        JsonElement bad = JsonSerializer.SerializeToElement(
            new StoreAppProperties { Product = "--help" },
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties);

        await Assert.ThrowsAsync<DscResourceInputException>(() =>
            handler.GetAsync(bad, ActualContext, TestContext.Current.CancellationToken));
    }
}