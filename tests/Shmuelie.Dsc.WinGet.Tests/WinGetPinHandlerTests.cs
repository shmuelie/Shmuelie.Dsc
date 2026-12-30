using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.WinGet;
using Shmuelie.Dsc.Tools.WinGet;

namespace Shmuelie.Dsc.WinGet.Tests;

internal sealed class FakeWinGetPlatform(bool isWindows) : IWinGetPlatform
{
    public bool IsWindows => isWindows;
}

internal sealed class FakeProcessRunner : IDscToolProcessRunner
{
    private readonly Dictionary<string, string?> _commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<Func<string, IReadOnlyList<string>, DscToolProcessResult>> _handlers = new();

    public List<(string Executable, string[] Arguments)> Invocations { get; } = [];

    public FakeProcessRunner WithCommand(string commandName, string? resolvedPath)
    {
        _commands[commandName] = resolvedPath;
        return this;
    }

    public FakeProcessRunner EnqueueResult(int exitCode, string stdout = "", string stderr = "", bool found = true)
    {
        _handlers.Enqueue((_, _) => new DscToolProcessResult(exitCode, stdout, stderr, found));
        return this;
    }

    public void RefreshProcessPath()
    {
    }

    public string? ResolveExecutable(string executableName) =>
        _commands.TryGetValue(executableName, out string? path) ? path : null;

    public Task<DscToolProcessResult> RunAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        Invocations.Add((executablePath, [.. arguments]));
        if (_handlers.Count == 0)
        {
            throw new InvalidOperationException($"Unexpected process invocation: {executablePath} {string.Join(' ', arguments)}");
        }

        return Task.FromResult(_handlers.Dequeue()(executablePath, arguments));
    }
}

public sealed class WinGetPinHandlerTests
{
    private const string SamplePinList = """
        Name Id            Version    Source Pin type Pinned version
        ------------------------------------------------------------
        Git  Git.Git       2.56.1.0.1 winget Blocking
        Node OpenJS.NodeJS 22.1.0     winget Gating   22.*
        """;

    [Fact]
    public void ParsePinList_ParsesBlockingAndGatingRows()
    {
        IReadOnlyList<WinGetPinEntry> parsed = WinGetPinHandler.ParsePinList(SamplePinList);
        Assert.Equal(2, parsed.Count);
        Assert.Equal(new WinGetPinEntry("Git.Git", "winget", "Blocking", null), parsed[0]);
        Assert.Equal(new WinGetPinEntry("OpenJS.NodeJS", "winget", "Gating", "22.*"), parsed[1]);
    }

    [Fact]
    public async Task PinningBlockingGatingTransitions_DeleteExportWhatIfMissingAndNonWindows()
    {
        // 1. Non-Windows returns Unsupported (exit 3)
        DscResourceHost nonWinHost = WinGetHostFactory.Create(new FakeWinGetPlatform(false), new FakeProcessRunner());
        Assert.Equal(
            DscHostExitCodes.Unsupported,
            await nonWinHost.RunAsync(["winget-pin", "get"], new StringReader("""{"id":"Git.Git"}"""), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        // 2. Full lifecycle on Windows
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("winget.exe", @"C:\Windows\System32\winget.exe")
            // Test blocking pin already compliant
            .EnqueueResult(0, SamplePinList)
            // Transition Git.Git from Blocking -> Gating 2.56.* (--what-if)
            .EnqueueResult(0, SamplePinList)
            // Transition Git.Git from Blocking -> Gating 2.56.* (actual set -> --force --version 2.56.*)
            .EnqueueResult(0, SamplePinList)
            .EnqueueResult(0, "Pin added successfully.")
            .EnqueueResult(0, "Name Id      Version Source Pin type Pinned version\n---------------------------------------------------\nGit  Git.Git 2.56.1  winget Gating   2.56.*\n")
            // Export
            .EnqueueResult(0, SamplePinList)
            // Delete
            .EnqueueResult(0, SamplePinList)
            .EnqueueResult(0, "Pin removed successfully.");

        DscResourceHost host = WinGetHostFactory.Create(new FakeWinGetPlatform(true), runner);

        string blockingPayload = JsonSerializer.Serialize(
            new WinGetPinProperties { Id = "Git.Git", Source = "winget", PinType = "Blocking" },
            ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinProperties);
        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["winget-pin", "test"], new StringReader(blockingPayload), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        string gatingPayload = JsonSerializer.Serialize(
            new WinGetPinProperties { Id = "Git.Git", Source = "winget", PinType = "Gating", Version = "2.56.*", Installed = true },
            ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinProperties);

        // WhatIf should only run list
        int beforeWhatIf = runner.Invocations.Count;
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["winget-pin", "set", "--what-if"], new StringReader(gatingPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(beforeWhatIf + 1, runner.Invocations.Count);

        // Actual transition invokes --force --installed --version 2.56.*
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["winget-pin", "set"], new StringReader(gatingPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["pin", "add", "--id", "Git.Git", "--exact", "--source", "winget", "--force", "--accept-source-agreements", "--installed", "--version", "2.56.*"]));

        // Export
        StringWriter exportOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["winget-pin", "export"], TextReader.Null, exportOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("Git.Git", exportOut.ToString(), StringComparison.Ordinal);
        Assert.Contains("OpenJS.NodeJS", exportOut.ToString(), StringComparison.Ordinal);

        // Delete
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["winget-pin", "delete"], new StringReader(blockingPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["pin", "remove", "--id", "Git.Git", "--exact", "--source", "winget", "--accept-source-agreements"]));

        // Missing winget: get -> _exist: false, set -> Error
        DscResourceHost missingHost = WinGetHostFactory.Create(new FakeWinGetPlatform(true), new FakeProcessRunner());
        StringWriter missingGetOut = new();
        Assert.Equal(DscHostExitCodes.Success, await missingHost.RunAsync(["winget-pin", "get"], new StringReader(blockingPayload), missingGetOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"_exist\":false", missingGetOut.ToString(), StringComparison.Ordinal);
        Assert.Equal(DscHostExitCodes.Error, await missingHost.RunAsync(["winget-pin", "set"], new StringReader(blockingPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        // JSON-RPC + model round-trip
        WinGetPinResource model = new() { Name = "p", Properties = new WinGetPinProperties { Id = "Git.Git", Source = "winget", PinType = "Blocking", Exist = true } };
        Assert.Equal(model, JsonSerializer.Deserialize(JsonSerializer.Serialize(model, ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinResource), ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinResource));

        using AnonymousPipeServerStream c2sOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream c2sIn = new(PipeDirection.In, c2sOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream s2cOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream s2cIn = new(PipeDirection.In, s2cOut.ClientSafePipeHandle);

        DscJsonRpcServer server = missingHost.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(c2sIn, s2cOut, TestContext.Current.CancellationToken);
        await using (DscJsonRpcClient client = new(s2cIn, c2sOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            DscGetResponse getRes = await client.ResourceGetAsync(
                WinGetPinResource.ResourceType,
                new WinGetPinProperties { Id = "Git.Git" },
                ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinProperties,
                TestContext.Current.CancellationToken);
            Assert.False(getRes.ActualState.GetProperty("_exist").GetBoolean());
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }
}