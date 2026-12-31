using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.DotNet;
using Shmuelie.Dsc.Tools.DotNet;

namespace Shmuelie.Dsc.DotNet.Tests;

public sealed class DotNetToolHandlerTests
{
    private const string SampleToolList = """
        Package Id                     Version          Commands
        -------------------------------------------------------------------
        dotnet-ef                      9.0.1            dotnet-ef
        shmuelie.dsc.tools.git         1.5.0            shmuelie-dsc-git
        """;

    private const string UpdatedToolList = """
        Package Id                     Version          Commands
        -------------------------------------------------------------------
        dotnet-ef                      9.0.2            dotnet-ef
        shmuelie.dsc.tools.git         1.5.0            shmuelie-dsc-git
        dotnet-outdated-tool           4.6.4            dotnet-outdated
        """;

    [Fact]
    public void ParseToolListOutput_ParsesCaseInsensitivePackageIdsAndVersions()
    {
        Dictionary<string, string> parsed = DotNetToolHandler.ParseToolListOutput(SampleToolList);
        Assert.Equal(2, parsed.Count);
        Assert.Equal("9.0.1", parsed["DOTNET-EF"]);
        Assert.Equal("1.5.0", parsed["Shmuelie.Dsc.Tools.Git"]);
    }

    [Fact]
    public async Task SingleTool_GetTestSetDeleteExport_VersionPrereleaseAddSourceWhatIf()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("dotnet", "/usr/bin/dotnet")
            // 1. Test case-insensitive present match
            .EnqueueResult(0, SampleToolList)
            // 2. Test version mismatch
            .EnqueueResult(0, SampleToolList)
            // 3. WhatIf install for absent tool (1 probe, 0 installs)
            .EnqueueResult(0, SampleToolList)
            // 4. Actual install with --prerelease, --add-source, --configfile, --interactive
            .EnqueueResult(0, SampleToolList)
            .EnqueueResult(0, "You can invoke the tool using the following command: dotnet-outdated\n")
            .EnqueueResult(0, UpdatedToolList)
            // 5. Export
            .EnqueueResult(0, UpdatedToolList)
            // 6. Delete
            .EnqueueResult(0, UpdatedToolList)
            .EnqueueResult(0, "Tool 'dotnet-outdated-tool' was successfully uninstalled.\n");

        DscResourceHost host = DotNetHostFactory.Create(runner);

        // 1. Case-insensitive match
        string presentPayload = JsonSerializer.Serialize(
            new DotNetToolProperties { PackageId = "Shmuelie.Dsc.Tools.Git", Version = "1.5.0" },
            ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties);
        StringWriter presentOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dotnet-tool", "test"], new StringReader(presentPayload), presentOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", presentOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 2. Version mismatch
        string mismatchPayload = JsonSerializer.Serialize(
            new DotNetToolProperties { PackageId = "dotnet-ef", Version = "9.0.2" },
            ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties);
        StringWriter mismatchOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dotnet-tool", "test"], new StringReader(mismatchPayload), mismatchOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[\"version\"]", mismatchOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 3. WhatIf install
        DotNetToolProperties installProps = new()
        {
            PackageId = "dotnet-outdated-tool",
            Prerelease = true,
            AddSource = ["https://feed.example.test/v3/index.json"],
            ConfigFile = "/tmp/NuGet.Config",
            Interactive = true,
        };
        string installPayload = JsonSerializer.Serialize(installProps, ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties);
        int countBeforeWhatIf = runner.Invocations.Count;
        StringWriter whatIfOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dotnet-tool", "set", "--what-if"], new StringReader(installPayload), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(countBeforeWhatIf + 1, runner.Invocations.Count);
        Assert.Contains("\"inSync\":true", whatIfOut.ToString(), StringComparison.Ordinal);

        // 4. Actual install
        StringWriter setOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dotnet-tool", "set"], new StringReader(installPayload), setOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["tool", "install", "--global", "--prerelease", "--add-source", "https://feed.example.test/v3/index.json", "--configfile", "/tmp/NuGet.Config", "--interactive", "dotnet-outdated-tool"]));
        Assert.Contains("\"installedVersion\":\"4.6.4\"", setOut.ToString(), StringComparison.Ordinal);

        // 5. Export
        StringWriter exportOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dotnet-tool", "export"], TextReader.Null, exportOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("dotnet-ef", exportOut.ToString(), StringComparison.Ordinal);
        Assert.Contains("dotnet-outdated-tool", exportOut.ToString(), StringComparison.Ordinal);

        // 6. Delete
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dotnet-tool", "delete"], new StringReader(installPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["tool", "uninstall", "--global", "dotnet-outdated-tool"]));
    }

    [Fact]
    public async Task BatchTools_SingleListProbe_UpdateDriftedAndInstallMissing_ToolPath_AndJsonRpc()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("dotnet", "/usr/bin/dotnet")
            // 1. Batch test (1 probe)
            .EnqueueResult(0, SampleToolList)
            // 2. Batch set (1 probe + update dotnet-ef + install dotnet-outdated-tool + post probe)
            .EnqueueResult(0, SampleToolList)
            .EnqueueResult(0, "Tool 'dotnet-ef' was successfully updated.\n")
            .EnqueueResult(0, "Tool 'dotnet-outdated-tool' was successfully installed.\n")
            .EnqueueResult(0, UpdatedToolList)
            // 3. JSON-RPC test
            .EnqueueResult(0, UpdatedToolList);

        DscResourceHost host = DotNetHostFactory.Create(runner);

        DotNetToolProperties batch = new()
        {
            ToolPath = "/tmp/my-tools",
            MaxConcurrency = 2,
            Tools =
            [
                new DotNetToolEntry { PackageId = "Shmuelie.Dsc.Tools.Git", Version = "1.5.0" },
                new DotNetToolEntry { PackageId = "dotnet-ef", Version = "9.0.2" },
                new DotNetToolEntry { PackageId = "dotnet-outdated-tool", Version = "4.6.4" },
            ],
        };
        string payload = JsonSerializer.Serialize(batch, ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties);

        // 1. Single probe reports only dotnet-ef and dotnet-outdated-tool as missing/drifted
        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dotnet-tool", "test"], new StringReader(payload), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Single(runner.Invocations);
        string[] testLines = testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        DotNetToolProperties? state = JsonSerializer.Deserialize(testLines[0], ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties);
        Assert.NotNull(state);
        Assert.False(state.InSync);
        Assert.Equal(["dotnet-ef", "dotnet-outdated-tool"], state.MissingTools);

        // 2. Set updates dotnet-ef and installs dotnet-outdated-tool (skipping compliant Git tool)
        StringWriter setOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dotnet-tool", "set"], new StringReader(payload), setOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["tool", "update", "--tool-path", "/tmp/my-tools", "--version", "9.0.2", "dotnet-ef"]));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["tool", "install", "--tool-path", "/tmp/my-tools", "--version", "4.6.4", "dotnet-outdated-tool"]));
        Assert.DoesNotContain(runner.Invocations, inv => inv.Arguments.Any(static a => a.Equals("Shmuelie.Dsc.Tools.Git", StringComparison.OrdinalIgnoreCase)));
        Assert.Contains("\"inSync\":true", setOut.ToString(), StringComparison.Ordinal);

        // 3. Reject invalid mutually exclusive / empty inputs
        Assert.Equal(DscHostExitCodes.InvalidInput, await host.RunAsync(["dotnet-tool", "test"], new StringReader("{}"), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(DscHostExitCodes.InvalidInput, await host.RunAsync(["dotnet-tool", "test"], new StringReader("""{"packageId":"a","tools":[{"packageId":"b"}]}"""), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        // 4. JSON-RPC 2.0 round-trip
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
                DotNetToolResource.ResourceType,
                batch,
                ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties,
                TestContext.Current.CancellationToken);
            Assert.True(rpcTest.InDesiredState);
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }
}