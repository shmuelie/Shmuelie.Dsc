using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class PythonBatchHandlerTests
{
    private const string InitialPipListJson = """
        [
          {"name": "PyYAML", "version": "6.0.2"},
          {"name": "typing_extensions", "version": "4.12.2"}
        ]
        """;

    private const string FinalPipListJson = """
        [
          {"name": "PyYAML", "version": "6.0.2"},
          {"name": "typing_extensions", "version": "4.12.2"},
          {"name": "requests", "version": "2.32.3"},
          {"name": "httpx", "version": "0.28.1"}
        ]
        """;

    [Fact]
    public async Task PipPackageList_SingleProbe_AllPresentNoOp_PartialBatchInstall_WhatIf_AndJsonRpc()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("python", "/usr/bin/python3")
            .WithCommand("python3", "/usr/bin/python3")
            // 1. All-present no-op (single pip list)
            .EnqueueResult(0, InitialPipListJson)
            // 2. Partial missing batch test (single pip list)
            .EnqueueResult(0, InitialPipListJson)
            // 3. WhatIf (single pip list, zero installs)
            .EnqueueResult(0, InitialPipListJson)
            // 4. Actual set (1 pip list + 1 single batch pip install + 1 post-set pip list)
            .EnqueueResult(0, InitialPipListJson)
            .EnqueueResult(0, "Successfully installed requests-2.32.3 httpx-0.28.1\n")
            .EnqueueResult(0, FinalPipListJson)
            // 5. JSON-RPC test
            .EnqueueResult(0, FinalPipListJson);

        DscResourceHost host = DevToolsHostFactory.Create(runner);

        // 1. All-present no-op with PEP 503 normalization
        PipPackageListProperties allPresent = new()
        {
            Packages =
            [
                new PipPackageListEntry { Name = "pyyaml", Version = "6.0.2" },
                new PipPackageListEntry { Name = "typing-extensions" },
            ],
        };
        string allPresentJson = JsonSerializer.Serialize(allPresent, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListProperties);
        StringWriter noOpOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package-list", "test"], new StringReader(allPresentJson), noOpOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", noOpOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);
        Assert.Single(runner.Invocations);

        // 2. Partial missing batch test
        PipPackageListProperties partialBatch = new()
        {
            IndexUrl = "https://pypi.example.org/simple",
            Packages =
            [
                new PipPackageListEntry { Name = "typing-extensions" },
                new PipPackageListEntry { Name = "requests", Version = "2.32.3" },
                new PipPackageListEntry { Name = "httpx" },
            ],
        };
        string partialJson = JsonSerializer.Serialize(partialBatch, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListProperties);
        int countBeforeTest = runner.Invocations.Count;
        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package-list", "test"], new StringReader(partialJson), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(countBeforeTest + 1, runner.Invocations.Count);
        string[] testLines = testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        PipPackageListProperties? testState = JsonSerializer.Deserialize(testLines[0], ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListProperties);
        Assert.NotNull(testState);
        Assert.False(testState.InSync);
        Assert.Equal(["requests", "httpx"], testState.MissingPackages);

        // 3. WhatIf invokes pip list once and zero pip install calls
        int countBeforeWhatIf = runner.Invocations.Count;
        StringWriter whatIfOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package-list", "set", "--what-if"], new StringReader(partialJson), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(countBeforeWhatIf + 1, runner.Invocations.Count);
        Assert.Contains("\"inSync\":true", whatIfOut.ToString(), StringComparison.Ordinal);

        // 4. Actual set installs all missing packages in a SINGLE pip install call
        StringWriter setOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package-list", "set"], new StringReader(partialJson), setOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["-m", "pip", "install", "--index-url", "https://pypi.example.org/simple", "requests==2.32.3", "httpx"]));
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
                PipPackageListResource.ResourceType,
                partialBatch,
                ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListProperties,
                TestContext.Current.CancellationToken);
            Assert.True(rpcTest.InDesiredState);
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }

    [Fact]
    public async Task UvToolList_SingleProbe_AllPresentNoOp_PartialInstallWithVersionAndPython_AndWhatIf()
    {
        const string initialUvList = """
            ruff v0.8.4
            - ruff.exe
            black v24.10.0
            - black.exe
            """;
        const string finalUvList = """
            ruff v0.8.4
            - ruff.exe
            black v25.1.0
            - black.exe
            mypy v1.14.1
            - mypy.exe
            """;

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("uv", "/usr/bin/uv")
            // 1. All-present no-op
            .EnqueueResult(0, initialUvList)
            // 2. Partial missing + version drift test
            .EnqueueResult(0, initialUvList)
            // 3. WhatIf
            .EnqueueResult(0, initialUvList)
            // 4. Actual set: 1 list + 2 installs (black drifted with --force, mypy absent) + 1 post-set list
            .EnqueueResult(0, initialUvList)
            .EnqueueResult(0, "Installed black==25.1.0\n")
            .EnqueueResult(0, "Installed mypy==1.14.1\n")
            .EnqueueResult(0, finalUvList);

        DscResourceHost host = DevToolsHostFactory.Create(runner);

        // 1. All-present no-op
        UvToolListProperties allPresent = new()
        {
            Tools =
            [
                new UvToolListEntry { Name = "ruff", Version = "0.8.4" },
                new UvToolListEntry { Name = "black" },
            ],
        };
        string allPresentJson = JsonSerializer.Serialize(allPresent, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolListProperties);
        StringWriter noOpOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["uv-tool-list", "test"], new StringReader(allPresentJson), noOpOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", noOpOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);
        Assert.Single(runner.Invocations);

        // 2. Partial missing + version drift
        UvToolListProperties batch = new()
        {
            Tools =
            [
                new UvToolListEntry { Name = "ruff", Version = "0.8.4" },
                new UvToolListEntry { Name = "black", Version = "25.1.0" },
                new UvToolListEntry { Name = "mypy", Version = "1.14.1", Python = "3.13" },
            ],
        };
        string batchJson = JsonSerializer.Serialize(batch, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolListProperties);
        int beforeTest = runner.Invocations.Count;
        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["uv-tool-list", "test"], new StringReader(batchJson), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(beforeTest + 1, runner.Invocations.Count);
        string[] testLines = testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        UvToolListProperties? testState = JsonSerializer.Deserialize(testLines[0], ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolListProperties);
        Assert.NotNull(testState);
        Assert.False(testState.InSync);
        Assert.Equal(["black", "mypy"], testState.MissingTools);

        // 3. WhatIf invokes uv tool list once and zero installs
        int beforeWhatIf = runner.Invocations.Count;
        StringWriter whatIfOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["uv-tool-list", "set", "--what-if"], new StringReader(batchJson), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(beforeWhatIf + 1, runner.Invocations.Count);
        Assert.Contains("\"inSync\":true", whatIfOut.ToString(), StringComparison.Ordinal);

        // 4. Actual set installs ONLY black (with --force for version drift) and mypy (with --python 3.13), NOT ruff
        StringWriter setOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["uv-tool-list", "set"], new StringReader(batchJson), setOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["tool", "install", "--force", "black==25.1.0"]));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["tool", "install", "--python", "3.13", "mypy==1.14.1"]));
        Assert.DoesNotContain(runner.Invocations, inv => inv.Arguments.Any(static a => a.Contains("ruff", StringComparison.OrdinalIgnoreCase)));
        Assert.Contains("\"inSync\":true", setOut.ToString(), StringComparison.Ordinal);
    }
}