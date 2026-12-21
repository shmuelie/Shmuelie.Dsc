using System.Text.Json;
using Corvus.Text.Json.Validator;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Resources.Shmuelie.FileSystem;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;
using Shmuelie.Dsc.Tools.DevTools;
using Shmuelie.Dsc.Tools.Windows;
using FileSystemProgram = Shmuelie.Dsc.Tools.FileSystem.Program;

namespace Shmuelie.Dsc.SchemaConformance.Tests;

public sealed class ShmuelieDomainResourcesConformanceTests
{
    private const string DocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    [Fact]
    public async Task AllSixteenResources_ManifestsAndSchemas_AreCompleteAndDualTransport()
    {
        DscResourceHost[] hosts =
        [
            FileSystemProgram.CreateHost(),
            DevToolsHostFactory.Create(),
            WindowsHostFactory.Create(),
        ];

        HashSet<string> resourceTypes = new(StringComparer.Ordinal);
        string exportRoot = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-manifest-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (DscResourceHost host in hosts)
            {
                StringWriter printOut = new();
                int printExit = await host.RunAsync(
                    ["manifest", "print"],
                    TextReader.Null,
                    printOut,
                    new StringWriter(),
                    TestContext.Current.CancellationToken);
                Assert.Equal(DscHostExitCodes.Success, printExit);

                DscResourceManifestList? list = JsonSerializer.Deserialize(
                    printOut.ToString(),
                    DscJsonSerializerContext.Default.DscResourceManifestList);
                Assert.NotNull(list);
                Assert.NotEmpty(list.Resources);

                foreach (DscResourceManifest manifest in list.Resources)
                {
                    Assert.True(resourceTypes.Add(manifest.Type), $"Duplicate resource type '{manifest.Type}'.");
                    Assert.False(string.IsNullOrWhiteSpace(manifest.Schema));
                    Assert.False(string.IsNullOrWhiteSpace(manifest.Version));
                    Assert.False(string.IsNullOrWhiteSpace(manifest.Description));
                    Assert.Equal(DscResourceKind.Resource, manifest.Kind);

                    // Dual transport: JSON-RPC + CLI (non-deprecated set.args whatIfArg)
                    Assert.NotNull(manifest.JsonRpc);
                    Assert.Equal(host.ExecutableName, manifest.JsonRpc.Executable);
                    Assert.Equal(["rpc"], manifest.JsonRpc.Args);
                    Assert.Equal(5000UL, manifest.JsonRpc.InitializeTimeoutMs);
                    Assert.Equal(2000UL, manifest.JsonRpc.ShutdownTimeoutMs);
                    Assert.NotNull(manifest.Get);
                    Assert.NotNull(manifest.Test);
                    Assert.NotNull(manifest.Set);
                    Assert.Contains(manifest.Set.Args!, static a => a is DscWhatIfCommandArgument { WhatIfArg: "--what-if" });
                    Assert.Equal(DscReturnKind.StateAndDiff, manifest.Set.WhatIfReturns);
                    Assert.Null(manifest.WhatIf);
                    Assert.NotNull(manifest.ResourceSchema?.Command);
                }

                // Verify manifest export (individual + bundle)
                string toolExportDir = Path.Combine(exportRoot, host.ExecutableName);
                int exportExit = await host.RunAsync(
                    ["manifest", "export", "--dir", toolExportDir],
                    TextReader.Null,
                    new StringWriter(),
                    new StringWriter(),
                    TestContext.Current.CancellationToken);
                Assert.Equal(DscHostExitCodes.Success, exportExit);
                Assert.Equal(list.Resources.Count, Directory.GetFiles(toolExportDir, "*.dsc.resource.json").Length);

                int bundleExit = await host.RunAsync(
                    ["manifest", "export", "--dir", toolExportDir, "--bundle"],
                    TextReader.Null,
                    new StringWriter(),
                    new StringWriter(),
                    TestContext.Current.CancellationToken);
                Assert.Equal(DscHostExitCodes.Success, bundleExit);
                Assert.Single(Directory.GetFiles(toolExportDir, "*.dsc.manifests.json"));
            }
        }
        finally
        {
            if (Directory.Exists(exportRoot))
            {
                Directory.Delete(exportRoot, recursive: true);
            }
        }

        Assert.Equal(16, resourceTypes.Count);
    }

    [Fact]
    public async Task AllSixteenProviderModels_ConformToEmittedResourceSchemas_AndRejectUnknownProperties()
    {
        DscResourceHost fsHost = FileSystemProgram.CreateHost();
        DscResourceHost devHost = DevToolsHostFactory.Create();
        DscResourceHost winHost = WindowsHostFactory.Create();

        (DscResourceHost Host, string Command, string ValidJson, string InvalidJson)[] cases =
        [
            // FileSystem (3)
            (fsHost, "directory",
                JsonSerializer.Serialize(new DirectoryProperties { Path = "/tmp/dir", Ensure = true, Exists = true }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryProperties),
                """{"path":"/tmp/dir","unknownProp":true}"""),
            (fsHost, "file-copy",
                JsonSerializer.Serialize(new FileCopyProperties { Destination = "/tmp/b", Source = "/tmp/a", BackupExisting = true, InSync = true }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyProperties),
                """{"destination":"/tmp/b"}"""),
            (fsHost, "symbolic-link",
                JsonSerializer.Serialize(new SymbolicLinkProperties { Path = "/tmp/link", Target = "/tmp/target" }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties),
                """{"path":"/tmp/link","extra":1}"""),

            // DevTools (9)
            (devHost, "copilot-plugin",
                JsonSerializer.Serialize(new CopilotPluginProperties { Source = "shmuelie/demo", Name = "demo", Installed = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotPluginProperties),
                """{"name":"missing-source"}"""),
            (devHost, "copilot-marketplace",
                JsonSerializer.Serialize(new CopilotMarketplaceProperties { Name = "skills", Repository = "shmuelie/skills", Installed = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotMarketplaceProperties),
                """{"name":"skills"}"""),
            (devHost, "uv-tool",
                JsonSerializer.Serialize(new UvToolProperties { Name = "ruff", Installed = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolProperties),
                """{"name":""}"""),
            (devHost, "nuget-source",
                JsonSerializer.Serialize(new NuGetSourceProperties { Name = "nuget.org", Source = "https://api.nuget.org/v3/index.json", UrlPattern = "nuget\\.org", Enabled = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties),
                """{"enabled":true}"""),
            (devHost, "python-runtime",
                JsonSerializer.Serialize(new PythonRuntimeProperties { Version = "3.14", Executable = "/usr/bin/python3.14" }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PythonRuntimeProperties),
                """{"version":"3.14.2"}"""),
            (devHost, "claude-mcp-servers",
                JsonSerializer.Serialize(new ClaudeMcpServersProperties { SourceFile = "/tmp/mcp.json", ClaudeConfigPath = "/tmp/.claude.json", InSync = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersProperties),
                """{"claudeConfigPath":"/tmp/.claude.json"}"""),
            (devHost, "vscode-user-profile",
                JsonSerializer.Serialize(new VsCodeUserProfileProperties { Name = "Work", SourceDir = "/tmp/vsc", UserDataDir = "/tmp/u", Location = "work0001", Configured = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileProperties),
                """{"name":"Work"}"""),
            (devHost, "edge-local-state-flags",
                JsonSerializer.Serialize(new EdgeLocalStateFlagsProperties { LocalStatePath = "/tmp/Local State", FlagsFile = "/tmp/flags.json", InSync = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsProperties),
                """{"localStatePath":"/tmp/Local State"}"""),
            (devHost, "npm-user-config",
                JsonSerializer.Serialize(new NpmUserConfigProperties { Path = "/tmp/.npmrc", Registry = "https://registry.npmjs.org/", AuthLines = ["@scope:registry=https://example.org/"], InSync = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigProperties),
                """{"path":"/tmp/.npmrc"}"""),

            // Windows (4)
            (winHost, "registry-json-string",
                JsonSerializer.Serialize(new RegistryJsonStringProperties { KeyPath = @"HKCU:\Software\Example", ValueName = "Layout", JsonFile = "layout.json", InSync = true }, ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringProperties),
                """{"keyPath":"HKCU:\\Software\\Example"}"""),
            (winHost, "scheduled-task",
                JsonSerializer.Serialize(new ScheduledTaskProperties { Name = "Setup", Execute = "cmd.exe", Arguments = "/c echo ok", GroupId = "S-1-5-32-545", RunLevel = "Highest", TriggerAtLogOn = true, AllowStartIfOnBatteries = true, ExecutionTimeLimitHours = 1, Registered = true }, ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties),
                """{"name":"Setup","runLevel":"InvalidLevel"}"""),
            (winHost, "local-group-member",
                JsonSerializer.Serialize(new LocalGroupMemberProperties { GroupName = "Hyper-V Administrators", Members = ["alice"], CurrentMembers = [@"PC\alice"] }, ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberProperties),
                """{"groupName":"Hyper-V Administrators","members":[]}"""),
            (winHost, "vs-settings",
                JsonSerializer.Serialize(new VsSettingsProperties { ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "18", SettingsFile = "vs.vssettings", TimeoutSeconds = 180, LocalAppDataDir = @"C:\Temp", InSync = true }, ShmuelieWindowsResourcesJsonSerializerContext.Default.VsSettingsProperties),
                """{"productId":"P","channelId":"18","settingsFile":"vs.vssettings","timeoutSeconds":0}"""),
        ];

        Assert.Equal(16, cases.Length);

        foreach ((DscResourceHost host, string command, string validJson, string invalidJson) in cases)
        {
            StringWriter schemaOut = new();
            int exit = await host.RunAsync(
                [command, "schema"],
                TextReader.Null,
                schemaOut,
                new StringWriter(),
                TestContext.Current.CancellationToken);
            Assert.Equal(DscHostExitCodes.Success, exit);

            JsonSchema schema = SchemaValidator.LoadSchemaFromText(schemaOut.ToString());
            SchemaValidator.AssertValid(schema, validJson, $"{host.ExecutableName}/{command} valid instance");
            SchemaValidator.AssertInvalid(schema, invalidJson, $"{host.ExecutableName}/{command} invalid instance");
        }
    }

    [Fact]
    public void ConfigurationDocumentWithAllSixteenResources_ConformsToDscDocumentSchema()
    {
        DscConfigurationDocument doc = new()
        {
            Schema = DocumentSchemaUri,
            Resources =
            [
                DscConfigurationResource.FromResource(new DirectoryResource { Name = "r01", Properties = new DirectoryProperties { Path = "/tmp/d", Ensure = true } }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryResource),
                DscConfigurationResource.FromResource(new FileCopyResource { Name = "r02", Properties = new FileCopyProperties { Destination = "/tmp/b", Source = "/tmp/a" } }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyResource),
                DscConfigurationResource.FromResource(new SymbolicLinkResource { Name = "r03", Properties = new SymbolicLinkProperties { Path = "/tmp/l", Target = "/tmp/b" } }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkResource),
                DscConfigurationResource.FromResource(new CopilotPluginResource { Name = "r04", Properties = new CopilotPluginProperties { Source = "shmuelie/demo" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotPluginResource),
                DscConfigurationResource.FromResource(new CopilotMarketplaceResource { Name = "r05", Properties = new CopilotMarketplaceProperties { Name = "skills", Repository = "shmuelie/skills" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotMarketplaceResource),
                DscConfigurationResource.FromResource(new UvToolResource { Name = "r06", Properties = new UvToolProperties { Name = "ruff" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolResource),
                DscConfigurationResource.FromResource(new NuGetSourceResource { Name = "r07", Properties = new NuGetSourceProperties { Name = "nuget.org", Source = "https://api.nuget.org/v3/index.json" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceResource),
                DscConfigurationResource.FromResource(new PythonRuntimeResource { Name = "r08", Properties = new PythonRuntimeProperties { Version = "3.14" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PythonRuntimeResource),
                DscConfigurationResource.FromResource(new ClaudeMcpServersResource { Name = "r09", Properties = new ClaudeMcpServersProperties { SourceFile = "/tmp/mcp.json" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersResource),
                DscConfigurationResource.FromResource(new VsCodeUserProfileResource { Name = "r10", Properties = new VsCodeUserProfileProperties { Name = "Work", SourceDir = "/tmp/vsc" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileResource),
                DscConfigurationResource.FromResource(new EdgeLocalStateFlagsResource { Name = "r11", Properties = new EdgeLocalStateFlagsProperties { LocalStatePath = "/tmp/Local State", FlagsFile = "/tmp/flags.json" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsResource),
                DscConfigurationResource.FromResource(new NpmUserConfigResource { Name = "r12", Properties = new NpmUserConfigProperties { Path = "/tmp/.npmrc", Registry = "https://registry.npmjs.org/" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigResource),
                DscConfigurationResource.FromResource(new RegistryJsonStringResource { Name = "r13", Properties = new RegistryJsonStringProperties { KeyPath = @"HKCU:\Software\Example", ValueName = "V", JsonFile = "a.json" } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringResource),
                DscConfigurationResource.FromResource(new ScheduledTaskResource { Name = "r14", Properties = new ScheduledTaskProperties { Name = "Task1", Execute = "cmd.exe" } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskResource),
                DscConfigurationResource.FromResource(new LocalGroupMemberResource { Name = "r15", Properties = new LocalGroupMemberProperties { GroupName = "Administrators", Members = ["alice"] } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberResource),
                DscConfigurationResource.FromResource(new VsSettingsResource { Name = "r16", Properties = new VsSettingsProperties { ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "18", SettingsFile = "vs.vssettings" } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.VsSettingsResource),
            ],
        };

        string json = JsonSerializer.Serialize(doc, DscJsonSerializerContext.Default.DscConfigurationDocument);
        JsonSchema docSchema = SchemaValidator.LoadSchema("bundled/config/document.json");
        SchemaValidator.AssertValid(docSchema, json, "ConfigurationDocument with all 16 Shmuelie.Dsc domain resources");
    }
}