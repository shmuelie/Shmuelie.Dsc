using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;
using Shmuelie.Dsc.Tools.Windows;

namespace Shmuelie.Dsc.Windows.Tests;

public sealed class WindowsResourceHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-win-tests-" + Guid.NewGuid().ToString("N"));

    public static bool IsWindows => OperatingSystem.IsWindows();

    public WindowsResourceHandlerTests()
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
    public async Task NonWindowsPlatform_ReturnsUnsupportedExitCode()
    {
        DscResourceHost host = WindowsHostFactory.Create(platform: new FakeWindowsPlatform(false));
        StringWriter stderr = new();
        int exit = await host.RunAsync(
            ["registry-json-string", "get"],
            new StringReader("""{"keyPath":"HKCU:\\Software\\Test","valueName":"Val","jsonFile":"a.json"}"""),
            new StringWriter(),
            stderr,
            TestContext.Current.CancellationToken);

        Assert.Equal(DscHostExitCodes.Unsupported, exit);
        Assert.Contains("Windows only", stderr.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RegistryJsonString_PreservesSingleElementArrayAndNesting_AndSupportsWhatIf()
    {
        string jsonFile = Path.Combine(_root, "layout.json");
        File.WriteAllText(jsonFile, """
            {
              "pinnedList": [
                { "packagedAppId": "Contoso.App" }
              ],
              "nested": { "a": { "b": { "c": [1] } } }
            }
            """);

        FakeRegistryStore store = new();
        RegistryJsonStringHandler handler = new(new FakeWindowsPlatform(true), store);
        JsonElement input = ToElement(
            new RegistryJsonStringProperties { KeyPath = @"HKCU:\Software\Test", ValueName = "Layout", JsonFile = jsonFile },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringProperties);

        DscTestResponse before = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(before.InDesiredState);

        DscSetResponse dryRun = await handler.SetAsync(input, CreateContext(handler.ResourceType, whatIf: true), TestContext.Current.CancellationToken);
        Assert.True(dryRun.AfterState.GetProperty("inSync").GetBoolean());
        Assert.Empty(store.Values);

        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("inSync").GetBoolean());
        Assert.Equal(["inSync"], set.ChangedProperties);
        Assert.Equal(
            """{"pinnedList":[{"packagedAppId":"Contoso.App"}],"nested":{"a":{"b":{"c":[1]}}}}""",
            store.Values[(@"HKCU:\Software\Test", "Layout")]);

        DscTestResponse after = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(after.InDesiredState);

        DscSetResponse idempotent = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Empty(idempotent.ChangedProperties!);
    }

    [Fact]
    public async Task LocalGroupMember_MatchesQualifiedAndLeafNames_AndAddsOnlyMissing()
    {
        FakeLocalGroupStore store = new();
        store.Groups["Hyper-V Administrators"] = [@"CONTOSO\alice", @"MACHINE\existing"];

        LocalGroupMemberHandler handler = new(new FakeWindowsPlatform(true), store);
        JsonElement input = ToElement(
            new LocalGroupMemberProperties
            {
                GroupName = "Hyper-V Administrators",
                Members = ["alice", @"CONTOSO\bob"],
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberProperties);

        DscTestResponse before = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(before.InDesiredState);
        Assert.Equal(["members"], before.DifferingProperties);

        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Single(store.AddCalls);
        Assert.Equal([@"CONTOSO\bob"], store.AddCalls[0].Added);
        Assert.Equal(["members"], set.ChangedProperties);

        // Existing unrelated member preserved (additive)
        Assert.Contains(@"MACHINE\existing", store.Groups["Hyper-V Administrators"]);

        DscTestResponse after = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(after.InDesiredState);
    }

    [Fact]
    public async Task ScheduledTask_PropertyDrivenAndXmlRoundTrip_NormalizesRunLevel()
    {
        FakeScheduledTaskStore store = new();
        ScheduledTaskHandler handler = new(new FakeWindowsPlatform(true), store);

        JsonElement propInput = ToElement(
            new ScheduledTaskProperties
            {
                Name = "UserSetup",
                Execute = @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe",
                Arguments = "-NoProfile -File C:\\Setup\\Run.ps1",
                GroupId = "S-1-5-32-545",
                RunLevel = "HighestAvailable",
                TriggerAtLogOn = true,
                AllowStartIfOnBatteries = true,
                ExecutionTimeLimitHours = 2,
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);

        DscTestResponse before = await handler.TestAsync(propInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(before.InDesiredState);

        DscSetResponse set = await handler.SetAsync(propInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("registered").GetBoolean());
        Assert.Equal("Highest", set.AfterState.GetProperty("runLevel").GetString());
        Assert.Single(store.RegisteredXml);

        DscTestResponse after = await handler.TestAsync(propInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(after.InDesiredState);

        // Mutual exclusivity validation
        await Assert.ThrowsAsync<DscResourceInputException>(
            () => handler.TestAsync(
                ToElement(
                    new ScheduledTaskProperties { Name = "Bad", XmlPath = "a.xml", Execute = "cmd.exe" },
                    ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties),
                CreateContext(handler.ResourceType),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ScheduledTask_MatchesUserIdAndGroupIdBySid_InPropertyAndXmlModes()
    {
        FakeWindowsPrincipalResolver resolver = new();
        resolver.Sids["SYSTEM"] = "S-1-5-18";
        resolver.Sids[@"NT AUTHORITY\SYSTEM"] = "S-1-5-18";
        resolver.Sids["S-1-5-18"] = "S-1-5-18";
        resolver.Sids["S-1-5-19"] = "S-1-5-19";
        resolver.Sids[@"CONTOSO\alice"] = "S-1-5-21-100-200-300-1001";
        resolver.Sids["S-1-5-21-100-200-300-1001"] = "S-1-5-21-100-200-300-1001";
        resolver.Sids[@"BUILTIN\Administrators"] = "S-1-5-32-544";
        resolver.Sids["S-1-5-32-544"] = "S-1-5-32-544";

        FakeScheduledTaskStore store = new() { StoredPrincipalNormalizer = resolver };
        ScheduledTaskHandler handler = new(new FakeWindowsPlatform(true), store, resolver);

        // Property-driven userId: Task Scheduler persists "SYSTEM" as "S-1-5-18"
        JsonElement systemInput = ToElement(
            new ScheduledTaskProperties
            {
                Name = "Contoso-LogonAudit",
                Execute = @"C:\Windows\System32\cmd.exe",
                Arguments = "/c echo audit",
                UserId = "SYSTEM",
                RunLevel = "Highest",
                TriggerAtLogOn = true,
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);

        DscSetResponse firstSet = await handler.SetAsync(systemInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Equal("S-1-5-18", firstSet.AfterState.GetProperty("userId").GetString());
        Assert.Equal(["registered"], firstSet.ChangedProperties);
        Assert.Single(store.RegisteredXml);

        DscTestResponse systemTest = await handler.TestAsync(systemInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(systemTest.InDesiredState);
        Assert.Empty(systemTest.DifferingProperties);

        DscSetResponse secondSet = await handler.SetAsync(systemInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Empty(secondSet.ChangedProperties!);
        Assert.Single(store.RegisteredXml);

        // Qualified alias matches the same stored SID
        JsonElement qualifiedSystemInput = ToElement(
            new ScheduledTaskProperties
            {
                Name = "Contoso-LogonAudit",
                Execute = @"C:\Windows\System32\cmd.exe",
                Arguments = "/c echo audit",
                UserId = @"NT AUTHORITY\SYSTEM",
                RunLevel = "Highest",
                TriggerAtLogOn = true,
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);

        DscTestResponse qualifiedTest = await handler.TestAsync(qualifiedSystemInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(qualifiedTest.InDesiredState);

        // Different or unresolvable userId reports drift without throwing
        JsonElement otherUserInput = ToElement(
            new ScheduledTaskProperties
            {
                Name = "Contoso-LogonAudit",
                Execute = @"C:\Windows\System32\cmd.exe",
                Arguments = "/c echo audit",
                UserId = @"CONTOSO\alice",
                RunLevel = "Highest",
                TriggerAtLogOn = true,
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);
        Assert.False((await handler.TestAsync(otherUserInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).InDesiredState);

        JsonElement unknownUserInput = ToElement(
            new ScheduledTaskProperties
            {
                Name = "Contoso-LogonAudit",
                Execute = @"C:\Windows\System32\cmd.exe",
                Arguments = "/c echo audit",
                UserId = @"UNKNOWN\ghost",
                RunLevel = "Highest",
                TriggerAtLogOn = true,
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);
        Assert.False((await handler.TestAsync(unknownUserInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).InDesiredState);

        // Property-driven groupId: "BUILTIN\Administrators" matches stored "S-1-5-32-544"
        JsonElement groupInput = ToElement(
            new ScheduledTaskProperties
            {
                Name = "AdminTask",
                Execute = @"C:\Windows\System32\cmd.exe",
                GroupId = @"BUILTIN\Administrators",
                RunLevel = "Highest",
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);

        _ = await handler.SetAsync(groupInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Equal("S-1-5-32-544", store.Tasks["AdminTask"].GroupId);
        Assert.True((await handler.TestAsync(groupInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).InDesiredState);
        Assert.Empty((await handler.SetAsync(groupInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).ChangedProperties!);

        // Requesting UserId against a GroupId-only task reports drift
        JsonElement userAgainstGroupTask = ToElement(
            new ScheduledTaskProperties
            {
                Name = "AdminTask",
                Execute = @"C:\Windows\System32\cmd.exe",
                UserId = "SYSTEM",
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);
        Assert.False((await handler.TestAsync(userAgainstGroupTask, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).InDesiredState);

        // XML-driven mode: username and group name in XML match SIDs returned by Task Scheduler
        string userXmlPath = Path.Combine(_root, "user-task.xml");
        File.WriteAllText(
            userXmlPath,
            SchtasksScheduledTaskStore.BuildTaskXml(
                @"C:\Windows\System32\cmd.exe",
                "/c whoami",
                groupId: null,
                userId: @"CONTOSO\alice",
                normalizedRunLevel: "Limited",
                triggerAtLogOn: false,
                allowStartIfOnBatteries: false,
                executionTimeLimitHours: 0));

        JsonElement userXmlInput = ToElement(
            new ScheduledTaskProperties { Name = "XmlUserTask", XmlPath = userXmlPath },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);
        _ = await handler.SetAsync(userXmlInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Equal("S-1-5-21-100-200-300-1001", store.Tasks["XmlUserTask"].UserId);
        Assert.True((await handler.TestAsync(userXmlInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).InDesiredState);

        string groupXmlPath = Path.Combine(_root, "group-task.xml");
        File.WriteAllText(
            groupXmlPath,
            SchtasksScheduledTaskStore.BuildTaskXml(
                @"C:\Windows\System32\cmd.exe",
                null,
                groupId: @"BUILTIN\Administrators",
                userId: null,
                normalizedRunLevel: "Highest",
                triggerAtLogOn: false,
                allowStartIfOnBatteries: false,
                executionTimeLimitHours: 0));

        JsonElement groupXmlInput = ToElement(
            new ScheduledTaskProperties { Name = "XmlGroupTask", XmlPath = groupXmlPath },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);
        _ = await handler.SetAsync(groupXmlInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Equal("S-1-5-32-544", store.Tasks["XmlGroupTask"].GroupId);
        Assert.True((await handler.TestAsync(groupXmlInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).InDesiredState);

        // Reverse direction (desired SID vs stored account name) and alias-vs-alias both match
        store.Tasks["ReverseTask"] = new ScheduledTaskInfo(
            "ReverseTask",
            [new ScheduledTaskActionInfo(@"C:\Windows\System32\cmd.exe", string.Empty)],
            UserId: @"NT AUTHORITY\SYSTEM",
            GroupId: string.Empty,
            RunLevel: "HighestAvailable",
            HasLogonTrigger: false,
            AllowStartIfOnBatteries: false,
            ExecutionTimeLimit: null);

        JsonElement desiredSidInput = ToElement(
            new ScheduledTaskProperties
            {
                Name = "ReverseTask",
                Execute = @"C:\Windows\System32\cmd.exe",
                UserId = "S-1-5-18",
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);
        Assert.True((await handler.TestAsync(desiredSidInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).InDesiredState);

        JsonElement desiredAliasInput = ToElement(
            new ScheduledTaskProperties
            {
                Name = "ReverseTask",
                Execute = @"C:\Windows\System32\cmd.exe",
                UserId = "SYSTEM",
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);
        Assert.True((await handler.TestAsync(desiredAliasInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).InDesiredState);

        // Mismatched SIDs (SYSTEM vs LOCAL SERVICE) do not match
        store.Tasks["LocalServiceTask"] = store.Tasks["ReverseTask"] with { Name = "LocalServiceTask", UserId = "S-1-5-19" };
        JsonElement mismatchSidInput = ToElement(
            new ScheduledTaskProperties
            {
                Name = "LocalServiceTask",
                Execute = @"C:\Windows\System32\cmd.exe",
                UserId = "SYSTEM",
            },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);
        Assert.False((await handler.TestAsync(mismatchSidInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken)).InDesiredState);
    }

    [Fact(Skip = "Requires Windows native principal APIs.", SkipUnless = nameof(IsWindows))]
    public void NativeWindowsPrincipalResolver_ResolvesWellKnownPrincipalsOnWindows()
    {
        NativeWindowsPrincipalResolver resolver = NativeWindowsPrincipalResolver.Shared;

        Assert.Equal("S-1-5-18", resolver.TryResolveToSid("SYSTEM"));
        Assert.Equal("S-1-5-18", resolver.TryResolveToSid(@"NT AUTHORITY\SYSTEM"));
        Assert.Equal("S-1-5-18", resolver.TryResolveToSid("LocalSystem"));
        Assert.Equal("S-1-5-18", resolver.TryResolveToSid(@"NT AUTHORITY\LocalSystem"));
        Assert.Equal("S-1-5-18", resolver.TryResolveToSid("s-1-5-18"));
        Assert.Equal("S-1-5-19", resolver.TryResolveToSid("LOCAL SERVICE"));
        Assert.Equal("S-1-5-20", resolver.TryResolveToSid("NETWORK SERVICE"));
        Assert.Equal("S-1-5-32-544", resolver.TryResolveToSid(@"BUILTIN\Administrators"));
        Assert.Equal("S-1-5-32-545", resolver.TryResolveToSid(@"BUILTIN\Users"));

        string? dotAdminSid = resolver.TryResolveToSid(@".\Administrator");
        string? machineAdminSid = resolver.TryResolveToSid(string.Concat(Environment.MachineName, @"\Administrator"));
        Assert.Equal(machineAdminSid, dotAdminSid);

        Assert.Null(resolver.TryResolveToSid("S-1-not-a-sid"));
        Assert.Null(resolver.TryResolveToSid(@"NONEXISTENT_DOMAIN_XYZ\no_such_user_12345"));
        Assert.Null(resolver.TryResolveToSid("   "));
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

        // Running devenv.exe blocks import
        FakeProcessRunner runningRunner = new FakeProcessRunner().EnqueueResult(0, vsWhereJson);
        VsSettingsHandler blockedHandler = new(
            new FakeWindowsPlatform(true),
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
            ShmuelieWindowsResourcesJsonSerializerContext.Default.VsSettingsProperties);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => blockedHandler.SetAsync(input, CreateContext(blockedHandler.ResourceType), TestContext.Current.CancellationToken));

        // Clean import writes SHA-256 stamp into newest instance (2222bbbb)
        string settingsDir = Path.Combine(localAppData, "Microsoft", "VisualStudio", "18.0_2222bbbb", "Settings");
        Directory.CreateDirectory(settingsDir);
        File.WriteAllText(Path.Combine(settingsDir, "CurrentSettings.vssettings"), "<UserSettings />");

        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueResult(0, vsWhereJson) // Set -> vswhere
            .EnqueueResult(0, "")          // Set -> devenv
            .EnqueueResult(0, vsWhereJson); // Test -> vswhere

        VsSettingsHandler handler = new(
            new FakeWindowsPlatform(true),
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

        // Prefers complete + no-reboot (18.0) over newer reboot-required instance (18.5)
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

        VsSettingsHandler.VsInstanceInfo? preferred = VsSettingsHandler.SelectBestInstance(mixedJson, "18");
        Assert.NotNull(preferred);
        Assert.Equal("healthy1", preferred.InstanceId);

        // Accepts launchable reboot-required instance when it is the only match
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
            new FakeWindowsPlatform(true),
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
            ShmuelieWindowsResourcesJsonSerializerContext.Default.VsSettingsProperties);

        DscSetResponse launchableSet = await launchableHandler.SetAsync(input, CreateContext(launchableHandler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(launchableSet.AfterState.GetProperty("inSync").GetBoolean());

        // Unlaunchable reboot-required instance surfaces explicit reboot diagnostic instead of "No installed Visual Studio instance matched"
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
            new FakeWindowsPlatform(true),
            unlaunchableRunner,
            new FakeVsEnvironment("/vswhere.exe", devenvRunning: false, localAppData));

        DscTestResponse unlaunchableTest = await unlaunchableHandler.TestAsync(input, CreateContext(unlaunchableHandler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(unlaunchableTest.InDesiredState);

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => unlaunchableHandler.SetAsync(input, CreateContext(unlaunchableHandler.ResourceType), TestContext.Current.CancellationToken));
        Assert.Contains("requires a system reboot", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ManifestAndJsonRpc_WorkCrossPlatformForAllFourWindowsResources()
    {
        FakeRegistryStore regStore = new();
        DscResourceHost host = WindowsHostFactory.Create(
            platform: new FakeWindowsPlatform(true),
            registryStore: regStore);

        StringWriter manifestOut = new();
        int exit = await host.RunAsync(["manifest", "print"], TextReader.Null, manifestOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exit);

        DscResourceManifestList? list = JsonSerializer.Deserialize(
            manifestOut.ToString(),
            DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Equal(4, list.Resources.Count);
        Assert.All(list.Resources, m =>
        {
            Assert.Null(m.JsonRpc);
            Assert.Equal("shmuelie-dsc-windows", m.Get?.Executable);
        });

        StringWriter bothManifestOut = new();
        int bothExit = await host.RunAsync(["manifest", "print", "--transport", "both"], TextReader.Null, bothManifestOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, bothExit);

        DscResourceManifestList? bothList = JsonSerializer.Deserialize(
            bothManifestOut.ToString(),
            DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(bothList);
        Assert.Equal(4, bothList.Resources.Count);
        Assert.All(bothList.Resources, m =>
        {
            Assert.NotNull(m.JsonRpc);
            Assert.Equal("shmuelie-dsc-windows", m.JsonRpc.Executable);
        });

        string jsonFile = Path.Combine(_root, "rpc.json");
        File.WriteAllText(jsonFile, """{"enabled": true}""");

        using AnonymousPipeServerStream c2sOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream c2sIn = new(PipeDirection.In, c2sOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream s2cOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream s2cIn = new(PipeDirection.In, s2cOut.ClientSafePipeHandle);

        DscJsonRpcServer server = host.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(c2sIn, s2cOut, TestContext.Current.CancellationToken);

        await using (DscJsonRpcClient client = new(s2cIn, c2sOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            DscSetResponse rpcSet = await client.ResourceSetAsync(
                RegistryJsonStringResource.ResourceType,
                new RegistryJsonStringProperties { KeyPath = @"HKCU\Software\Rpc", ValueName = "Cfg", JsonFile = jsonFile },
                ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringProperties,
                whatIf: false,
                TestContext.Current.CancellationToken);
            Assert.True(rpcSet.AfterState.GetProperty("inSync").GetBoolean());
            Assert.Equal("""{"enabled":true}""", regStore.Values[(@"HKCU\Software\Rpc", "Cfg")]);

            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }

    [Fact]
    public void ProviderModels_RoundTripAndConvertToUntyped()
    {
        RegistryJsonStringResource reg = new() { Name = "r", Properties = new RegistryJsonStringProperties { KeyPath = @"HKCU:\Software\A", ValueName = "V", JsonFile = "a.json", InSync = true } };
        ScheduledTaskResource task = new() { Name = "t", Properties = new ScheduledTaskProperties { Name = "T", Execute = "cmd.exe", RunLevel = "Highest", Registered = true } };
        LocalGroupMemberResource grp = new() { Name = "g", Properties = new LocalGroupMemberProperties { GroupName = "Administrators", Members = ["alice"], CurrentMembers = [@"PC\alice"] } };
        VsSettingsResource vs = new() { Name = "v", Properties = new VsSettingsProperties { ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "18", SettingsFile = "a.vssettings", TimeoutSeconds = 180, InSync = true } };

        Assert.Equal(reg, JsonSerializer.Deserialize(JsonSerializer.Serialize(reg, ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringResource), ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringResource));
        Assert.Equal(task, JsonSerializer.Deserialize(JsonSerializer.Serialize(task, ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskResource), ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskResource));
        Assert.Equal(grp, JsonSerializer.Deserialize(JsonSerializer.Serialize(grp, ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberResource), ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberResource));
        Assert.Equal(vs, JsonSerializer.Deserialize(JsonSerializer.Serialize(vs, ShmuelieWindowsResourcesJsonSerializerContext.Default.VsSettingsResource), ShmuelieWindowsResourcesJsonSerializerContext.Default.VsSettingsResource));

        DscConfigurationResource untyped = DscConfigurationResource.FromResource(
            grp,
            ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberResource);
        Assert.Equal(LocalGroupMemberResource.ResourceType, untyped.Type);
    }
}