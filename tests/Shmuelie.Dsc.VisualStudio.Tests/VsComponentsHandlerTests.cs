using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;
using Shmuelie.Dsc.Tools.VisualStudio;

namespace Shmuelie.Dsc.VisualStudio.Tests;

public sealed class VsComponentsHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-vscomp-tests-" + Guid.NewGuid().ToString("N"));

    public VsComponentsHandlerTests()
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
    public void ParseVsConfigJson_ExtractsComponentsAndIgnoresComments()
    {
        const string json = """
            {
              // Visual Studio workload configuration
              "version": "1.0",
              "components": [
                "Microsoft.VisualStudio.Workload.ManagedDesktop",
                "Microsoft.VisualStudio.Component.Git",
              ]
            }
            """;

        IReadOnlyList<string> components = VsComponentsHandler.ParseVsConfigJson(json, "sample.vsconfig");
        Assert.Equal(
            ["Microsoft.VisualStudio.Workload.ManagedDesktop", "Microsoft.VisualStudio.Component.Git"],
            components);
    }

    [Fact]
    public void ParseInstalledComponentsFromStateJson_ExtractsPackagesAndSelectedPackages()
    {
        const string stateJson = """
            {
              "packages": [
                { "id": "Microsoft.VisualStudio.Workload.CoreEditor", "version": "18.0.1" },
                { "id": "Microsoft.VisualStudio.Component.Roslyn.Compiler", "version": "18.0.1" }
              ],
              "selectedPackages": [
                { "id": "Microsoft.VisualStudio.Workload.ManagedDesktop" },
                "Microsoft.VisualStudio.Component.Git"
              ]
            }
            """;

        HashSet<string> installed = VsComponentsHandler.ParseInstalledComponentsFromStateJson(stateJson);
        Assert.Contains("Microsoft.VisualStudio.Workload.CoreEditor", installed);
        Assert.Contains("microsoft.visualstudio.component.roslyn.compiler", installed);
        Assert.Contains("Microsoft.VisualStudio.Workload.ManagedDesktop", installed);
        Assert.Contains("Microsoft.VisualStudio.Component.Git", installed);
    }

    [Fact]
    public async Task VsConfig_GetTestWhatIfSetAndNoOpConvergence_UsesStateJsonWithoutSpawningInstallerWhenConverged()
    {
        string vsInstall = Path.Combine(_root, "VS18");
        string instancesRoot = Path.Combine(_root, "_Instances");
        string instanceDir = Path.Combine(instancesRoot, "abc12345");
        Directory.CreateDirectory(instanceDir);

        string stateJsonPath = Path.Combine(instanceDir, "state.json");
        await File.WriteAllTextAsync(
            stateJsonPath,
            """{"packages":[{"id":"Microsoft.VisualStudio.Workload.CoreEditor"}]}""",
            TestContext.Current.CancellationToken);

        string vsConfigPath = Path.Combine(_root, ".vsconfig");
        await File.WriteAllTextAsync(
            vsConfigPath,
            """{"version":"1.0","components":["Microsoft.VisualStudio.Workload.CoreEditor","Microsoft.VisualStudio.Workload.ManagedDesktop","Microsoft.VisualStudio.Component.Git"]}""",
            TestContext.Current.CancellationToken);

        string vsWhereJson = BuildVsWhereJson("abc12345", vsInstall, "18.0.100.0", "VisualStudio.18.Release");

        FakeProcessRunner runner = new FakeProcessRunner()
            // 1. get (vswhere only — must not spawn vs_installer.exe)
            .EnqueueResult(0, vsWhereJson)
            // 2. test (vswhere only)
            .EnqueueResult(0, vsWhereJson)
            // 3. what-if (vswhere only)
            .EnqueueResult(0, vsWhereJson)
            // 4. set initial vswhere
            .EnqueueResult(0, vsWhereJson)
            // 5. set vs_installer.exe modify -> writes updated state.json
            .EnqueueHandler((_, _, _) =>
            {
                File.WriteAllText(
                    stateJsonPath,
                    """{"packages":[{"id":"Microsoft.VisualStudio.Workload.CoreEditor"},{"id":"Microsoft.VisualStudio.Workload.ManagedDesktop"},{"id":"Microsoft.VisualStudio.Component.Git"}]}""");
                return new DscToolProcessResult(0, string.Empty, string.Empty, true);
            })
            // 6. set post-install verification vswhere
            .EnqueueResult(0, vsWhereJson)
            // 7. second set (no-op: vswhere only, no vs_installer.exe)
            .EnqueueResult(0, vsWhereJson);

        DscResourceHost host = VisualStudioHostFactory.Create(
            platform: new FakeVisualStudioPlatform(true),
            processRunner: runner,
            vsEnvironment: new FakeVsEnvironment(
                @"C:\vswhere.exe",
                devenvRunning: false,
                localAppDataDir: _root,
                vsInstallerPath: @"C:\vs_installer.exe",
                vsInstancesRootPath: instancesRoot));

        string input = JsonSerializer.Serialize(
            new VsComponentsProperties
            {
                ProductId = "Microsoft.VisualStudio.Product.Enterprise",
                ChannelId = "18",
                VsConfigFile = vsConfigPath,
            },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);

        // 1. get
        StringWriter getOut = new();
        int getExit = await host.RunAsync(["vs-components", "get"], new StringReader(input), getOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, getExit);
        VsComponentsProperties? getState = JsonSerializer.Deserialize(getOut.ToString(), ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);
        Assert.NotNull(getState);
        Assert.False(getState.Configured);
        Assert.Equal(["Microsoft.VisualStudio.Workload.ManagedDesktop", "Microsoft.VisualStudio.Component.Git"], getState.MissingComponents);
        Assert.Single(runner.Invocations);
        Assert.Equal(@"C:\vswhere.exe", runner.Invocations[0].Executable);

        // 2. test
        StringWriter testOut = new();
        int testExit = await host.RunAsync(["vs-components", "test"], new StringReader(input), testOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, testExit);
        string[] testLines = testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(2, testLines.Length);
        Assert.Contains("configured", testLines[1], StringComparison.Ordinal);
        Assert.Contains("missingComponents", testLines[1], StringComparison.Ordinal);

        // 3. what-if
        StringWriter whatIfOut = new();
        int whatIfExit = await host.RunAsync(["vs-components", "set", "--what-if"], new StringReader(input), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, whatIfExit);
        string[] whatIfLines = whatIfOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        VsComponentsProperties? simulated = JsonSerializer.Deserialize(whatIfLines[0], ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);
        Assert.NotNull(simulated);
        Assert.True(simulated.Configured);
        Assert.Empty(simulated.MissingComponents!);
        Assert.Equal(3, runner.Invocations.Count); // still no vs_installer.exe call

        // 4. set
        StringWriter setOut = new();
        int setExit = await host.RunAsync(["vs-components", "set"], new StringReader(input), setOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, setExit);
        string[] setLines = setOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        VsComponentsProperties? after = JsonSerializer.Deserialize(setLines[0], ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);
        Assert.NotNull(after);
        Assert.True(after.Configured);
        Assert.Empty(after.MissingComponents!);
        Assert.Null(after.RestartRequired);

        // Verify exact vs_installer.exe modify arguments
        (string exe, string[] args, _) = runner.Invocations[4];
        Assert.Equal(@"C:\vs_installer.exe", exe);
        Assert.Equal(
            [
                "modify",
                "--installPath",
                vsInstall,
                "--quiet",
                "--norestart",
                "--config",
                Path.GetFullPath(vsConfigPath),
                "--includeRecommended",
            ],
            args);

        // 5. second set is a pure no-op without spawning vs_installer.exe
        StringWriter noopOut = new();
        int noopExit = await host.RunAsync(["vs-components", "set"], new StringReader(input), noopOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, noopExit);
        string[] noopLines = noopOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal("[]", noopLines[1]);
        Assert.Equal(7, runner.Invocations.Count);
        Assert.Single(runner.Invocations, i => i.Executable == @"C:\vs_installer.exe");
    }

    [Fact]
    public async Task ExplicitComponents_ExitCode3010_ReportsRestartRequiredAndPassesAddFlags()
    {
        string vsInstall = Path.Combine(_root, "VS18");
        string instancesRoot = Path.Combine(_root, "_Instances");
        string instanceDir = Path.Combine(instancesRoot, "def67890");
        Directory.CreateDirectory(instanceDir);

        string stateJsonPath = Path.Combine(instanceDir, "state.json");
        await File.WriteAllTextAsync(
            stateJsonPath,
            """{"packages":[{"id":"Microsoft.VisualStudio.Component.Git"}]}""",
            TestContext.Current.CancellationToken);

        string vsWhereJson = BuildVsWhereJson("def67890", vsInstall, "18.0.200.0", "VisualStudio.18.Release");

        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueResult(0, vsWhereJson)
            .EnqueueHandler((_, _, _) =>
            {
                File.WriteAllText(
                    stateJsonPath,
                    """{"packages":[{"id":"Microsoft.VisualStudio.Component.Git"},{"id":"Microsoft.VisualStudio.Workload.NativeDesktop"}]}""");
                return new DscToolProcessResult(3010, "Reboot required", string.Empty, true);
            })
            .EnqueueResult(0, vsWhereJson);

        DscResourceHost host = VisualStudioHostFactory.Create(
            platform: new FakeVisualStudioPlatform(true),
            processRunner: runner,
            vsEnvironment: new FakeVsEnvironment(
                @"C:\vswhere.exe",
                devenvRunning: false,
                localAppDataDir: _root,
                vsInstallerPath: @"C:\vs_installer.exe",
                vsInstancesRootPath: instancesRoot));

        string input = JsonSerializer.Serialize(
            new VsComponentsProperties
            {
                InstallationPath = vsInstall,
                Components = ["Microsoft.VisualStudio.Component.Git", "Microsoft.VisualStudio.Workload.NativeDesktop"],
                IncludeRecommended = false,
                IncludeOptional = true,
            },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);

        StringWriter setOut = new();
        int exit = await host.RunAsync(["vs-components", "set"], new StringReader(input), setOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exit);

        string[] lines = setOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        VsComponentsProperties? after = JsonSerializer.Deserialize(lines[0], ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);
        Assert.NotNull(after);
        Assert.True(after.Configured);
        Assert.Empty(after.MissingComponents!);
        Assert.NotNull(after.RestartRequired);
        Assert.Single(after.RestartRequired);
        Assert.Equal(Environment.MachineName, after.RestartRequired[0].System);

        (string exe, string[] args, _) = runner.Invocations[1];
        Assert.Equal(@"C:\vs_installer.exe", exe);
        Assert.Equal(
            [
                "modify",
                "--installPath",
                vsInstall,
                "--quiet",
                "--norestart",
                "--add",
                "Microsoft.VisualStudio.Workload.NativeDesktop",
                "--includeOptional",
            ],
            args);
    }

    [Fact]
    public async Task MissingInstallation_GetReportsNotConfigured_SetFailsCleanly()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueResult(0, "[]")
            .EnqueueResult(0, "[]");

        DscResourceHost host = VisualStudioHostFactory.Create(
            platform: new FakeVisualStudioPlatform(true),
            processRunner: runner,
            vsEnvironment: new FakeVsEnvironment(
                @"C:\vswhere.exe",
                devenvRunning: false,
                localAppDataDir: _root,
                vsInstallerPath: @"C:\vs_installer.exe",
                vsInstancesRootPath: Path.Combine(_root, "_Instances")));

        string input = JsonSerializer.Serialize(
            new VsComponentsProperties
            {
                ChannelId = "18",
                Components = ["Microsoft.VisualStudio.Workload.ManagedDesktop"],
            },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);

        StringWriter getOut = new();
        int getExit = await host.RunAsync(["vs-components", "get"], new StringReader(input), getOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, getExit);
        VsComponentsProperties? state = JsonSerializer.Deserialize(getOut.ToString(), ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);
        Assert.NotNull(state);
        Assert.False(state.Configured);
        Assert.Equal(["Microsoft.VisualStudio.Workload.ManagedDesktop"], state.MissingComponents);

        StringWriter setErr = new();
        int setExit = await host.RunAsync(["vs-components", "set"], new StringReader(input), new StringWriter(), setErr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Error, setExit);
        Assert.Contains("No matching Visual Studio installation", setErr.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingInputAndNonWindows_ReturnExpectedExitCodes()
    {
        DscResourceHost winHost = VisualStudioHostFactory.Create(
            platform: new FakeVisualStudioPlatform(true),
            processRunner: new FakeProcessRunner(),
            vsEnvironment: new FakeVsEnvironment(@"C:\vswhere.exe", false, _root));

        int inputExit = await winHost.RunAsync(["vs-components", "get"], new StringReader("{}"), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.InvalidInput, inputExit);

        DscResourceHost nonWinHost = VisualStudioHostFactory.Create(
            platform: new FakeVisualStudioPlatform(false),
            processRunner: new FakeProcessRunner(),
            vsEnvironment: new FakeVsEnvironment(@"C:\vswhere.exe", false, _root));

        string validInput = JsonSerializer.Serialize(
            new VsComponentsProperties { Components = ["Microsoft.VisualStudio.Component.Git"] },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);

        int unsupportedExit = await nonWinHost.RunAsync(["vs-components", "get"], new StringReader(validInput), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Unsupported, unsupportedExit);
    }

    [Fact]
    public async Task PostInstallStillMissingWithZeroExit_ThrowsError()
    {
        string vsInstall = Path.Combine(_root, "VS18");
        string instancesRoot = Path.Combine(_root, "_Instances");
        string instanceDir = Path.Combine(instancesRoot, "fail1234");
        Directory.CreateDirectory(instanceDir);
        await File.WriteAllTextAsync(Path.Combine(instanceDir, "state.json"), """{"packages":[]}""", TestContext.Current.CancellationToken);

        string vsWhereJson = BuildVsWhereJson("fail1234", vsInstall, "18.0.100.0", "VisualStudio.18.Release");
        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueResult(0, vsWhereJson)
            .EnqueueResult(0, string.Empty)
            .EnqueueResult(0, vsWhereJson);

        DscResourceHost host = VisualStudioHostFactory.Create(
            platform: new FakeVisualStudioPlatform(true),
            processRunner: runner,
            vsEnvironment: new FakeVsEnvironment(
                @"C:\vswhere.exe",
                false,
                _root,
                vsInstallerPath: @"C:\vs_installer.exe",
                vsInstancesRootPath: instancesRoot));

        string input = JsonSerializer.Serialize(
            new VsComponentsProperties { Components = ["Microsoft.VisualStudio.Component.Missing"] },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);

        StringWriter setErr = new();
        int setExit = await host.RunAsync(["vs-components", "set"], new StringReader(input), new StringWriter(), setErr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Error, setExit);
        Assert.Contains("still missing", setErr.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task JsonRpc_GetAndWhatIf_Succeed()
    {
        string vsInstall = Path.Combine(_root, "VS18");
        string instancesRoot = Path.Combine(_root, "_Instances");
        string instanceDir = Path.Combine(instancesRoot, "rpc12345");
        Directory.CreateDirectory(instanceDir);
        await File.WriteAllTextAsync(
            Path.Combine(instanceDir, "state.json"),
            """{"packages":[{"id":"Microsoft.VisualStudio.Component.Git"}]}""",
            TestContext.Current.CancellationToken);

        string vsWhereJson = BuildVsWhereJson("rpc12345", vsInstall, "18.0.100.0", "VisualStudio.18.Release");
        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueResult(0, vsWhereJson)
            .EnqueueResult(0, vsWhereJson);

        DscResourceHost host = VisualStudioHostFactory.Create(
            platform: new FakeVisualStudioPlatform(true),
            processRunner: runner,
            vsEnvironment: new FakeVsEnvironment(
                @"C:\vswhere.exe",
                false,
                _root,
                vsInstallerPath: @"C:\vs_installer.exe",
                vsInstancesRootPath: instancesRoot));

        using AnonymousPipeServerStream c2sOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream c2sIn = new(PipeDirection.In, c2sOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream s2cOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream s2cIn = new(PipeDirection.In, s2cOut.ClientSafePipeHandle);

        DscJsonRpcServer server = host.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(c2sIn, s2cOut, TestContext.Current.CancellationToken);

        await using (DscJsonRpcClient client = new(s2cIn, c2sOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);

            DscGetResponse getResponse = await client.ResourceGetAsync(
                VsComponentsResource.ResourceType,
                new VsComponentsProperties { Components = ["Microsoft.VisualStudio.Component.Git"] },
                ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties,
                TestContext.Current.CancellationToken);
            Assert.True(getResponse.ActualState.GetProperty("configured").GetBoolean());

            DscSetResponse whatIfResponse = await client.ResourceSetAsync(
                VsComponentsResource.ResourceType,
                new VsComponentsProperties { Components = ["Microsoft.VisualStudio.Component.Git", "Microsoft.VisualStudio.Workload.ManagedDesktop"] },
                ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties,
                whatIf: true,
                TestContext.Current.CancellationToken);
            Assert.True(whatIfResponse.AfterState.GetProperty("configured").GetBoolean());
            Assert.Contains("missingComponents", whatIfResponse.ChangedProperties!);

            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }

    private static string BuildVsWhereJson(string instanceId, string installPath, string version, string channelId)
    {
        string encodedInstallPath = JsonEncodedText.Encode(installPath).ToString();
        return $$"""[{"instanceId":"{{instanceId}}","installationPath":"{{encodedInstallPath}}","installationVersion":"{{version}}","channelId":"{{channelId}}","isComplete":true,"isLaunchable":true,"isRebootRequired":false}]""";
    }
}