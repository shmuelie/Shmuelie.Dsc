using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;
using Shmuelie.Dsc.Tools.VisualStudio;

namespace Shmuelie.Dsc.VisualStudio.Tests;

public sealed class VsInstanceHandlerTests : IDisposable
{
    private const string ProductId = "Microsoft.VisualStudio.Product.Enterprise";
    private const string ChannelId = "VisualStudio.18.Canary";
    private readonly string _root = Path.GetFullPath(".vs-instance-tests-" + Guid.NewGuid().ToString("N"));

    public VsInstanceHandlerTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task GetAndTest_Absent_ReportsExistFalseAndDesiredAbsence()
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]").EnqueueResult(0, "[]").EnqueueResult(0, "[]");
        FakeVsEnvironment environment = CreateEnvironment();
        VsInstanceHandler handler = CreateHandler(runner, environment);
        DscGetResponse get = await handler.GetAsync(Input(), Context(), TestContext.Current.CancellationToken);
        Assert.False(get.ActualState.GetProperty("_exist").GetBoolean());
        Assert.False(get.ActualState.TryGetProperty("instanceId", out _));
        Assert.False(get.ActualState.TryGetProperty("installationPath", out _));
        Assert.False(get.ActualState.TryGetProperty("installationVersion", out _));
        Assert.Equal(3600, get.ActualState.GetProperty("timeoutSeconds").GetInt32());
        Assert.True(get.ActualState.GetProperty("includeRecommended").GetBoolean());

        DscTestResponse needsInstall = await handler.TestAsync(Input(), Context(), TestContext.Current.CancellationToken);
        Assert.False(needsInstall.InDesiredState);
        Assert.Equal(["_exist"], needsInstall.DifferingProperties);
        DscTestResponse needsAbsence = await handler.TestAsync(Input(Desired() with { Exist = false }), Context(), TestContext.Current.CancellationToken);
        Assert.True(needsAbsence.InDesiredState);
        Assert.Empty(needsAbsence.DifferingProperties!);
        Assert.Equal(["-products", ProductId, "-all", "-prerelease", "-format", "json"], runner.Invocations[0].Arguments);
        Assert.Equal(TimeSpan.FromSeconds(30), runner.Invocations[0].Timeout);
        Assert.Empty(environment.SetupRunner.Invocations);
    }

    [Fact]
    public async Task GetAndTest_Present_MatchesExactChannelAndNormalizedPathCaseInsensitively()
    {
        string installationPath = Path.Combine(_root, "VS");
        string json = InstanceJson(installationPath, channelId: ChannelId.ToUpperInvariant(), rebootRequired: true);
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, json).EnqueueResult(0, json);
        VsInstanceHandler handler = CreateHandler(runner, CreateEnvironment());
        VsInstanceProperties desired = Desired() with { InstallPath = Path.Combine(_root, "other", "..", "vs") + Path.DirectorySeparatorChar };

        DscGetResponse get = await handler.GetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.True(get.ActualState.GetProperty("_exist").GetBoolean());
        Assert.Equal("instance123", get.ActualState.GetProperty("instanceId").GetString());
        Assert.Equal(installationPath, get.ActualState.GetProperty("installationPath").GetString());
        Assert.Equal("18.0.100.0", get.ActualState.GetProperty("installationVersion").GetString());
        Assert.Equal(Environment.MachineName, get.ActualState.GetProperty("_restartRequired")[0].GetProperty("system").GetString());
        DscTestResponse test = await handler.TestAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.True(test.InDesiredState);
        Assert.Empty(test.DifferingProperties!);
    }

    [Theory]
    [InlineData("channel")]
    [InlineData("version-prefix")]
    [InlineData("path")]
    public async Task Get_SelectorMismatch_ReportsAbsent(string mismatch)
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, InstanceJson(Path.Combine(_root, "VS")));
        VsInstanceProperties desired = mismatch switch
        {
            "channel" => Desired() with { ChannelId = "VisualStudio.18.Release" },
            "version-prefix" => Desired() with { ChannelId = "18" },
            _ => Desired() with { InstallPath = Path.Combine(_root, "OtherVS") },
        };
        DscGetResponse result = await CreateHandler(runner, CreateEnvironment()).GetAsync(
            Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.False(result.ActualState.GetProperty("_exist").GetBoolean());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3010)]
    [InlineData(862968)]
    public async Task Set_InstallSuccessCodes_RefreshesStateAndReportsRestart(int exitCode)
    {
        string installationPath = Path.Combine(_root, "VS");
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]").EnqueueResult(0, InstanceJson(installationPath));
        FakeVsEnvironment environment = CreateEnvironment();
        environment.SetupRunner.EnqueueResult(exitCode, "installer output", "installer diagnostics");
        DscSetResponse result = await CreateHandler(runner, environment).SetAsync(Input(), Context(), TestContext.Current.CancellationToken);
        Assert.False(result.BeforeState.GetProperty("_exist").GetBoolean());
        Assert.True(result.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal(installationPath, result.AfterState.GetProperty("installationPath").GetString());
        Assert.Equal("instance123", result.AfterState.GetProperty("instanceId").GetString());
        Assert.Equal(["_exist"], result.ChangedProperties);
        Assert.Equal(["wait", "run"], environment.SetupEvents);
        Assert.Equal([TimeSpan.FromSeconds(3600)], environment.SetupWaits);
        Assert.Equal(@"C:\Installer\setup.exe", environment.SetupRunner.Invocations[0].Executable);
        Assert.Equal(TimeSpan.FromSeconds(3600), environment.SetupRunner.Invocations[0].Timeout);
        Assert.Equal(
            ["install", "--productId", ProductId, "--channelId", ChannelId, "--includeRecommended", "--quiet", "--norestart"],
            environment.SetupRunner.Invocations[0].Arguments);
        if (exitCode == 3010)
        {
            Assert.Equal(Environment.MachineName, result.AfterState.GetProperty("_restartRequired")[0].GetProperty("system").GetString());
        }
        else
        {
            Assert.False(result.AfterState.TryGetProperty("_restartRequired", out _));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Set_Install_CustomChannelConfigAndPath_UsesFallbackOrExplicitInstallChannel(bool explicitInstallChannel)
    {
        string installationPath = Path.Combine(_root, "VS Side By Side");
        string configFile = Path.Combine(_root, "initial.vsconfig");
        await File.WriteAllTextAsync(configFile, """{"components":[]}""", TestContext.Current.CancellationToken);
        const string channelUri = "https://example.test/channel?edition=enterprise&version=18";
        const string installChannelUri = "https://example.test/initial";
        VsInstanceProperties desired = Desired() with
        {
            ChannelUri = channelUri,
            InstallChannelUri = explicitInstallChannel ? installChannelUri : null,
            InstallPath = installationPath + Path.DirectorySeparatorChar,
            VsConfigFile = configFile,
            IncludeRecommended = false,
            TimeoutSeconds = 45,
        };
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]").EnqueueResult(0, InstanceJson(installationPath));
        FakeVsEnvironment environment = CreateEnvironment();
        environment.SetupRunner.EnqueueResult(0);
        DscSetResponse result = await CreateHandler(runner, environment).SetAsync(
            Input(desired), Context(), TestContext.Current.CancellationToken);

        Assert.Equal(
            ["install", "--productId", ProductId, "--channelId", ChannelId,
                "--channelUri", channelUri, "--installChannelUri", explicitInstallChannel ? installChannelUri : channelUri,
                "--installPath", installationPath, "--config", configFile, "--quiet", "--norestart"],
            environment.SetupRunner.Invocations[0].Arguments);
        Assert.Equal(explicitInstallChannel ? installChannelUri : channelUri, result.AfterState.GetProperty("installChannelUri").GetString());
        Assert.Equal([TimeSpan.FromSeconds(45)], environment.SetupWaits);
        Assert.Equal(TimeSpan.FromSeconds(45), environment.SetupRunner.Invocations[0].Timeout);
    }

    [Fact]
    public async Task Set_InstallChannelWithoutChannelUri_IsPassedIndependently()
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]").EnqueueResult(0, InstanceJson(_root));
        FakeVsEnvironment environment = CreateEnvironment();
        environment.SetupRunner.EnqueueResult(0);
        await CreateHandler(runner, environment).SetAsync(
            Input(Desired() with { InstallChannelUri = "https://example.test/initial" }), Context(), TestContext.Current.CancellationToken);
        Assert.Equal(
            ["install", "--productId", ProductId, "--channelId", ChannelId, "--installChannelUri", "https://example.test/initial",
                "--includeRecommended", "--quiet", "--norestart"],
            environment.SetupRunner.Invocations[0].Arguments);
    }

    [Theory]
    [InlineData("set")]
    [InlineData("delete")]
    public async Task Uninstall_UsesDetectedPathAndWaitsForSetup(string command)
    {
        string installedPath = Path.Combine(_root, "DetectedVS");
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, InstanceJson(installedPath)).EnqueueResult(0, "[]");
        FakeVsEnvironment environment = CreateEnvironment();
        environment.SetupRunner.EnqueueResult(3010);
        DscResourceHost host = VisualStudioHostFactory.Create(new FakeVisualStudioPlatform(true), runner, environment);
        StringWriter stdout = new();
        StringWriter stderr = new();
        VsInstanceProperties desired = Desired() with { Exist = command == "delete", VsConfigFile = Path.Combine(_root, "not-needed.vsconfig") };
        int exit = await host.RunAsync(["vs-instance", command], new StringReader(Serialize(desired)), stdout, stderr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exit);
        Assert.Equal(
            ["uninstall", "--installPath", installedPath, "--quiet", "--norestart"],
            Assert.Single(environment.SetupRunner.Invocations).Arguments);
        Assert.Equal(["wait", "run"], environment.SetupEvents);
        if (command == "set")
        {
            using JsonDocument state = JsonDocument.Parse(stdout.ToString().Split('\n')[0]);
            Assert.False(state.RootElement.GetProperty("_exist").GetBoolean());
            Assert.False(state.RootElement.TryGetProperty("installationPath", out _));
            Assert.Equal(Environment.MachineName, state.RootElement.GetProperty("_restartRequired")[0].GetProperty("system").GetString());
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Set_Converged_IsNoOp(bool exists)
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, exists ? InstanceJson(_root) : "[]");
        FakeVsEnvironment environment = CreateEnvironment();
        DscSetResponse result = await CreateHandler(runner, environment).SetAsync(
            Input(Desired() with { Exist = exists, VsConfigFile = Path.Combine(_root, "not-needed.vsconfig") }),
            Context(), TestContext.Current.CancellationToken);
        Assert.Equal(result.BeforeState.GetRawText(), result.AfterState.GetRawText());
        Assert.Empty(result.ChangedProperties!);
        Assert.Empty(environment.SetupWaits);
        Assert.Empty(environment.SetupRunner.Invocations);
    }

    [Fact]
    public async Task Delete_Absent_IsNoOp()
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]");
        FakeVsEnvironment environment = CreateEnvironment();
        await CreateHandler(runner, environment).DeleteAsync(Input(), Context(), TestContext.Current.CancellationToken);
        Assert.Empty(environment.SetupEvents);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Set_WhatIf_SimulatesInstallOrUninstallWithoutSetup(bool install)
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, install ? "[]" : InstanceJson(_root));
        FakeVsEnvironment environment = CreateEnvironment(setupExePath: null);
        DscResourceHost host = VisualStudioHostFactory.Create(new FakeVisualStudioPlatform(true), runner, environment);
        StringWriter stdout = new();
        StringWriter stderr = new();
        int exit = await host.RunAsync(["vs-instance", "set", "--what-if"],
            new StringReader(Serialize(Desired() with { Exist = install })), stdout, stderr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exit);
        string[] lines = stdout.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        using JsonDocument state = JsonDocument.Parse(lines[0]);
        Assert.Equal(install, state.RootElement.GetProperty("_exist").GetBoolean());
        Assert.Equal("""["_exist"]""", lines[1].Trim());
        Assert.Empty(environment.SetupEvents);
        Assert.Single(runner.Invocations);
        Assert.Contains("WhatIf:", stderr.ToString());
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(1603, true)]
    [InlineData(0, false)]
    public async Task Set_SetupFailure_IncludesCapturedOutput(int exitCode, bool found)
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]");
        FakeVsEnvironment environment = CreateEnvironment();
        environment.SetupRunner.EnqueueResult(exitCode, "stdout details", "stderr details", found);
        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(runner, environment).SetAsync(Input(), Context(), TestContext.Current.CancellationToken));
        Assert.Contains($"exit {exitCode}", exception.Message);
        Assert.Contains("stdout details", exception.Message);
        Assert.Contains("stderr details", exception.Message);
        Assert.Single(runner.Invocations);
    }

    [Fact]
    public async Task Set_WaitsForActiveSetupBeforeStartingInstaller()
    {
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]").EnqueueResult(0, InstanceJson(_root));
        FakeVsEnvironment environment = new(@"C:\Installer\vswhere.exe", false, _root, setupExePath: @"C:\Installer\setup.exe")
        {
            SetupWaitHandler = token => release.Task.WaitAsync(token),
        };
        environment.SetupRunner.EnqueueResult(0);
        Task<DscSetResponse> set = CreateHandler(runner, environment).SetAsync(Input(), Context(), TestContext.Current.CancellationToken);
        try
        {
            Assert.Equal(["wait"], environment.SetupEvents);
            Assert.Empty(environment.SetupRunner.Invocations);
            Assert.False(set.IsCompleted);
        }
        finally
        {
            release.SetResult();
        }

        DscSetResponse result = await set;
        Assert.True(result.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal(["wait", "run"], environment.SetupEvents);
    }

    [Fact]
    public async Task Set_ActiveSetupTimeout_DoesNotStartInstaller()
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]");
        FakeVsEnvironment environment = new(@"C:\Installer\vswhere.exe", false, _root, setupExePath: @"C:\Installer\setup.exe")
        {
            SetupWaitHandler = _ => throw new TimeoutException("Active setup is still running."),
        };
        await Assert.ThrowsAsync<TimeoutException>(() =>
            CreateHandler(runner, environment).SetAsync(Input(), Context(), TestContext.Current.CancellationToken));
        Assert.Equal(["wait"], environment.SetupEvents);
        Assert.Empty(environment.SetupRunner.Invocations);
    }

    [Fact]
    public async Task Set_MissingConfigFile_RejectsBeforeWaitingOrLaunching()
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]");
        FakeVsEnvironment environment = CreateEnvironment();
        DscResourceInputException exception = await Assert.ThrowsAsync<DscResourceInputException>(() =>
            CreateHandler(runner, environment).SetAsync(
                Input(Desired() with { VsConfigFile = Path.Combine(_root, "missing.vsconfig") }), Context(), TestContext.Current.CancellationToken));
        Assert.Contains("does not exist", exception.Message);
        Assert.Empty(environment.SetupEvents);
    }

    [Fact]
    public async Task Set_MissingInstaller_FailsWithoutWaiting()
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]");
        FakeVsEnvironment environment = CreateEnvironment(setupExePath: null);
        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(runner, environment).SetAsync(Input(), Context(), TestContext.Current.CancellationToken));
        Assert.Contains("setup.exe was not found", exception.Message);
        Assert.Empty(environment.SetupEvents);
    }

    [Theory]
    [InlineData("productId", "empty")]
    [InlineData("channelId", "whitespace")]
    [InlineData("channelId", "option")]
    [InlineData("channelUri", "empty")]
    [InlineData("installChannelUri", "control")]
    [InlineData("installPath", "whitespace")]
    [InlineData("vsConfigFile", "control")]
    [InlineData("timeoutSeconds", "zero")]
    [InlineData("timeoutSeconds", "negative")]
    public async Task Get_InvalidInput_RejectsBeforeDiscovery(string property, string invalidKind)
    {
        string value = invalidKind switch { "empty" => "", "whitespace" => " ", "option" => "-all", _ => "bad\nvalue" };
        VsInstanceProperties desired = property switch
        {
            "productId" => Desired() with { ProductId = value },
            "channelId" => Desired() with { ChannelId = value },
            "channelUri" => Desired() with { ChannelUri = value },
            "installChannelUri" => Desired() with { InstallChannelUri = value },
            "installPath" => Desired() with { InstallPath = value },
            "vsConfigFile" => Desired() with { VsConfigFile = value },
            _ => Desired() with { TimeoutSeconds = invalidKind == "zero" ? 0 : -1 },
        };
        FakeProcessRunner runner = new();
        DscResourceInputException exception = await Assert.ThrowsAsync<DscResourceInputException>(() =>
            CreateHandler(runner, CreateEnvironment()).GetAsync(Input(desired), Context(), TestContext.Current.CancellationToken));
        Assert.Contains(property, exception.Message);
        Assert.Empty(runner.Invocations);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"productId":"P"}""")]
    [InlineData("""{"channelId":"VisualStudio.18.Canary"}""")]
    [InlineData("""{"productId":null,"channelId":"VisualStudio.18.Canary"}""")]
    public async Task Get_MissingRequiredProperties_ReturnsInvalidInput(string json)
    {
        FakeProcessRunner runner = new();
        DscResourceHost host = VisualStudioHostFactory.Create(new FakeVisualStudioPlatform(true), runner, CreateEnvironment());
        int exit = await host.RunAsync(["vs-instance", "get"], new StringReader(json),
            new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.InvalidInput, exit);
        Assert.Empty(runner.Invocations);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("test")]
    [InlineData("set")]
    [InlineData("delete")]
    public async Task NonWindows_ReturnsUnsupportedWithoutDiscovery(string command)
    {
        FakeProcessRunner runner = new();
        DscResourceHost host = VisualStudioHostFactory.Create(new FakeVisualStudioPlatform(false), runner, CreateEnvironment());
        int exit = await host.RunAsync(["vs-instance", command], new StringReader(Serialize(Desired())),
            new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Unsupported, exit);
        Assert.Empty(runner.Invocations);
    }

    [Fact]
    public async Task Get_DiscoveryFailure_PreservesDiagnostics()
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(1, "discovery stdout", "discovery stderr");
        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(runner, CreateEnvironment()).GetAsync(Input(), Context(), TestContext.Current.CancellationToken));
        Assert.Contains("discovery stdout", exception.Message);
        Assert.Contains("discovery stderr", exception.Message);
    }

    [Fact]
    public async Task Get_MissingVsWhere_ReportsAbsent()
    {
        FakeProcessRunner runner = new();
        FakeVsEnvironment environment = new(null, false, _root);
        DscGetResponse response = await CreateHandler(runner, environment).GetAsync(Input(), Context(), TestContext.Current.CancellationToken);
        Assert.False(response.ActualState.GetProperty("_exist").GetBoolean());
        Assert.Empty(runner.Invocations);
    }

    [Fact]
    public void ResourceAndTypedDocument_RoundTripWithStructuralRestartEquality()
    {
        VsInstanceProperties left = Desired() with
        {
            ChannelUri = "https://example.test/channel",
            InstallChannelUri = "https://example.test/initial",
            InstallPath = _root,
            VsConfigFile = "initial.vsconfig",
            IncludeRecommended = true,
            TimeoutSeconds = 3600,
            Exist = true,
            InstanceId = "instance123",
            InstallationPath = _root,
            InstallationVersion = "18.0.100.0",
            RestartRequired = [new DscRestartRequired { System = "PC" }],
        };
        VsInstanceProperties right = JsonSerializer.Deserialize(Serialize(left),
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceProperties)!;
        Assert.NotSame(left.RestartRequired, right.RestartRequired);
        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.NotEqual(left, right with { RestartRequired = [new DscRestartRequired { System = "OtherPC" }] });
        Assert.NotEqual(left, right with { RestartRequired = null });
        VsInstanceResource resource = new() { Name = "VS", Properties = left };
        DscTypedConfigurationDocument<VsInstanceResource> document = new()
        {
            Schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
            Resources = [resource],
        };
        string json = JsonSerializer.Serialize(document,
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentVsInstanceResource);
        DscTypedConfigurationDocument<VsInstanceResource>? reparsed = JsonSerializer.Deserialize(json,
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentVsInstanceResource);
        Assert.NotNull(reparsed);
        Assert.Equal(resource, Assert.Single(reparsed.Resources!));
        Assert.Equal(VsInstanceResource.ResourceType, reparsed.Resources![0].Type);
    }

    [Fact]
    public async Task SetupRunner_DrainsBothStreamsAndUsesWindowsWorkingDirectory()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        DefaultVsEnvironment environment = new(new FakeProcessRunner());
        string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        DscToolProcessResult result = await environment.RunSetupProcessAsync(powershell,
            ["-NoProfile", "-NonInteractive", "-Command",
                "[Console]::Out.WriteLine([Environment]::CurrentDirectory); [Console]::Out.Write(('o' * 131072)); [Console]::Error.Write(('e' * 131072)); exit 0"],
            TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.Equal(0, result.ExitCode);
        Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), result.StandardOutput, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(new string('o', 131072), result.StandardOutput);
        Assert.Equal(new string('e', 131072), result.StandardError);
    }

    [Fact]
    public async Task SetupRunner_Cancellation_TerminatesStartedProcess()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(2));
        DefaultVsEnvironment environment = new(new FakeProcessRunner());
        string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => environment.RunSetupProcessAsync(powershell,
            ["-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 60"],
            TimeSpan.FromSeconds(30), cancellation.Token));
    }

    [Fact]
    public async Task ActiveSetupWait_Cancellation_IsPreserved()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        DefaultVsEnvironment environment = new(new FakeProcessRunner());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            environment.WaitForActiveSetupProcessesAsync(TimeSpan.FromSeconds(30), cancellation.Token));
    }

    [Fact]
    public async Task SetupRunner_Timeout_TerminatesStartedProcess()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        DefaultVsEnvironment environment = new(new FakeProcessRunner());
        string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(() => environment.RunSetupProcessAsync(powershell,
            ["-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 60"],
            TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
        Assert.Contains("timed out", exception.Message);
    }

    private static VsInstanceProperties Desired() => new() { ProductId = ProductId, ChannelId = ChannelId };

    private FakeVsEnvironment CreateEnvironment(string? setupExePath = @"C:\Installer\setup.exe") =>
        new(@"C:\Installer\vswhere.exe", false, _root, setupExePath: setupExePath);

    private static VsInstanceHandler CreateHandler(FakeProcessRunner runner, FakeVsEnvironment environment) =>
        new(new FakeVisualStudioPlatform(true), runner, environment);

    private static string Serialize(VsInstanceProperties desired) =>
        JsonSerializer.Serialize(desired, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceProperties);

    private static JsonElement Input(VsInstanceProperties? desired = null) =>
        JsonSerializer.SerializeToElement(desired ?? Desired(), ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceProperties);

    private static DscResourceContext Context() =>
        new(VsInstanceResource.ResourceType, DscExecutionKind.Actual, static (_, _, _) => Task.CompletedTask, static (_, _, _) => Task.CompletedTask);

    private static string InstanceJson(string path, string channelId = ChannelId, bool rebootRequired = false) => $$"""
        [{"instanceId":"instance123","installationPath":"{{JsonEncodedText.Encode(path)}}",
          "installationVersion":"18.0.100.0","channelId":"{{channelId}}",
          "isRebootRequired":{{(rebootRequired ? "true" : "false")}}}]
        """;
}