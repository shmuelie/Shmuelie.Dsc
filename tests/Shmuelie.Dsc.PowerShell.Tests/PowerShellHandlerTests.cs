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

    [Theory]
    [InlineData(@"C:\Modules", "file:///C:/Modules", true)]
    [InlineData(@"c:\Modules\", "file:///C:/Modules", true)]
    [InlineData("c:/Modules/Sub/", "file:///C:/Modules/Sub", true)]
    [InlineData("file:///c:/modules/", @"C:\Modules", true)]
    [InlineData(@"C:\", "file:///C:/", true)]
    [InlineData(@"\\Server\Share\Repo\", "file://server/share/repo", true)]
    [InlineData(@"\\SERVER\Share\Repo", "file://server/Share/Repo/", true)]
    [InlineData("file://localhost/c:/Modules/", @"C:\Modules", true)]
    [InlineData("HTTPS://Example.COM/Feed/V3/", "https://example.com/Feed/V3", true)]
    [InlineData("https://example.com/Feed/V3", "https://example.com/feed/v3", false)]
    [InlineData("https://example.com/api?v=1", "https://example.com/api?v=2", false)]
    public void PSResourceRepositoryStore_UriNormalizationAndEquivalence_MatchesExpected(string left, string right, bool expectedEqual)
    {
        Assert.Equal(expectedEqual, PSResourceRepositoryStore.AreUrisEquivalent(left, right));
        Assert.Equal(expectedEqual, PSResourceRepositoryStore.AreUrisEquivalent(right, left));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("relative/path")]
    [InlineData(@"C:relative\path")]
    [InlineData(@"\\serveronly")]
    [InlineData("http://")]
    [InlineData("not a uri")]
    public void PSResourceRepositoryStore_InvalidUris_AreRejected(string invalidUri)
    {
        Assert.False(PSResourceRepositoryStore.TryNormalizeUriForComparison(invalidUri, out _, out _));
    }

    [Fact]
    public async Task PSResourceRepository_EquivalentLocalAndUncUris_ReportZeroDrift_AndRejectInvalidUri()
    {
        string storePath = Path.Combine(_root, "uri-repos.xml");
        PSResourceRepositoryStore store = new(storePath);
        store.Upsert(new PSResourceRepositoryEntry("LocalRepo", "file:///C:/Modules/", "Local", 50, true, string.Empty));
        store.Upsert(new PSResourceRepositoryEntry("UncRepo", "file://fileserver/shares/psmodules", "Local", 50, true, string.Empty));
        store.Upsert(new PSResourceRepositoryEntry("HttpRepo", "https://feed.example.test/Api/V3/", "V3", 50, true, string.Empty));

        DscResourceHost host = PowerShellHostFactory.Create(new FakeProcessRunner(), storePath);

        // Local Windows path matches stored file:///C:/Modules/ with zero drift
        string localPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "LocalRepo", Uri = @"c:\modules", Trusted = true, ApiVersion = "Local" },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        StringWriter localTestOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "test"], new StringReader(localPayload), localTestOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", localTestOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // UNC path matches stored file://fileserver/shares/psmodules with zero drift
        string uncPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "UncRepo", Uri = @"\\FILESERVER\Shares\PSModules\", Trusted = true, ApiVersion = "Local" },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        StringWriter uncTestOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "test"], new StringReader(uncPayload), uncTestOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", uncTestOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // HTTP/HTTPS distinct path casing reports drift
        string httpDriftPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "HttpRepo", Uri = "https://feed.example.test/api/v3", Trusted = true, ApiVersion = "V3" },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        StringWriter httpTestOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "test"], new StringReader(httpDriftPayload), httpTestOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[\"uri\"]", httpTestOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // Invalid URI fails input validation with exit code 2
        string badPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "BadRepo", Uri = "relative/modules" },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        int badExit = await host.RunAsync(["ps-resource-repository", "test"], new StringReader(badPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.InvalidInput, badExit);
    }

    [Fact]
    public async Task PSResourceRepositoryList_BatchedGetTestSetWhatIfValidationAndJsonRpc()
    {
        string storePath = Path.Combine(_root, "batch-repos.xml");
        PSResourceRepositoryStore store = new(storePath);
        store.Upsert(new PSResourceRepositoryEntry("RepoExisting", "file:///C:/Modules", "Local", 60, true, "AzArtifacts"));
        store.Upsert(new PSResourceRepositoryEntry("RepoToRemove", "https://obsolete.example.test/v3/index.json", "V3", 50, true, string.Empty));

        PSResourceRepositoryListHandler directHandler = new(store);
        DscResourceHost host = new DscResourceHostBuilder(PowerShellHostFactory.ExecutableName, "1.6.0")
            .AddResource(directHandler)
            .Build();

        PSResourceRepositoryListProperties batch = new()
        {
            Repositories =
            [
                new PSResourceRepositoryProperties
                {
                    Name = "RepoExisting",
                    Uri = @"c:\modules\",
                    Trusted = true,
                    ApiVersion = "Local",
                    Priority = 40,
                    CredentialProvider = string.Empty,
                    PreserveExistingOptions = false,
                },
                new PSResourceRepositoryProperties
                {
                    Name = "RepoNew",
                    Uri = "https://nuget.example.test/v3/index.json",
                    Trusted = true,
                    Priority = 25,
                    ApiVersion = "V3",
                },
                new PSResourceRepositoryProperties
                {
                    Name = "RepoToRemove",
                    Exist = false,
                },
            ],
        };
        string payload = JsonSerializer.Serialize(batch, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties);

        // 1. Single XML read on test reports all three drifted in declared order
        int readsBeforeTest = store.ReadCount;
        int writesBeforeTest = store.WriteCount;
        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository-list", "test"], new StringReader(payload), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(readsBeforeTest + 1, store.ReadCount);
        Assert.Equal(writesBeforeTest, store.WriteCount);

        string[] testLines = testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        PSResourceRepositoryListProperties? testState = JsonSerializer.Deserialize(testLines[0], ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties);
        Assert.NotNull(testState);
        Assert.False(testState.InSync);
        Assert.Equal(["RepoExisting", "RepoNew", "RepoToRemove"], testState.DriftedRepositories);
        Assert.Equal("[\"repositories\"]", testLines[1]);

        // 2. WhatIf makes zero writes and returns simulated compliant state
        StringWriter whatIfOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository-list", "set", "--what-if"], new StringReader(payload), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(writesBeforeTest, store.WriteCount);
        Assert.Contains("\"inSync\":true", whatIfOut.ToString(), StringComparison.Ordinal);

        // 3. Actual set reconciles all drifted entries in a single write pass
        int writesBeforeSet = store.WriteCount;
        StringWriter setOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository-list", "set"], new StringReader(payload), setOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(writesBeforeSet + 1, store.WriteCount);

        PSResourceRepositoryEntry? updatedExisting = store.Find("RepoExisting");
        Assert.NotNull(updatedExisting);
        Assert.Equal(40, updatedExisting.Priority);
        Assert.Equal(string.Empty, updatedExisting.CredentialProvider);
        Assert.NotNull(store.Find("RepoNew"));
        Assert.Null(store.Find("RepoToRemove"));

        // 4. Subsequent test & set short-circuit as compliant with zero writes
        int writesAfterSet = store.WriteCount;
        StringWriter noopTestOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository-list", "test"], new StringReader(payload), noopTestOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", noopTestOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        StringWriter noopSetOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository-list", "set"], new StringReader(payload), noopSetOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(writesAfterSet, store.WriteCount);

        // 5. preserveExistingOptions keeps drifted priority & credentialProvider compliant
        store.Upsert(new PSResourceRepositoryEntry("RepoExisting", @"c:\modules\", "Local", 88, true, "AzArtifacts"));
        PSResourceRepositoryListProperties preservedBatch = batch with
        {
            Repositories = [batch.Repositories[0] with { PreserveExistingOptions = true }, batch.Repositories[1], batch.Repositories[2]],
        };
        string preservedPayload = JsonSerializer.Serialize(preservedBatch, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties);
        StringWriter preservedTestOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository-list", "test"], new StringReader(preservedPayload), preservedTestOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", preservedTestOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 6. Validation errors fail cleanly with InvalidInput
        string dupPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryListProperties
            {
                Repositories =
                [
                    new PSResourceRepositoryProperties { Name = "Dup", Uri = "https://a.example.test/v3/index.json" },
                    new PSResourceRepositoryProperties { Name = "dup", Uri = "https://b.example.test/v3/index.json" },
                ],
            },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties);
        Assert.Equal(DscHostExitCodes.InvalidInput, await host.RunAsync(["ps-resource-repository-list", "test"], new StringReader(dupPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        string badPriorityPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryListProperties
            {
                Repositories = [new PSResourceRepositoryProperties { Name = "BadPrio", Uri = "https://a.example.test/v3/index.json", Priority = 101 }],
            },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties);
        Assert.Equal(DscHostExitCodes.InvalidInput, await host.RunAsync(["ps-resource-repository-list", "test"], new StringReader(badPriorityPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        // 7. JSON-RPC 2.0 round-trip
        using AnonymousPipeServerStream c2sOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream c2sIn = new(PipeDirection.In, c2sOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream s2cOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream s2cIn = new(PipeDirection.In, s2cOut.ClientSafePipeHandle);

        DscJsonRpcServer server = host.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(c2sIn, s2cOut, TestContext.Current.CancellationToken);
        await using (DscJsonRpcClient client = new(s2cIn, c2sOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            DscTestResponse rpcTest = await client.ResourceTestAsync(
                PSResourceRepositoryListResource.ResourceType,
                preservedBatch,
                ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties,
                TestContext.Current.CancellationToken);
            Assert.True(rpcTest.InDesiredState);
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }

    [Theory]
    [InlineData("https://pkgs.dev.azure.com/contoso/_packaging/feed/nuget/v3/index.json", "AzArtifacts")]
    [InlineData("HTTPS://PKGS.DEV.AZURE.COM./contoso/_packaging/feed/nuget/v3/index.json", "AzArtifacts")]
    [InlineData("https://contoso.pkgs.visualstudio.com/_packaging/feed/nuget/v3/index.json", "AzArtifacts")]
    [InlineData("https://Contoso.PKGS.VisualStudio.com/DefaultCollection/_packaging/feed/nuget/v3/index.json", "AzArtifacts")]
    [InlineData("https://www.powershellgallery.com/api/v2", "")]
    [InlineData("https://nuget.pkg.github.com/shmuelie/index.json", "")]
    [InlineData("https://packagefeedproxy.example.test/powershell/v3/index.json", "")]
    [InlineData("https://pkgs.dev.azure.com.evil.test/feed/v3/index.json", "")]
    [InlineData("https://evil.test/pkgs.dev.azure.com/feed/v3/index.json", "")]
    [InlineData("https://pkgs.visualstudio.com/_packaging/feed/nuget/v3/index.json", "")]
    [InlineData("https://evilpkgs.visualstudio.com/_packaging/feed/nuget/v3/index.json", "")]
    [InlineData(@"C:\Modules", "")]
    [InlineData(@"\\fileserver\shares\psmodules", "")]
    [InlineData("file:///C:/Modules", "")]
    public void PSResourceRepository_InferCredentialProvider_MatchesAzureArtifactsHostsOnly(string uri, string expected)
    {
        Assert.Equal(expected, PSResourceRepositoryHandler.InferCredentialProvider(uri));
    }

    [Fact]
    public async Task PSResourceRepository_AzureArtifactsInference_ExplicitOverride_ExistingPreservation_AndBatchList()
    {
        string storePath = Path.Combine(_root, "az-artifacts-repos.xml");
        DscResourceHost host = PowerShellHostFactory.Create(new FakeProcessRunner(), storePath);
        PSResourceRepositoryStore store = new(storePath);

        string devAzureFeed = "https://pkgs.dev.azure.com/contoso/_packaging/internal/nuget/v3/index.json";
        string vsFeed = "https://contoso.pkgs.visualstudio.com/_packaging/internal/nuget/v3/index.json";

        // 1. New pkgs.dev.azure.com registration with omitted credentialProvider infers AzArtifacts (including WhatIf & idempotent test)
        string devAzurePayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "AzDevFeed", Uri = devAzureFeed, Trusted = true },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);

        StringWriter whatIfOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set", "--what-if"], new StringReader(devAzurePayload), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"credentialProvider\":\"AzArtifacts\"", whatIfOut.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(storePath));

        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set"], new StringReader(devAzurePayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("AzArtifacts", store.Find("AzDevFeed")?.CredentialProvider);
        string xml = await File.ReadAllTextAsync(storePath, TestContext.Current.CancellationToken);
        Assert.Contains("Name=\"AzDevFeed\"", xml, StringComparison.Ordinal);
        Assert.Contains("CredentialProvider=\"AzArtifacts\"", xml, StringComparison.Ordinal);

        StringWriter idempotentTest = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "test"], new StringReader(devAzurePayload), idempotentTest, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", idempotentTest.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 2. New *.pkgs.visualstudio.com registration with omitted credentialProvider infers AzArtifacts
        string vsPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "AzVsFeed", Uri = vsFeed, Trusted = true },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set"], new StringReader(vsPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("AzArtifacts", store.Find("AzVsFeed")?.CredentialProvider);

        // 3. Explicit "" or "None" overrides inference and writes CredentialProvider="None"
        string explicitEmptyPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "AzOptOutEmpty", Uri = devAzureFeed, CredentialProvider = string.Empty },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set"], new StringReader(explicitEmptyPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(string.Empty, store.Find("AzOptOutEmpty")?.CredentialProvider);

        string explicitNonePayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "AzOptOutNone", Uri = vsFeed, CredentialProvider = "None" },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set"], new StringReader(explicitNonePayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(string.Empty, store.Find("AzOptOutNone")?.CredentialProvider);

        // 4. Non-Azure Artifacts URI with omitted credentialProvider writes CredentialProvider="None"
        string galleryPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "PSGalleryMirror", Uri = "https://www.powershellgallery.com/api/v2" },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set"], new StringReader(galleryPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(string.Empty, store.Find("PSGalleryMirror")?.CredentialProvider);

        // 5. Updating an existing Azure Artifacts repo with omitted credentialProvider preserves its existing CredentialProvider="None"
        store.Upsert(new PSResourceRepositoryEntry("ExistingAzNone", devAzureFeed, "V3", 50, false, string.Empty));
        string updateExistingPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryProperties { Name = "ExistingAzNone", Uri = devAzureFeed, Trusted = true },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository", "set"], new StringReader(updateExistingPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        PSResourceRepositoryEntry? updated = store.Find("ExistingAzNone");
        Assert.NotNull(updated);
        Assert.True(updated.Trusted);
        Assert.Equal(string.Empty, updated.CredentialProvider);

        // 6. Batch ps-resource-repository-list shares the same inference and override behavior
        string batchPayload = JsonSerializer.Serialize(
            new PSResourceRepositoryListProperties
            {
                Repositories =
                [
                    new PSResourceRepositoryProperties { Name = "BatchAzInferred", Uri = devAzureFeed },
                    new PSResourceRepositoryProperties { Name = "BatchAzOptOut", Uri = devAzureFeed, CredentialProvider = "None" },
                    new PSResourceRepositoryProperties { Name = "BatchProxy", Uri = "https://packagefeedproxy.example.test/powershell/v3/index.json" },
                ],
            },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["ps-resource-repository-list", "set"], new StringReader(batchPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("AzArtifacts", store.Find("BatchAzInferred")?.CredentialProvider);
        Assert.Equal(string.Empty, store.Find("BatchAzOptOut")?.CredentialProvider);
        Assert.Equal(string.Empty, store.Find("BatchProxy")?.CredentialProvider);

        string finalXml = await File.ReadAllTextAsync(storePath, TestContext.Current.CancellationToken);
        Assert.Contains("Name=\"AzOptOutEmpty\"", finalXml, StringComparison.Ordinal);
        Assert.Contains("Name=\"AzOptOutNone\"", finalXml, StringComparison.Ordinal);
        Assert.Contains("CredentialProvider=\"None\"", finalXml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavePSResource_ExactVersion_IncludeXml_ManifestValidation_FlatLayout_AndMissingModules()
    {
        string storePath = Path.Combine(_root, "save-parity-repos.xml");
        string modulesDir = Path.Combine(_root, "ModulesParity");
        Directory.CreateDirectory(modulesDir);

        // 1. Flat layout (<path>/<name>/<name>.psd1) accepted when unversioned, rejected when exact version or minimumVersion specified
        string flatDir = Path.Combine(modulesDir, "FlatMod");
        Directory.CreateDirectory(flatDir);
        await File.WriteAllTextAsync(Path.Combine(flatDir, "FlatMod.psm1"), "function Get-Flat {}", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(flatDir, "FlatMod.psd1"),
            """
            @{
                ModuleVersion = '1.0'
                RootModule = 'FlatMod.psm1'
                RequiredAssemblies = @('System.Xml.Linq')
            }
            """,
            TestContext.Current.CancellationToken);

        Assert.True(SavePSResourceHandler.IsModuleSatisfiedOnDisk(modulesDir, "FlatMod", null, false, null));
        Assert.False(SavePSResourceHandler.IsModuleSatisfiedOnDisk(modulesDir, "FlatMod", "1.0.0", false, null));
        Assert.False(SavePSResourceHandler.IsModuleSatisfiedOnDisk(modulesDir, "FlatMod", null, false, "1.0.0"));

        // 2. Versioned layout validates ModuleVersion (omitted patch/rev treated as 0) + local files + blocks path traversal
        string goodDir = Path.Combine(modulesDir, "GoodMod", "2.1.0");
        Directory.CreateDirectory(Path.Combine(goodDir, "lib"));
        await File.WriteAllTextAsync(Path.Combine(goodDir, "GoodMod.psm1"), "function Get-Good {}", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(goodDir, "init.ps1"), "# init", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(goodDir, "types.ps1xml"), "<Types />", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(goodDir, "formats.ps1xml"), "<Configuration />", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(goodDir, "nested.psm1"), "# nested", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(goodDir, "lib", "helper.dll"), "MZ", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(goodDir, "GoodMod.psd1"),
            """
            @{
                # Leading comment
                ModuleVersion = '2.1'
                RootModule = 'GoodMod'
                ScriptsToProcess = @('init.ps1')
                TypesToProcess = 'types.ps1xml'
                FormatsToProcess = @('formats.ps1xml')
                NestedModules = @('nested.psm1', @{ ModuleName = 'ExternalMod'; ModuleVersion = '1.0' })
                RequiredAssemblies = @('lib\helper.dll', 'System.Runtime')
            }
            """,
            TestContext.Current.CancellationToken);
        Assert.True(SavePSResourceHandler.IsModuleSatisfiedOnDisk(modulesDir, "GoodMod", null, false, "2.1.0"));

        // Mismatched ModuleVersion fails
        string mismatchDir = Path.Combine(modulesDir, "MismatchMod", "2.1.0");
        Directory.CreateDirectory(mismatchDir);
        await File.WriteAllTextAsync(Path.Combine(mismatchDir, "MismatchMod.psd1"), "@{ ModuleVersion = '2.2.0' }", TestContext.Current.CancellationToken);
        Assert.False(SavePSResourceHandler.IsModuleSatisfiedOnDisk(modulesDir, "MismatchMod", null, false, "2.1.0"));

        // Missing declared RootModule fails
        string missingRootDir = Path.Combine(modulesDir, "MissingRoot", "1.0.0");
        Directory.CreateDirectory(missingRootDir);
        await File.WriteAllTextAsync(Path.Combine(missingRootDir, "MissingRoot.psd1"), "@{ ModuleVersion = '1.0.0'; RootModule = 'MissingRoot.psm1' }", TestContext.Current.CancellationToken);
        Assert.False(SavePSResourceHandler.IsModuleSatisfiedOnDisk(modulesDir, "MissingRoot", null, false, "1.0.0"));

        // Path traversal in RootModule fails even if outside file exists
        await File.WriteAllTextAsync(Path.Combine(modulesDir, "outside.psm1"), "# outside", TestContext.Current.CancellationToken);
        string traversalDir = Path.Combine(modulesDir, "TraversalMod", "1.0.0");
        Directory.CreateDirectory(traversalDir);
        await File.WriteAllTextAsync(Path.Combine(traversalDir, "TraversalMod.psd1"), "@{ ModuleVersion = '1.0.0'; RootModule = '..\\..\\outside.psm1' }", TestContext.Current.CancellationToken);
        Assert.False(SavePSResourceHandler.IsModuleSatisfiedOnDisk(modulesDir, "TraversalMod", null, false, "1.0.0"));

        // Malformed manifest fails cleanly
        string malformedDir = Path.Combine(modulesDir, "BadSyntax", "1.0.0");
        Directory.CreateDirectory(malformedDir);
        await File.WriteAllTextAsync(Path.Combine(malformedDir, "BadSyntax.psd1"), "not a hashtable", TestContext.Current.CancellationToken);
        Assert.False(SavePSResourceHandler.IsModuleSatisfiedOnDisk(modulesDir, "BadSyntax", null, false, "1.0.0"));

        // 3. missingModules reports missing/invalid modules in declared order (deduplicated case-insensitively)
        DscResourceHost host = PowerShellHostFactory.Create(new FakeProcessRunner(), storePath);
        string diagPayload = JsonSerializer.Serialize(
            new SavePSResourceProperties
            {
                Path = modulesDir,
                Names = ["GoodMod", "MissingRoot", "missingroot", "AbsentMod"],
                Repository = "PSGallery",
            },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
        StringWriter getOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["save-ps-resource", "get"], new StringReader(diagPayload), getOut, new StringWriter(), TestContext.Current.CancellationToken));
        SavePSResourceProperties? getProps = JsonSerializer.Deserialize(getOut.ToString(), ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
        Assert.NotNull(getProps);
        Assert.False(getProps.InSync);
        Assert.True(getProps.IncludeXml);
        Assert.Equal(["MissingRoot", "AbsentMod"], getProps.MissingModules);

        // 4. Validation rejects version + minimumVersion and version + multiple names
        string bothVersionsPayload = JsonSerializer.Serialize(
            new SavePSResourceProperties { Path = modulesDir, Names = ["ModX"], Repository = "PSGallery", Version = "1.0.0", MinimumVersion = "1.0.0" },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
        Assert.Equal(DscHostExitCodes.InvalidInput, await host.RunAsync(["save-ps-resource", "test"], new StringReader(bothVersionsPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        string multiVersionPayload = JsonSerializer.Serialize(
            new SavePSResourceProperties { Path = modulesDir, Names = ["ModX", "ModY"], Repository = "PSGallery", Version = "1.0.0" },
            ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
        Assert.Equal(DscHostExitCodes.InvalidInput, await host.RunAsync(["save-ps-resource", "test"], new StringReader(multiVersionPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        // 5. Exact version pin and includeXml script generation + set/what-if
        SavePSResourceProperties exactProps = new()
        {
            Path = modulesDir,
            Names = ["PinnedMod"],
            Repository = "PSGallery",
            Version = "3.4.5",
            IncludeXml = true,
        };
        string exactScript = SavePSResourceHandler.BuildSaveScript(modulesDir, ["PinnedMod"], exactProps, null);
        Assert.Contains("Version = '3.4.5';", exactScript, StringComparison.Ordinal);
        Assert.DoesNotContain("[3.4.5, )", exactScript, StringComparison.Ordinal);
        Assert.Contains("IncludeXml = $true;", exactScript, StringComparison.Ordinal);

        string noXmlScript = SavePSResourceHandler.BuildSaveScript(modulesDir, ["PinnedMod"], exactProps with { IncludeXml = false }, null);
        Assert.DoesNotContain("IncludeXml", noXmlScript, StringComparison.Ordinal);

        string exactPayload = JsonSerializer.Serialize(exactProps, ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
        StringWriter whatIfOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["save-ps-resource", "set", "--what-if"], new StringReader(exactPayload), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"inSync\":true", whatIfOut.ToString(), StringComparison.Ordinal);
        Assert.Contains("\"missingModules\":[]", whatIfOut.ToString(), StringComparison.Ordinal);
    }
}