using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.PowerShell;
using Shmuelie.Dsc.Tools.PowerShell;

namespace Shmuelie.Dsc.PowerShell.Tests;

public sealed class PowerShellHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-ps-tests-" + Guid.NewGuid().ToString("N"));

    public PowerShellHandlerTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task PSResourceRepository_AbsentStoreIsReadOnly_RegisterReconcilePreserveDeleteExportAndWhatIf()
    {
        string storePath = Path.Combine(_root, "PSResourceGet", "PSResourceRepository.xml");
        DscResourceHost host = PowerShellHostFactory.Create(new FakeProcessRunner(), storePath);

        PSResourceRepositoryProperties desired = new()
        {
            Name = "azure-powershell",
            Uri = "https://packagefeedproxy.example.test/powershell/v3/index.json",
            Trusted = true,
            Priority = 50,
            ApiVersion = "V3",
            CredentialProvider = string.Empty,
        };
        string payload = JsonSerializer.Serialize(desired, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);

        // 1. Read-only get/test does NOT create PSResourceRepository.xml or default PSGallery
        StringWriter getOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "get"], new StringReader(payload), getOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"_exist\":false", getOut.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(storePath));

        // 2. WhatIf does not create file
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set", "--what-if"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(storePath));

        // 3. Set registers repo and test becomes idempotent
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.True(File.Exists(storePath));
        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "test"], new StringReader(payload), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 4. Introduce credentialProvider & priority drift, verify preserveExistingOptions keeps them
        PSResourceRepositoryStore store = new(storePath);
        store.Upsert(new PSResourceRepositoryEntry("azure-powershell", desired.Uri!, "V3", 60, true, "AzArtifacts"));

        string preservePayload = JsonSerializer.Serialize(
            desired with { PreserveExistingOptions = true },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        StringWriter preserveTest = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "test"], new StringReader(preservePayload), preserveTest, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", preserveTest.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 5. Reconcile drift when preserveExistingOptions=false (clears AzArtifacts -> None and restores priority 50)
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        PSResourceRepositoryEntry? reconciled = store.Find("azure-powershell");
        Assert.NotNull(reconciled);
        Assert.Equal(50, reconciled.Priority);
        Assert.Equal(string.Empty, reconciled.CredentialProvider);

        // 6. Export and Delete
        StringWriter exportOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "export"], TextReader.Null, exportOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("azure-powershell", exportOut.ToString(), StringComparison.Ordinal);

        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "delete"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Null(store.Find("azure-powershell"));
    }

    [Fact]
    public async Task SavePSResource_FastFilesystemTest_BatchedSaveWithGitHubToken_SkipGuards_AndWhatIf()
    {
        string storePath = Path.Combine(_root, "repos.xml");
        string modulesDir = Path.Combine(_root, "Modules");
        Directory.CreateDirectory(modulesDir);

        PSResourceRepositoryStore store = new(storePath);
        store.Upsert(new PSResourceRepositoryEntry("GitHubShmuelie", "https://nuget.pkg.github.com/shmuelie/index.json", "V3", 60, true, string.Empty));
        store.Upsert(new PSResourceRepositoryEntry("OfflineShare", Path.Combine(_root, "nonexistent-share"), "Local", 50, true, string.Empty));

        // Pre-populate ModuleA v1.2.0 on disk
        string modADir = Path.Combine(modulesDir, "ModuleA", "1.2.0");
        Directory.CreateDirectory(modADir);
        await File.WriteAllTextAsync(Path.Combine(modADir, "ModuleA.psd1"), "@{ ModuleVersion = '1.2.0' }", TestContext.Current.CancellationToken);

        // 1. Fast zero-PowerShell test passes when ModuleA meets minimumVersion
        FakeProcessRunner fastRunner = new();
        DscResourceHost fastHost = PowerShellHostFactory.Create(fastRunner, storePath);
        string fastPayload = JsonSerializer.Serialize(
            new SavePSResourceProperties { Path = modulesDir, Names = ["ModuleA"], Repository = "GitHubShmuelie", MinimumVersion = "1.0.0" },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
        StringWriter fastOut = new();
        Assert.Equal(DscHostExitCodes.Success, await fastHost.RunAsync(["save-ps-resource", "test"], new StringReader(fastPayload), fastOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", fastOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);
        Assert.Empty(fastRunner.Invocations);

        // 2. WhatIf on missing ModuleB makes no changes and invokes no pwsh
        SavePSResourceProperties batchProps = new()
        {
            Path = modulesDir,
            Names = ["ModuleA", "ModuleB"],
            Repository = "GitHubShmuelie",
            Prerelease = true,
            GitHubAuthUser = "shmuelie",
        };
        string batchPayload = JsonSerializer.Serialize(batchProps, ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
        Assert.Equal(DscHostExitCodes.Success, await fastHost.RunAsync(["save-ps-resource", "set", "--what-if"], new StringReader(batchPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Empty(fastRunner.Invocations);

        // 3. Actual set obtains gh token, invokes pwsh only for missing ModuleB, passes token via env var (not plaintext CLI arg), verifies .psd1 post-save
        FakeProcessRunner saveRunner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            .WithCommand("pwsh", "/usr/bin/pwsh")
            .EnqueueResult(0, "ghp_secret_test_token_12345\n")
            .EnqueueCallback((_, args) =>
            {
                string cmdArg = args[^1];
                Assert.DoesNotContain("ghp_secret_test_token_12345", cmdArg, StringComparison.Ordinal);
                Assert.DoesNotContain("ModuleA", cmdArg, StringComparison.Ordinal);
                Assert.Contains("ModuleB", cmdArg, StringComparison.Ordinal);
                Assert.Contains("Prerelease = $true", cmdArg, StringComparison.Ordinal);

                string modBDir = Path.Combine(modulesDir, "ModuleB", "0.5.0-beta1");
                Directory.CreateDirectory(modBDir);
                File.WriteAllText(Path.Combine(modBDir, "ModuleB.psd1"), "@{ ModuleVersion = '0.5.0' }");
                return new DscToolProcessResult(0, "", "", true);
            });
        DscResourceHost saveHost = PowerShellHostFactory.Create(saveRunner, storePath);
        StringWriter saveOut = new();
        Assert.Equal(DscHostExitCodes.Success, await saveHost.RunAsync(["save-ps-resource", "set"], new StringReader(batchPayload), saveOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"inSync\":true", saveOut.ToString(), StringComparison.Ordinal);

        // 4. skipIfUnauthenticated skips cleanly when gh fails
        FakeProcessRunner unauthRunner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            .EnqueueResult(1, "", "not logged in");
        DscResourceHost unauthHost = PowerShellHostFactory.Create(unauthRunner, storePath);
        string unauthPayload = JsonSerializer.Serialize(
            new SavePSResourceProperties
            {
                Path = modulesDir,
                Names = ["MissingPrivateMod"],
                Repository = "GitHubShmuelie",
                GitHubAuthUser = "shmuelie",
                SkipIfUnauthenticated = true,
            },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
        StringWriter unauthTestOut = new();
        Assert.Equal(DscHostExitCodes.Success, await unauthHost.RunAsync(["save-ps-resource", "test"], new StringReader(unauthPayload), unauthTestOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", unauthTestOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 5. skipIfUnreachable skips cleanly when local/UNC repo directory does not exist
        string unreachablePayload = JsonSerializer.Serialize(
            new SavePSResourceProperties
            {
                Path = modulesDir,
                Names = ["OfflineMod"],
                Repository = "OfflineShare",
                SkipIfUnreachable = true,
            },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
        StringWriter unreachableOut = new();
        Assert.Equal(DscHostExitCodes.Success, await fastHost.RunAsync(["save-ps-resource", "test"], new StringReader(unreachablePayload), unreachableOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", unreachableOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 6. JSON-RPC transport + model round-trip
        PSResourceRepositoryResource repoModel = new() { Name = "r", Properties = new PSResourceRepositoryProperties { Name = "PSGallery", Uri = "https://www.powershellgallery.com/api/v2", Trusted = true, Priority = 50, ApiVersion = "V2", Exist = true } };
        SavePSResourceResource saveModel = new() { Name = "s", Properties = batchProps };
        Assert.Equal(repoModel, JsonSerializer.Deserialize(JsonSerializer.Serialize(repoModel, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryResource), ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryResource));
        Assert.Equal(saveModel, JsonSerializer.Deserialize(JsonSerializer.Serialize(saveModel, ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceResource), ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceResource));

        using AnonymousPipeServerStream c2sOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream c2sIn = new(PipeDirection.In, c2sOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream s2cOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream s2cIn = new(PipeDirection.In, s2cOut.ClientSafePipeHandle);

        DscJsonRpcServer server = fastHost.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(c2sIn, s2cOut, TestContext.Current.CancellationToken);
        await using (DscJsonRpcClient client = new(s2cIn, c2sOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            DscTestResponse rpcTest = await client.ResourceTestAsync(
                SavePSResourceResource.ResourceType,
                new SavePSResourceProperties { Path = modulesDir, Names = ["ModuleA"], Repository = "GitHubShmuelie" },
                ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties,
                TestContext.Current.CancellationToken);
            Assert.True(rpcTest.InDesiredState);
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }
}