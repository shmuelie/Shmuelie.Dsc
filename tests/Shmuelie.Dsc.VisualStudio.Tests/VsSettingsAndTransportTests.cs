using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;
using Shmuelie.Dsc.Tools.VisualStudio;

namespace Shmuelie.Dsc.VisualStudio.Tests;

public sealed class VsSettingsAndTransportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-vs-tests-" + Guid.NewGuid().ToString("N"));

    public VsSettingsAndTransportTests()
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

    private static DscResourceContext CreateContext(string resourceType, bool whatIf = false) =>
        new(
            resourceType,
            whatIf ? DscExecutionKind.WhatIf : DscExecutionKind.Actual,
            (_, _, _) => Task.CompletedTask,
            (_, _, _) => Task.CompletedTask);

    private static JsonElement ToElement<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.SerializeToElement(value, typeInfo);

    [Fact]
    public async Task ManifestPrint_EmitsAllFiveVisualStudioResources()
    {
        DscResourceHost host = VisualStudioHostFactory.Create(new FakeVisualStudioPlatform(false), new FakeProcessRunner());
        StringWriter stdout = new();

        int exitCode = await host.RunAsync(["manifest", "print"], TextReader.Null, stdout, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exitCode);

        DscResourceManifestList? list = JsonSerializer.Deserialize(stdout.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Equal(5, list.Resources.Count);
        Assert.Contains(list.Resources, manifest => manifest.Type == VsExtensionListResource.ResourceType);
        Assert.All(list.Resources, manifest => Assert.StartsWith("Shmuelie.Dsc.VisualStudio/", manifest.Type, StringComparison.Ordinal));
    }

    [Fact]
    public async Task VsSettings_SelectsNewestInstance_BlocksWhenDevenvRunning_AndWritesStampAfterImport()
    {
        string settingsFile = Path.Combine(_root, "my.vssettings");
        File.WriteAllText(settingsFile, "<UserSettings />");
        string devenvPath = Path.Combine(_root, "devenv.exe");
        File.WriteAllText(devenvPath, "stub");
        string localAppData = Path.Combine(_root, "LocalAppData");

        string escapedRoot = _root.Replace("\\", "\\\\", StringComparison.Ordinal);
        string escapedDevenv = devenvPath.Replace("\\", "\\\\", StringComparison.Ordinal);
        string vsWhereJson = $$"""
            [
              {
                "instanceId": "1111aaaa",
                "installationPath": "{{escapedRoot}}",
                "installationVersion": "18.0.100.1",
                "channelId": "VisualStudio.18.Release",
                "productPath": "{{escapedDevenv}}"
              },
              {
                "instanceId": "2222bbbb",
                "installationPath": "{{escapedRoot}}",
                "installationVersion": "18.2.200.5",
                "channelId": "VisualStudio.18.Release",
                "productPath": "{{escapedDevenv}}"
              }
            ]
            """;

        FakeProcessRunner runningRunner = new FakeProcessRunner().EnqueueResult(0, vsWhereJson);
        VsSettingsHandler blockedHandler = new(
            new FakeVisualStudioPlatform(true),
            runningRunner,
            new FakeVsEnvironment("/vswhere.exe", devenvRunning: true, localAppData));

        JsonElement input = ToElement(
            new VsSettingsProperties
            {
                ProductId = "Microsoft.VisualStudio.Product.Enterprise",
                ChannelId = "18",
                SettingsFile = settingsFile,
                TimeoutSeconds = 90,
                LocalAppDataDir = localAppData,
            },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsSettingsProperties);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => blockedHandler.SetAsync(input, CreateContext(blockedHandler.ResourceType), TestContext.Current.CancellationToken));

        string settingsDir = Path.Combine(localAppData, "Microsoft", "VisualStudio", "18.0_2222bbbb", "Settings");
        Directory.CreateDirectory(settingsDir);
        File.WriteAllText(Path.Combine(settingsDir, "CurrentSettings.vssettings"), "<UserSettings />");

        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueResult(0, vsWhereJson)
            .EnqueueResult(0, "")
            .EnqueueResult(0, vsWhereJson);

        VsSettingsHandler handler = new(
            new FakeVisualStudioPlatform(true),
            runner,
            new FakeVsEnvironment("/vswhere.exe", devenvRunning: false, localAppData));

        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("inSync").GetBoolean());
        Assert.Contains("-all", runner.Invocations[0].Arguments);
        Assert.Equal(TimeSpan.FromSeconds(90), runner.Invocations[1].Timeout);
        Assert.Equal(["/NoSplash", "/ResetSettings", settingsFile, "/Command", "File.Exit"], runner.Invocations[1].Arguments);

        DscTestResponse after = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(after.InDesiredState);
    }

    [Fact]
    public async Task VsSettings_PrefersHealthyInstance_AcceptsLaunchableRebootPending_AndExplainsUnlaunchable()
    {
        string settingsFile = Path.Combine(_root, "reboot.vssettings");
        File.WriteAllText(settingsFile, "<UserSettings />");
        string devenvPath = Path.Combine(_root, "devenv-reboot.exe");
        File.WriteAllText(devenvPath, "stub");
        string localAppData = Path.Combine(_root, "LocalAppDataReboot");
        string escapedRoot = _root.Replace("\\", "\\\\", StringComparison.Ordinal);
        string escapedDevenv = devenvPath.Replace("\\", "\\\\", StringComparison.Ordinal);

        string mixedJson = $$"""
            [
              {
                "instanceId": "healthy1",
                "installationPath": "{{escapedRoot}}",
                "installationVersion": "18.0.100.1",
                "channelId": "VisualStudio.18.Release",
                "productPath": "{{escapedDevenv}}",
                "isComplete": true,
                "isLaunchable": true,
                "isRebootRequired": false
              },
              {
                "instanceId": "reboot99",
                "installationPath": "{{escapedRoot}}",
                "installationVersion": "18.5.900.9",
                "channelId": "VisualStudio.18.Release",
                "productPath": "{{escapedDevenv}}",
                "isComplete": true,
                "isLaunchable": true,
                "isRebootRequired": true
              }
            ]
            """;

        VsWhereHelper.VsInstanceInfo? preferred = VsSettingsHandler.SelectBestInstance(mixedJson, "18");
        Assert.NotNull(preferred);
        Assert.Equal("healthy1", preferred.InstanceId);

        string launchableRebootJson = $$"""
            [
              {
                "instanceId": "rebootok",
                "installationPath": "{{escapedRoot}}",
                "installationVersion": "18.1.0.0",
                "channelId": "VisualStudio.18.Release",
                "productPath": "{{escapedDevenv}}",
                "isComplete": true,
                "isLaunchable": true,
                "isRebootRequired": true
              }
            ]
            """;

        FakeProcessRunner launchableRunner = new FakeProcessRunner()
            .EnqueueResult(0, launchableRebootJson)
            .EnqueueResult(0, "");
        VsSettingsHandler launchableHandler = new(
            new FakeVisualStudioPlatform(true),
            launchableRunner,
            new FakeVsEnvironment("/vswhere.exe", devenvRunning: false, localAppData));

        JsonElement input = ToElement(
            new VsSettingsProperties
            {
                ProductId = "Microsoft.VisualStudio.Product.Enterprise",
                ChannelId = "18",
                SettingsFile = settingsFile,
                LocalAppDataDir = localAppData,
            },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsSettingsProperties);

        DscSetResponse launchableSet = await launchableHandler.SetAsync(input, CreateContext(launchableHandler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(launchableSet.AfterState.GetProperty("inSync").GetBoolean());

        string unlaunchableRebootJson = $$"""
            [
              {
                "instanceId": "rebootno",
                "installationPath": "{{escapedRoot}}",
                "installationVersion": "18.1.0.0",
                "channelId": "VisualStudio.18.Release",
                "productPath": "{{escapedDevenv}}",
                "isComplete": false,
                "isLaunchable": false,
                "isRebootRequired": true
              }
            ]
            """;

        FakeProcessRunner unlaunchableRunner = new FakeProcessRunner()
            .EnqueueResult(0, unlaunchableRebootJson)
            .EnqueueResult(0, unlaunchableRebootJson);
        VsSettingsHandler unlaunchableHandler = new(
            new FakeVisualStudioPlatform(true),
            unlaunchableRunner,
            new FakeVsEnvironment("/vswhere.exe", devenvRunning: false, localAppData));

        DscTestResponse unlaunchableTest = await unlaunchableHandler.TestAsync(input, CreateContext(unlaunchableHandler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(unlaunchableTest.InDesiredState);

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => unlaunchableHandler.SetAsync(input, CreateContext(unlaunchableHandler.ResourceType), TestContext.Current.CancellationToken));
        Assert.Contains("requires a system reboot", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}