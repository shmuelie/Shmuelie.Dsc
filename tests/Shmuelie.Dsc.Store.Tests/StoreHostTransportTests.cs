using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.Store;
using Shmuelie.Dsc.Tools.Store;

namespace Shmuelie.Dsc.Store.Tests;

public sealed class StoreHostTransportTests
{
    [Fact]
    public async Task ManifestPrint_DefaultsToCliAndSupportsDualTransportForBothStoreResources()
    {
        DscResourceHost host = StoreHostFactory.Create(new FakeStorePlatform(true), new FakeProcessRunner());
        StringWriter stdout = new();

        int exitCode = await host.RunAsync(["manifest", "print"], TextReader.Null, stdout, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exitCode);

        DscResourceManifestList? list = JsonSerializer.Deserialize(
            stdout.ToString(),
            DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Equal(2, list.Resources.Count);
        Assert.All(list.Resources, manifest =>
        {
            Assert.Null(manifest.JsonRpc);
            Assert.NotNull(manifest.Get);
            Assert.NotNull(manifest.Test);
            Assert.NotNull(manifest.Set);
            Assert.Contains(manifest.Set.Args!, static a => a is DscWhatIfCommandArgument { WhatIfArg: "--what-if" });
        });

        StringWriter bothOut = new();
        int bothExit = await host.RunAsync(["manifest", "print", "--transport", "both"], TextReader.Null, bothOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, bothExit);

        DscResourceManifestList? bothList = JsonSerializer.Deserialize(
            bothOut.ToString(),
            DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(bothList);
        Assert.Equal(2, bothList.Resources.Count);
        Assert.All(bothList.Resources, manifest =>
        {
            Assert.NotNull(manifest.JsonRpc);
            Assert.Equal("shmuelie-dsc-store", manifest.JsonRpc.Executable);
        });
    }

    [Fact]
    public async Task CliAndJsonRpc_AgreeOnStoreAppTest()
    {
        const string installedJsonl =
            """
            {"schemaVersion":1,"command":"installed","type":"item","data":{"storeId":"9N0DX20HK701","packageId":"Microsoft.WindowsTerminal_8wekyb3d8bbwe","displayName":"Windows Terminal","version":"1.22.10352.0","status":"Installed"}}
            {"schemaVersion":1,"command":"installed","type":"completed","data":{"status":"succeeded","count":1,"partial":false}}
            """;

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("store.exe", @"C:\WindowsApps\store.exe")
            .EnqueueResult(0, installedJsonl)
            .EnqueueResult(0, installedJsonl);

        DscResourceHost host = StoreHostFactory.Create(new FakeStorePlatform(true), runner);

        StringWriter cliOut = new();
        int cliExit = await host.RunAsync(
            ["app", "test"],
            new StringReader("""{"product":"9N0DX20HK701"}"""),
            cliOut,
            new StringWriter(),
            TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, cliExit);
        string[] lines = cliOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(2, lines.Length);
        Assert.Equal("[]", lines[1]);

        using AnonymousPipeServerStream clientToServerOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream clientToServerIn = new(PipeDirection.In, clientToServerOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream serverToClientOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream serverToClientIn = new(PipeDirection.In, serverToClientOut.ClientSafePipeHandle);

        DscJsonRpcServer server = host.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(clientToServerIn, serverToClientOut, TestContext.Current.CancellationToken);

        await using (DscJsonRpcClient client = new(serverToClientIn, clientToServerOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            DscTestResponse rpcTest = await client.ResourceTestAsync(
                StoreAppResource.ResourceType,
                new StoreAppProperties { Product = "9N0DX20HK701" },
                ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties,
                TestContext.Current.CancellationToken);
            Assert.True(rpcTest.InDesiredState);
            Assert.Empty(rpcTest.DifferingProperties);
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }

    [Fact]
    public void ProviderModels_RoundTripAndConvertToUntyped()
    {
        StoreAppResource app = new()
        {
            Name = "terminal",
            Properties = new StoreAppProperties
            {
                Product = "9N0DX20HK701",
                PackageId = "Microsoft.WindowsTerminal_8wekyb3d8bbwe",
                EnsureLatest = true,
                Installed = true,
                Version = "1.22.10352.0",
                UpdateAvailable = false,
            },
        };
        StoreAppUpdatesResource updates = new()
        {
            Name = "all-updates",
            Properties = new StoreAppUpdatesProperties
            {
                Filter = "Microsoft",
                Apply = true,
                UpToDate = false,
                PendingCount = 1,
                PendingApps = ["Microsoft.WindowsStore_8wekyb3d8bbwe"],
            },
        };

        Assert.Equal(app, JsonSerializer.Deserialize(
            JsonSerializer.Serialize(app, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppResource),
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppResource));
        Assert.Equal(updates, JsonSerializer.Deserialize(
            JsonSerializer.Serialize(updates, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesResource),
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesResource));

        DscConfigurationResource untyped = DscConfigurationResource.FromResource(
            app,
            ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppResource);
        Assert.Equal(StoreAppResource.ResourceType, untyped.Type);
    }
}