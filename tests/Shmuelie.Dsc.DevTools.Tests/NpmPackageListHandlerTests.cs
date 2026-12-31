using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class NpmPackageListHandlerTests
{
    private const string InitialNpmListJson = """
        {
          "dependencies": {
            "@scope/existing": { "version": "2.4.1" },
            "typescript": { "version": "5.7.3" }
          }
        }
        """;

    private const string FinalNpmListJson = """
        {
          "dependencies": {
            "@scope/existing": { "version": "2.4.1" },
            "typescript": { "version": "5.7.3" },
            "@org/cli": { "version": "1.3.0" },
            "eslint": { "version": "9.18.0" }
          }
        }
        """;

    [Fact]
    public async Task NpmPackageList_SingleProbe_AllPresentNoOp_PartialBatchInstall_ScopedAndRegistry_WhatIf_AndJsonRpc()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("npm.cmd", "/usr/bin/npm")
            .WithCommand("npm", "/usr/bin/npm")
            // 1. All-present no-op
            .EnqueueResult(0, InitialNpmListJson)
            // 2. Partial missing batch test
            .EnqueueResult(0, InitialNpmListJson)
            // 3. WhatIf
            .EnqueueResult(0, InitialNpmListJson)
            // 4. Actual set: 1 list + 1 single batch install + 1 post-set list
            .EnqueueResult(0, InitialNpmListJson)
            .EnqueueResult(0, "added 2 packages\n")
            .EnqueueResult(0, FinalNpmListJson)
            // 5. JSON-RPC test
            .EnqueueResult(0, FinalNpmListJson);

        DscResourceHost host = DevToolsHostFactory.Create(runner);

        // 1. All-present no-op (scoped package + semver range)
        NpmPackageListProperties allPresent = new()
        {
            Packages =
            [
                new NpmPackageListEntry { Name = "@scope/existing", Version = "~2.4.0" },
                new NpmPackageListEntry { Name = "typescript" },
            ],
        };
        string allPresentJson = JsonSerializer.Serialize(allPresent, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListProperties);
        StringWriter noOpOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package-list", "test"], new StringReader(allPresentJson), noOpOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", noOpOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);
        Assert.Single(runner.Invocations);

        // 2. Partial missing batch test
        NpmPackageListProperties batch = new()
        {
            Registry = "https://npm.example.org/",
            Packages =
            [
                new NpmPackageListEntry { Name = "@scope/existing", Version = "~2.4.0" },
                new NpmPackageListEntry { Name = "@org/cli", Version = "1.3.0" },
                new NpmPackageListEntry { Name = "eslint" },
            ],
        };
        string batchJson = JsonSerializer.Serialize(batch, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListProperties);
        int beforeTest = runner.Invocations.Count;
        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package-list", "test"], new StringReader(batchJson), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(beforeTest + 1, runner.Invocations.Count);
        string[] testLines = testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        NpmPackageListProperties? testState = JsonSerializer.Deserialize(testLines[0], ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListProperties);
        Assert.NotNull(testState);
        Assert.False(testState.InSync);
        Assert.Equal(["@org/cli", "eslint"], testState.MissingPackages);

        // 3. WhatIf invokes npm list -g once and zero installs
        int beforeWhatIf = runner.Invocations.Count;
        StringWriter whatIfOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package-list", "set", "--what-if"], new StringReader(batchJson), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(beforeWhatIf + 1, runner.Invocations.Count);
        Assert.Contains("\"inSync\":true", whatIfOut.ToString(), StringComparison.Ordinal);

        // 4. Actual set installs all missing packages in a SINGLE npm install -g call
        StringWriter setOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package-list", "set"], new StringReader(batchJson), setOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["install", "-g", "--registry", "https://npm.example.org/", "@org/cli@1.3.0", "eslint"]));
        Assert.Contains("\"inSync\":true", setOut.ToString(), StringComparison.Ordinal);

        // 5. JSON-RPC 2.0 round-trip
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
                NpmPackageListResource.ResourceType,
                batch,
                ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListProperties,
                TestContext.Current.CancellationToken);
            Assert.True(rpcTest.InDesiredState);
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }
}