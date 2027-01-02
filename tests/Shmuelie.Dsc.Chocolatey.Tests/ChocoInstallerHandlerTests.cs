using System.IO.Pipes;
using System.Net;
using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;
using Shmuelie.Dsc.Tools.Chocolatey;

namespace Shmuelie.Dsc.Chocolatey.Tests;

public sealed class ChocoInstallerHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-choco-tests-" + Guid.NewGuid().ToString("N"));

    public ChocoInstallerHandlerTests()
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
    public void ParseChocoVersion_HandlesPlainAndBannerOutputs()
    {
        Assert.Equal("2.4.1", ChocoInstallerHandler.ParseChocoVersion("2.4.1\r\n"));
        Assert.Equal("2.3.0", ChocoInstallerHandler.ParseChocoVersion("Chocolatey v2.3.0\n"));
        Assert.Null(ChocoInstallerHandler.ParseChocoVersion("   "));
    }

    [Fact]
    public async Task PresentDefaultInstall_GetTestAndSetNoOp_NeverSpawnsPowerShell()
    {
        string defaultChoco = Path.Combine(ChocoInstallerProperties.DefaultInstallDirectory, "bin", "choco.exe");
        FakeChocolateyPlatform platform = new(isWindows: true);
        platform.ExistingFiles.Add(defaultChoco);

        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueResult(0, "2.4.1\n")
            .EnqueueResult(0, "2.4.1\n")
            .EnqueueResult(0, "2.4.1\n");

        DscResourceHost host = ChocolateyHostFactory.Create(platform, runner);

        // 1. get
        StringWriter getOut = new();
        int getExit = await host.RunAsync(["choco-installer", "get"], new StringReader("{}"), getOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, getExit);
        ChocoInstallerProperties? actual = JsonSerializer.Deserialize(getOut.ToString(), ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties);
        Assert.NotNull(actual);
        Assert.True(actual.Installed);
        Assert.Equal("2.4.1", actual.InstalledVersion);
        Assert.Equal(defaultChoco, actual.ExecutablePath);

        // 2. test
        StringWriter testOut = new();
        int testExit = await host.RunAsync(["choco-installer", "test"], new StringReader("{}"), testOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, testExit);
        string[] testLines = testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal("[]", testLines[1]);

        // 3. set -> no-op
        StringWriter setOut = new();
        int setExit = await host.RunAsync(["choco-installer", "set"], new StringReader("{}"), setOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, setExit);
        string[] setLines = setOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal("[]", setLines[1]);

        // Zero PowerShell invocations; only choco.exe --version
        Assert.Equal(3, runner.Invocations.Count);
        Assert.All(runner.Invocations, inv =>
        {
            Assert.Equal(defaultChoco, inv.Executable);
            Assert.Equal(["--version"], inv.Arguments);
        });
    }

    [Fact]
    public async Task CustomInstallDirectory_PersistsMachineChocolateyInstall_AndSupportsWhatIf()
    {
        string customDir = @"D:\Tools\Chocolatey";
        string customChoco = Path.Combine(customDir, "bin", "choco.exe");
        FakeChocolateyPlatform platform = new(isWindows: true);
        // Existing default choco.exe must NOT satisfy an explicit custom installDirectory.
        platform.ExistingFiles.Add(Path.Combine(ChocoInstallerProperties.DefaultInstallDirectory, "bin", "choco.exe"));

        StubHttpHandler httpHandler = new(new Dictionary<string, (HttpStatusCode, byte[])>
        {
            ["https://community.chocolatey.org/install.ps1"] = (HttpStatusCode.OK, Encoding.UTF8.GetBytes("Write-Output 'Installing Chocolatey'")),
        });
        using HttpClient httpClient = new(httpHandler);

        FakeProcessRunner runner = new FakeProcessRunner()
            // 1. set -> powershell runs install script -> creates choco.exe
            .EnqueueHandler((exe, args, _) =>
            {
                Assert.Contains("powershell", exe, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(customDir, platform.GetEnvironmentVariable("ChocolateyInstall", EnvironmentVariableTarget.Process));
                Assert.Equal(customDir, platform.GetEnvironmentVariable("ChocolateyInstall", EnvironmentVariableTarget.Machine));
                Assert.Equal("2.4.1", platform.GetEnvironmentVariable("chocolateyVersion", EnvironmentVariableTarget.Process));
                Assert.Equal("https://internal.example.test/choco.nupkg", platform.GetEnvironmentVariable("chocolateyDownloadUrl", EnvironmentVariableTarget.Process));
                platform.ExistingFiles.Add(customChoco);
                return new DscToolProcessResult(0, "Installed", string.Empty, true);
            })
            // 2. post-install verification choco --version
            .EnqueueResult(0, "2.4.1\n");

        DscResourceHost host = ChocolateyHostFactory.Create(platform, runner, httpClient);

        string input = JsonSerializer.Serialize(
            new ChocoInstallerProperties
            {
                InstallDirectory = customDir,
                Version = "2.4.1",
                PackageSource = "https://internal.example.test/choco.nupkg",
            },
            ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties);

        // 1. WhatIf does not touch env vars or spawn installer
        StringWriter whatIfOut = new();
        int whatIfExit = await host.RunAsync(["choco-installer", "set", "--what-if"], new StringReader(input), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, whatIfExit);
        string[] whatIfLines = whatIfOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        ChocoInstallerProperties? simulated = JsonSerializer.Deserialize(whatIfLines[0], ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties);
        Assert.NotNull(simulated);
        Assert.True(simulated.Installed);
        Assert.Equal(customChoco, simulated.ExecutablePath);
        Assert.Equal("2.4.1", simulated.InstalledVersion);
        Assert.Empty(runner.Invocations);
        Assert.Null(platform.GetEnvironmentVariable("ChocolateyInstall", EnvironmentVariableTarget.Machine));

        // 2. Real set persists Machine ChocolateyInstall and verifies version
        StringWriter setOut = new();
        int setExit = await host.RunAsync(["choco-installer", "set"], new StringReader(input), setOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, setExit);
        string[] setLines = setOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        ChocoInstallerProperties? after = JsonSerializer.Deserialize(setLines[0], ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties);
        Assert.NotNull(after);
        Assert.True(after.Installed);
        Assert.Equal(customChoco, after.ExecutablePath);
        Assert.Equal("2.4.1", after.InstalledVersion);
        Assert.Equal(customDir, platform.GetEnvironmentVariable("ChocolateyInstall", EnvironmentVariableTarget.Machine));
        // Temporary process overrides are cleaned up
        Assert.Null(platform.GetEnvironmentVariable("chocolateyVersion", EnvironmentVariableTarget.Process));
        Assert.Null(platform.GetEnvironmentVariable("chocolateyDownloadUrl", EnvironmentVariableTarget.Process));
    }

    [Fact]
    public async Task DefaultInstallDirectory_SetDoesNotModifyMachineScope_AndSupportsLocalScript()
    {
        string localScript = Path.Combine(_root, "install.ps1");
        await File.WriteAllTextAsync(localScript, "Write-Output 'ok'", TestContext.Current.CancellationToken);

        string defaultChoco = Path.Combine(ChocoInstallerProperties.DefaultInstallDirectory, "bin", "choco.exe");
        FakeChocolateyPlatform platform = new(isWindows: true);
        platform.ExistingFiles.Add(localScript);

        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueHandler((_, _, _) =>
            {
                Assert.Equal(ChocoInstallerProperties.DefaultInstallDirectory, platform.GetEnvironmentVariable("ChocolateyInstall", EnvironmentVariableTarget.Process));
                Assert.Null(platform.GetEnvironmentVariable("ChocolateyInstall", EnvironmentVariableTarget.Machine));
                platform.ExistingFiles.Add(defaultChoco);
                return new DscToolProcessResult(0, string.Empty, string.Empty, true);
            })
            .EnqueueResult(0, "2.4.1\n");

        DscResourceHost host = ChocolateyHostFactory.Create(platform, runner);
        string input = JsonSerializer.Serialize(
            new ChocoInstallerProperties { InstallScriptUrl = localScript },
            ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties);

        StringWriter setOut = new();
        int setExit = await host.RunAsync(["choco-installer", "set"], new StringReader(input), setOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, setExit);
        Assert.Null(platform.GetEnvironmentVariable("ChocolateyInstall", EnvironmentVariableTarget.Machine));
    }

    [Fact]
    public async Task NonWindowsAndManifestAndJsonRpc_WorkAsExpected()
    {
        DscResourceHost nonWinHost = ChocolateyHostFactory.Create(new FakeChocolateyPlatform(isWindows: false), new FakeProcessRunner());
        int exit = await nonWinHost.RunAsync(["choco-installer", "get"], new StringReader("{}"), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Unsupported, exit);

        // Manifest print works cross-platform
        StringWriter manifestOut = new();
        int manifestExit = await nonWinHost.RunAsync(["manifest", "print"], TextReader.Null, manifestOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, manifestExit);
        DscResourceManifestList? list = JsonSerializer.Deserialize(manifestOut.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Equal(2, list.Resources.Count);
        Assert.Equal(ChocoInstallerResource.ResourceType, list.Resources[0].Type);

        // JSON-RPC get round-trip
        FakeChocolateyPlatform winPlatform = new(isWindows: true);
        DscResourceHost winHost = ChocolateyHostFactory.Create(winPlatform, new FakeProcessRunner());

        using AnonymousPipeServerStream c2sOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream c2sIn = new(PipeDirection.In, c2sOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream s2cOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream s2cIn = new(PipeDirection.In, s2cOut.ClientSafePipeHandle);

        DscJsonRpcServer server = winHost.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(c2sIn, s2cOut, TestContext.Current.CancellationToken);

        await using (DscJsonRpcClient client = new(s2cIn, c2sOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            DscGetResponse getResponse = await client.ResourceGetAsync(
                ChocoInstallerResource.ResourceType,
                new ChocoInstallerProperties(),
                ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties,
                TestContext.Current.CancellationToken);
            Assert.False(getResponse.ActualState.GetProperty("installed").GetBoolean());

            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }

    private sealed class FakeChocolateyPlatform(bool isWindows) : IChocolateyPlatform
    {
        private readonly Dictionary<(string Name, EnvironmentVariableTarget Target), string?> _env = [];

        public HashSet<string> ExistingFiles { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool IsWindows => isWindows;

        public string? GetEnvironmentVariable(string name, EnvironmentVariableTarget target)
        {
            return _env.TryGetValue((name, target), out string? val) ? val : null;
        }

        public void SetEnvironmentVariable(string name, string? value, EnvironmentVariableTarget target)
        {
            _env[(name, target)] = value;
        }

        public bool FileExists(string path) => ExistingFiles.Contains(path);

        public void DeleteFile(string path) => ExistingFiles.Remove(path);
    }

    private sealed class FakeProcessRunner : IDscToolProcessRunner
    {
        private readonly Queue<Func<string, IReadOnlyList<string>, TimeSpan?, DscToolProcessResult>> _handlers = new();

        public List<(string Executable, string[] Arguments, TimeSpan? Timeout)> Invocations { get; } = [];

        public FakeProcessRunner EnqueueResult(int exitCode, string stdout = "", string stderr = "", bool found = true)
        {
            _handlers.Enqueue((_, _, _) => new DscToolProcessResult(exitCode, stdout, stderr, found));
            return this;
        }

        public FakeProcessRunner EnqueueHandler(Func<string, IReadOnlyList<string>, TimeSpan?, DscToolProcessResult> handler)
        {
            _handlers.Enqueue(handler);
            return this;
        }

        public void RefreshProcessPath()
        {
        }

        public string? ResolveExecutable(string executableName) => executableName;

        public Task<DscToolProcessResult> RunAsync(
            string executablePath,
            IReadOnlyList<string> arguments,
            TimeSpan? timeout,
            CancellationToken cancellationToken)
        {
            Invocations.Add((executablePath, [.. arguments], timeout));
            if (_handlers.Count == 0)
            {
                throw new InvalidOperationException($"Unexpected process call: {executablePath}");
            }

            return Task.FromResult(_handlers.Dequeue()(executablePath, arguments, timeout));
        }
    }

    private sealed class StubHttpHandler(Dictionary<string, (HttpStatusCode Status, byte[] Body)> responses) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri?.ToString() ?? string.Empty;
            if (responses.TryGetValue(url, out (HttpStatusCode Status, byte[] Body) entry))
            {
                return Task.FromResult(new HttpResponseMessage(entry.Status)
                {
                    Content = new ByteArrayContent(entry.Body),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}