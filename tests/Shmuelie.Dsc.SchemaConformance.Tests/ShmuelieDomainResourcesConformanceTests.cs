using System.Text.Json;
using Corvus.Text.Json.Validator;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;
using Shmuelie.Dsc.Resources.Shmuelie.Copilot;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Resources.Shmuelie.DotNet;
using Shmuelie.Dsc.Resources.Shmuelie.FileSystem;
using Shmuelie.Dsc.Resources.Shmuelie.Git;
using Shmuelie.Dsc.Resources.Shmuelie.GitHub;
using Shmuelie.Dsc.Resources.Shmuelie.Npm;
using Shmuelie.Dsc.Resources.Shmuelie.PowerShell;
using Shmuelie.Dsc.Resources.Shmuelie.Python;
using Shmuelie.Dsc.Resources.Shmuelie.Store;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;
using Shmuelie.Dsc.Resources.Shmuelie.WinGet;
using Shmuelie.Dsc.Tools.Chocolatey;
using Shmuelie.Dsc.Tools.Copilot;
using Shmuelie.Dsc.Tools.DevTools;
using Shmuelie.Dsc.Tools.DotNet;
using Shmuelie.Dsc.Tools.Git;
using Shmuelie.Dsc.Tools.GitHub;
using Shmuelie.Dsc.Tools.Npm;
using Shmuelie.Dsc.Tools.PowerShell;
using Shmuelie.Dsc.Tools.Python;
using Shmuelie.Dsc.Tools.Store;
using Shmuelie.Dsc.Tools.VisualStudio;
using Shmuelie.Dsc.Tools.Windows;
using Shmuelie.Dsc.Tools.WinGet;
using FileSystemProgram = Shmuelie.Dsc.Tools.FileSystem.Program;

namespace Shmuelie.Dsc.SchemaConformance.Tests;

public sealed class ShmuelieDomainResourcesConformanceTests
{
    private const string DocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    [Fact]
    public void TextFile_TypedDocumentAndProperties_ConformAndRoundTripWithoutReflection()
    {
        TextFileProperties properties = new()
        {
            Path = "app.conf",
            KnownFolder = "MyDocuments",
            Content = "enabled=true\n",
            IgnoreLineEndings = true,
            LineEnding = "CrLf",
            BackupExisting = true,
            ReplaceSymlink = false,
            Exist = true,
            ResolvedPath = @"C:\Documents\app.conf",
            IsSymbolicLink = false,
            ContentSha256 = "012345",
            InSync = true
        };
        TextFileResource resource = new() { Name = "ManagedConfig", Properties = properties };
        DscTypedConfigurationDocument<TextFileResource> document = new()
        {
            Schema = DocumentSchemaUri,
            Resources = [resource]
        };
        var context = ShmuelieFileSystemResourcesJsonSerializerContext.Default;
        string json = JsonSerializer.Serialize(document, context.DscTypedConfigurationDocumentTextFileResource);
        SchemaValidator.AssertValid(SchemaValidator.LoadSchema("bundled/config/document.json"), json, "TextFile typed document");
        Assert.Equal(document, JsonSerializer.Deserialize(json, context.DscTypedConfigurationDocumentTextFileResource));

        string resourceJson = JsonSerializer.Serialize(resource, context.TextFileResource);
        Assert.Equal(resource, JsonSerializer.Deserialize(resourceJson, context.TextFileResource));
        string propertiesJson = JsonSerializer.Serialize(properties, context.TextFileProperties);
        TextFileProperties? roundTrip = JsonSerializer.Deserialize(propertiesJson, context.TextFileProperties);
        Assert.Equal(properties, roundTrip);
        Assert.Equal(properties.GetHashCode(), roundTrip!.GetHashCode());

        JsonSchema schema = SchemaValidator.LoadSchemaFromText(TextFileProperties.JsonSchema);
        SchemaValidator.AssertValid(schema, propertiesJson, "TextFile properties");
        SchemaValidator.AssertInvalid(schema, """{"path":"app.conf","content":"text","unknown":true}""", "TextFile unknown property");
        SchemaValidator.AssertInvalid(schema, """{"path":"app.conf","knownFolder":"Unknown"}""", "TextFile invalid known folder");
        SchemaValidator.AssertInvalid(schema, """{"path":"app.conf","lineEnding":"Unknown"}""", "TextFile invalid line ending");
        SchemaValidator.AssertInvalid(schema, """{"content":"text"}""", "TextFile missing path");

        using JsonDocument schemaDocument = JsonDocument.Parse(TextFileProperties.JsonSchema);
        JsonElement schemaProperties = schemaDocument.RootElement.GetProperty("properties"u8);
        Assert.False(schemaDocument.RootElement.GetProperty("additionalProperties"u8).GetBoolean());
        foreach (string readOnly in new[] { "resolvedPath", "isSymbolicLink", "contentSha256", "inSync" })
        {
            Assert.True(schemaProperties.GetProperty(readOnly).GetProperty("readOnly"u8).GetBoolean());
        }
    }

    [Fact]
    public async Task AllFortyFiveResources_ManifestsAndSchemas_AreCompleteAndDsc33Conformant()
    {
        JsonSchema dsc33ManifestSchema = SchemaValidator.LoadSchema("bundled/resource/manifest.json");
        DscResourceHost[] hosts =
        [
            FileSystemProgram.CreateHost(),
            DevToolsHostFactory.Create(),
            WindowsHostFactory.Create(),
            StoreHostFactory.Create(),
            GitHostFactory.Create(),
            PowerShellHostFactory.Create(),
            WinGetHostFactory.Create(),
            DotNetHostFactory.Create(),
            ChocolateyHostFactory.Create(),
            GitHubHostFactory.Create(),
            CopilotHostFactory.Create(),
            PythonHostFactory.Create(),
            NpmHostFactory.Create(),
            VisualStudioHostFactory.Create(),
        ];

        HashSet<string> resourceTypes = new(StringComparer.Ordinal);
        string exportRoot = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-manifest-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (DscResourceHost host in hosts)
            {
                // Default manifest print emits DSC 3.3-compatible CLI-only manifests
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

                    // Default transport is CLI-only (DSC 3.3 compatible: no jsonrpc or supportsWhatIf)
                    Assert.Null(manifest.JsonRpc);
                    Assert.NotNull(manifest.Get);
                    Assert.NotNull(manifest.Test);
                    Assert.NotNull(manifest.Set);
                    Assert.Contains(manifest.Set.Args!, static a => a is DscWhatIfCommandArgument { WhatIfArg: "--what-if" });
                    Assert.Equal(DscReturnKind.StateAndDiff, manifest.Set.WhatIfReturns);
                    Assert.Null(manifest.Set.SupportsWhatIf);
                    Assert.Null(manifest.WhatIf);
                    Assert.NotNull(manifest.ResourceSchema?.Embedded);
                    Assert.Null(manifest.ResourceSchema?.Command);
                    Assert.Equal("object", manifest.ResourceSchema!.Embedded!.Value.GetProperty("type"u8).GetString());
                }

                // Opt-in command schema mode (--schema command) emits schema.command and omits schema.embedded
                StringWriter cmdSchemaOut = new();
                int cmdSchemaExit = await host.RunAsync(
                    ["manifest", "print", "--schema", "command"],
                    TextReader.Null,
                    cmdSchemaOut,
                    new StringWriter(),
                    TestContext.Current.CancellationToken);
                Assert.Equal(DscHostExitCodes.Success, cmdSchemaExit);
                DscResourceManifestList? cmdSchemaList = JsonSerializer.Deserialize(
                    cmdSchemaOut.ToString(),
                    DscJsonSerializerContext.Default.DscResourceManifestList);
                Assert.NotNull(cmdSchemaList);
                Assert.Equal(list.Resources.Count, cmdSchemaList.Resources.Count);
                foreach (DscResourceManifest manifest in cmdSchemaList.Resources)
                {
                    Assert.Null(manifest.ResourceSchema?.Embedded);
                    Assert.NotNull(manifest.ResourceSchema?.Command);
                    string cmdManifestJson = JsonSerializer.Serialize(manifest, DscJsonSerializerContext.Default.DscResourceManifest);
                    SchemaValidator.AssertValid(dsc33ManifestSchema, cmdManifestJson, $"{manifest.Type} (--schema command vs DSC 3.3 manifest schema)");
                }

                // Opt-in dual transport (--transport both) emits JSON-RPC + CLI for DSC 3.4+
                StringWriter bothOut = new();
                int bothExit = await host.RunAsync(
                    ["manifest", "print", "--transport", "both"],
                    TextReader.Null,
                    bothOut,
                    new StringWriter(),
                    TestContext.Current.CancellationToken);
                Assert.Equal(DscHostExitCodes.Success, bothExit);

                DscResourceManifestList? bothList = JsonSerializer.Deserialize(
                    bothOut.ToString(),
                    DscJsonSerializerContext.Default.DscResourceManifestList);
                Assert.NotNull(bothList);
                Assert.Equal(list.Resources.Count, bothList.Resources.Count);
                foreach (DscResourceManifest manifest in bothList.Resources)
                {
                    Assert.NotNull(manifest.JsonRpc);
                    Assert.Equal(host.ExecutableName, manifest.JsonRpc.Executable);
                    Assert.Equal(["rpc"], manifest.JsonRpc.Args);
                    Assert.Equal(5000UL, manifest.JsonRpc.InitializeTimeoutMs);
                    Assert.Equal(2000UL, manifest.JsonRpc.ShutdownTimeoutMs);
                    Assert.True(manifest.Set?.SupportsWhatIf);

                    string bothJson = JsonSerializer.Serialize(manifest, DscJsonSerializerContext.Default.DscResourceManifest);
                    SchemaValidator.AssertInvalid(dsc33ManifestSchema, bothJson, $"{manifest.Type} (--transport both vs DSC 3.3 manifest schema)");
                }

                // Verify default manifest export (individual + bundle) and validate each exported file against DSC 3.3 manifest schema
                string toolExportDir = Path.Combine(exportRoot, host.ExecutableName);
                int exportExit = await host.RunAsync(
                    ["manifest", "export", "--dir", toolExportDir],
                    TextReader.Null,
                    new StringWriter(),
                    new StringWriter(),
                    TestContext.Current.CancellationToken);
                Assert.Equal(DscHostExitCodes.Success, exportExit);
                string[] exportedManifestFiles = Directory.GetFiles(toolExportDir, "*.dsc.resource.json");
                Assert.Equal(list.Resources.Count, exportedManifestFiles.Length);
                foreach (string manifestFile in exportedManifestFiles)
                {
                    string manifestJson = File.ReadAllText(manifestFile);
                    SchemaValidator.AssertValid(dsc33ManifestSchema, manifestJson, Path.GetFileName(manifestFile));
                }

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

        Assert.Equal(45, resourceTypes.Count);
    }

    [Fact]
    public async Task AllFortyFiveProviderModels_ConformToEmittedResourceSchemas_AndRejectUnknownProperties()
    {
        DscResourceHost fsHost = FileSystemProgram.CreateHost();
        DscResourceHost devHost = DevToolsHostFactory.Create();
        DscResourceHost winHost = WindowsHostFactory.Create();
        DscResourceHost storeHost = StoreHostFactory.Create();
        DscResourceHost gitHost = GitHostFactory.Create();
        DscResourceHost psHost = PowerShellHostFactory.Create();
        DscResourceHost wingetHost = WinGetHostFactory.Create();
        DscResourceHost dotnetHost = DotNetHostFactory.Create();
        DscResourceHost chocoHost = ChocolateyHostFactory.Create();
        DscResourceHost githubHost = GitHubHostFactory.Create();
        DscResourceHost copilotHost = CopilotHostFactory.Create();
        DscResourceHost pythonHost = PythonHostFactory.Create();
        DscResourceHost npmHost = NpmHostFactory.Create();
        DscResourceHost vsHost = VisualStudioHostFactory.Create();

        (DscResourceHost Host, string Command, string ValidJson, string InvalidJson)[] cases =
        [
            // FileSystem (4)
            (fsHost, "directory",
                JsonSerializer.Serialize(new DirectoryProperties { Path = "/tmp/dir", Ensure = true, Exists = true }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryProperties),
                """{"path":"/tmp/dir","unknownProp":true}"""),
            (fsHost, "file-copy",
                JsonSerializer.Serialize(new FileCopyProperties { Destination = "/tmp/b", Source = "/tmp/a", BackupExisting = true, InSync = true }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyProperties),
                """{"destination":"/tmp/b"}"""),
            (fsHost, "symbolic-link",
                JsonSerializer.Serialize(new SymbolicLinkProperties { Path = "/tmp/link", Target = "/tmp/target", BackupExisting = true }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties),
                """{"path":"/tmp/link","extra":1}"""),
            (fsHost, "text-file",
                JsonSerializer.Serialize(new TextFileProperties { Path = "app.txt", KnownFolder = "MyDocuments", Content = "inline", IgnoreLineEndings = true, LineEnding = "Lf", BackupExisting = true, ReplaceSymlink = true, Exist = true, ResolvedPath = @"C:\Documents\app.txt", IsSymbolicLink = false, ContentSha256 = "hash", InSync = true }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.TextFileProperties),
                """{"path":"app.txt","unknownProp":true}"""),

            // Copilot (3)
            (copilotHost, "copilot-plugin",
                JsonSerializer.Serialize(new CopilotPluginProperties { Source = "shmuelie/demo", Name = "demo", Installed = true }, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotPluginProperties),
                """{"name":"missing-source"}"""),
            (copilotHost, "copilot-marketplace",
                JsonSerializer.Serialize(new CopilotMarketplaceProperties { Name = "skills", Repository = "shmuelie/skills", Installed = true }, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotMarketplaceProperties),
                """{"name":"skills"}"""),
            (copilotHost, "copilot-config",
                JsonSerializer.Serialize(new CopilotConfigProperties { Key = "dynamicRetrieval.skills", Value = "on", Exist = true }, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotConfigProperties),
                """{"key":""}"""),

            // GitHub (5)
            (githubHost, "github-cli-config",
                JsonSerializer.Serialize(new GitHubCliConfigProperties { Key = "git_protocol", Value = "ssh", Host = "github.com", Exist = true }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliConfigProperties),
                """{"key":""}"""),
            (githubHost, "github-cli-extension",
                JsonSerializer.Serialize(new GitHubCliExtensionProperties { Repository = "github/gh-copilot", Name = "copilot", Pin = "v1.1.1", Exist = true, Version = "v1.1.1" }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliExtensionProperties),
                """{"name":"missing-repo"}"""),
            (githubHost, "github-cli-alias",
                JsonSerializer.Serialize(new GitHubCliAliasProperties { Name = "co", Expansion = "pr checkout", Shell = false, Exist = true }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliAliasProperties),
                """{"name":""}"""),
            (githubHost, "github-cli-git-credential",
                JsonSerializer.Serialize(new GitHubCliGitCredentialProperties { Hostname = "github.com", Force = false, Exist = true }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliGitCredentialProperties),
                """{"hostname":""}"""),
            (githubHost, "github-release-asset",
                JsonSerializer.Serialize(new GitHubReleaseAssetProperties { Repository = "example/tool", AssetPattern = "tool-*.zip", Destination = "/tmp/tool", Tag = "v1.0.0", Extract = true, InstalledVersion = "v1.0.0" }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties),
                """{"repository":"","assetPattern":"a","destination":"/tmp/a"}"""),

            // Python (5)
            (pythonHost, "uv-tool",
                JsonSerializer.Serialize(new UvToolProperties { Name = "ruff", Installed = true }, ShmueliePythonResourcesJsonSerializerContext.Default.UvToolProperties),
                """{"name":""}"""),
            (pythonHost, "uv-tool-list",
                JsonSerializer.Serialize(new UvToolListProperties { Tools = [new UvToolListEntry { Name = "ruff", Version = "0.8.4" }], InSync = true, MissingTools = [] }, ShmueliePythonResourcesJsonSerializerContext.Default.UvToolListProperties),
                """{"tools":[]}"""),
            (pythonHost, "python-runtime",
                JsonSerializer.Serialize(new PythonRuntimeProperties { Version = "3.14", Executable = "/usr/bin/python3.14" }, ShmueliePythonResourcesJsonSerializerContext.Default.PythonRuntimeProperties),
                """{"version":"3.14.2"}"""),
            (pythonHost, "pip-package",
                JsonSerializer.Serialize(new PipPackageProperties { Name = "requests", Version = "2.32.0", IndexUrl = "https://pypi.org/simple", PythonExecutable = "/usr/bin/python3", Exist = true, InstalledVersion = "2.32.0" }, ShmueliePythonResourcesJsonSerializerContext.Default.PipPackageProperties),
                """{"name":""}"""),
            (pythonHost, "pip-package-list",
                JsonSerializer.Serialize(new PipPackageListProperties { Packages = [new PipPackageListEntry { Name = "requests", Version = "2.32.0" }], IndexUrl = "https://pypi.org/simple", InSync = true, MissingPackages = [] }, ShmueliePythonResourcesJsonSerializerContext.Default.PipPackageListProperties),
                """{"packages":[]}"""),

            // Npm (3)
            (npmHost, "npm-user-config",
                JsonSerializer.Serialize(new NpmUserConfigProperties { Path = "/tmp/.npmrc", Registry = "https://registry.npmjs.org/", AuthLines = ["@scope:registry=https://example.org/"], InSync = true }, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmUserConfigProperties),
                """{"path":"/tmp/.npmrc"}"""),
            (npmHost, "npm-package",
                JsonSerializer.Serialize(new NpmPackageProperties { Name = "@scope/tool", Version = "1.2.3", Registry = "https://registry.npmjs.org/", Exist = true, InstalledVersion = "1.2.3" }, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmPackageProperties),
                """{"name":""}"""),
            (npmHost, "npm-package-list",
                JsonSerializer.Serialize(new NpmPackageListProperties { Packages = [new NpmPackageListEntry { Name = "@scope/tool", Version = "1.2.3" }], Registry = "https://registry.npmjs.org/", InSync = true, MissingPackages = [] }, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmPackageListProperties),
                """{"packages":[]}"""),

            // DevTools (4)
            (devHost, "nuget-source",
                JsonSerializer.Serialize(new NuGetSourceProperties { Name = "nuget.org", Source = "https://api.nuget.org/v3/index.json", UrlPattern = "nuget\\.org", Enabled = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties),
                """{"enabled":true}"""),
            (devHost, "claude-mcp-servers",
                JsonSerializer.Serialize(new ClaudeMcpServersProperties { SourceFile = "/tmp/mcp.json", ClaudeConfigPath = "/tmp/.claude.json", InSync = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersProperties),
                """{"claudeConfigPath":"/tmp/.claude.json"}"""),
            (devHost, "vscode-user-profile",
                JsonSerializer.Serialize(new VsCodeUserProfileProperties { Name = "Work", SourceDir = "/tmp/vsc", UserDataDir = "/tmp/u", Location = "work0001", Configured = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileProperties),
                """{"name":"Work"}"""),
            (devHost, "edge-local-state-flags",
                JsonSerializer.Serialize(new EdgeLocalStateFlagsProperties { LocalStatePath = "/tmp/Local State", FlagsFile = "/tmp/flags.json", InSync = true }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsProperties),
                """{"localStatePath":"/tmp/Local State"}"""),

            // Windows (6)
            (winHost, "registry-json-string",
                JsonSerializer.Serialize(new RegistryJsonStringProperties { KeyPath = @"HKCU:\Software\Example", ValueName = "Layout", JsonFile = "layout.json", InSync = true }, ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringProperties),
                """{"keyPath":"HKCU:\\Software\\Example"}"""),
            (winHost, "scheduled-task",
                JsonSerializer.Serialize(new ScheduledTaskProperties { Name = "Setup", Execute = "cmd.exe", Arguments = "/c echo ok", GroupId = "S-1-5-32-545", RunLevel = "Highest", TriggerAtLogOn = true, AllowStartIfOnBatteries = true, ExecutionTimeLimitHours = 1, Registered = true }, ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties),
                """{"name":"Setup","runLevel":"InvalidLevel"}"""),
            (winHost, "local-group-member",
                JsonSerializer.Serialize(new LocalGroupMemberProperties { GroupName = "Hyper-V Administrators", Members = ["alice"], CurrentMembers = [@"PC\alice"] }, ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberProperties),
                """{"groupName":"Hyper-V Administrators","members":[]}"""),
            (winHost, "environment-path",
                JsonSerializer.Serialize(new EnvironmentPathProperties { Entry = @"C:\Tools\bin", Scope = "Machine", Position = "Append", Exist = true }, ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathProperties),
                """{"entry":"C:\\Tools","scope":"InvalidScope"}"""),
            (winHost, "dev-drive-filters",
                JsonSerializer.Serialize(new DevDriveFiltersProperties { DriveLetter = "D", Filters = ["PrjFlt"], Mode = "Merge", AllowedFilters = ["PrjFlt"] }, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveFiltersProperties),
                """{"filters":[],"mode":"Merge"}"""),
            (winHost, "dev-drive",
                JsonSerializer.Serialize(new DevDriveProperties { DriveLetter = "D", MinimumSizeGb = 50, Exists = true, IsDevDrive = true, FileSystem = "ReFS", SizeGb = 50 }, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveProperties),
                """{"driveLetter":"D","minimumSizeGb":49,"unknownProperty":true}"""),

            // VisualStudio (5)
            (vsHost, "vs-settings",
                JsonSerializer.Serialize(new VsSettingsProperties { ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "18", SettingsFile = "vs.vssettings", TimeoutSeconds = 180, LocalAppDataDir = @"C:\Temp", InSync = true }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsSettingsProperties),
                """{"productId":"P","channelId":"18","settingsFile":"vs.vssettings","timeoutSeconds":0}"""),
            (vsHost, "vs-extension",
                JsonSerializer.Serialize(new VsExtensionProperties { ExtensionId = "Contoso.Ext", ChannelId = "18", Exist = true, InstalledVersion = "1.0.0" }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionProperties),
                """{"extensionId":""}"""),
            (vsHost, "vs-extension-list",
                JsonSerializer.Serialize(new VsExtensionListProperties { Extensions = [new() { VsixId = "Contoso.Ext" }], ChannelId = "18", AllInstances = true, TargetInstanceIds = ["release", "canary"], MissingExtensions = [], InstalledCount = 2 }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListProperties),
                """{"extensions":[{"vsixId":""}]}"""),
            (vsHost, "vs-components",
                JsonSerializer.Serialize(new VsComponentsProperties { ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "18", Components = ["Microsoft.VisualStudio.Workload.ManagedDesktop"], IncludeRecommended = true, IncludeOptional = false, Configured = true, MissingComponents = [] }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties),
                """{"components":[],"timeoutSeconds":0}"""),
            (vsHost, "vs-instance",
                JsonSerializer.Serialize(new VsInstanceProperties { ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "VisualStudio.18.Canary", ChannelUri = "https://example.org/channel", Exist = true, InstanceId = "abc123", InstallationPath = @"C:\VS", InstallationVersion = "18.0.1.0" }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceProperties),
                """{"productId":"P","channelId":"VisualStudio.18.Canary","unknownProp":true}"""),

            // Store (2)
            (storeHost, "app",
                JsonSerializer.Serialize(new StoreAppProperties { Product = "9N0DX20HK701", PackageId = "Microsoft.WindowsTerminal_8wekyb3d8bbwe", EnsureLatest = true, Installed = true, Version = "1.22.10352.0", UpdateAvailable = false }, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties),
                """{"product":""}"""),
            (storeHost, "app-updates",
                JsonSerializer.Serialize(new StoreAppUpdatesProperties { Filter = "Microsoft", Apply = true, UpToDate = true, PendingCount = 0, PendingApps = [] }, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesProperties),
                """{"filter":""}"""),

            // Git (1)
            (gitHost, "git-repository",
                JsonSerializer.Serialize(new GitRepositoryProperties { Path = "/tmp/repo", Url = "https://github.com/shmuelie/demo.git", Branch = "main", Symlinks = true, Depth = 1, Present = true }, ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties),
                """{"path":"","url":"https://github.com/shmuelie/demo.git"}"""),

            // PowerShell (3)
            (psHost, "ps-resource-repository",
                JsonSerializer.Serialize(new PSResourceRepositoryProperties { Name = "PSGallery", Uri = "https://www.powershellgallery.com/api/v2", Trusted = true, Priority = 50, ApiVersion = "V2", Exist = true }, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties),
                """{"name":"PSGallery","apiVersion":"InvalidVersion"}"""),
            (psHost, "ps-resource-repository-list",
                JsonSerializer.Serialize(new PSResourceRepositoryListProperties { Repositories = [new PSResourceRepositoryProperties { Name = "PSGallery", Uri = "https://www.powershellgallery.com/api/v2", Trusted = true, Priority = 50, ApiVersion = "V2", Exist = true }], InSync = true, DriftedRepositories = [] }, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties),
                """{"repositories":[]}"""),
            (psHost, "save-ps-resource",
                JsonSerializer.Serialize(new SavePSResourceProperties { Path = "/tmp/modules", Names = ["Pester"], Repository = "PSGallery", MinimumVersion = "5.0.0", IncludeXml = true, InSync = true, MissingModules = [] }, ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties),
                """{"path":"/tmp/modules","names":[],"repository":"PSGallery"}"""),

            // WinGet (1)
            (wingetHost, "winget-pin",
                JsonSerializer.Serialize(new WinGetPinProperties { Id = "Git.Git", Source = "winget", PinType = "Blocking", Exist = true }, ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinProperties),
                """{"id":"Git.Git","pinType":"InvalidPinType"}"""),

            // DotNet (1)
            (dotnetHost, "dotnet-tool",
                JsonSerializer.Serialize(new DotNetToolProperties { PackageId = "dotnet-ef", Version = "9.0.1", Exist = true, InstalledVersion = "9.0.1", InSync = true, MissingTools = [] }, ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties),
                """{"packageId":"","tools":[]}"""),

            // Chocolatey (2)
            (chocoHost, "choco-installer",
                JsonSerializer.Serialize(new ChocoInstallerProperties { InstallDirectory = ChocoInstallerProperties.DefaultInstallDirectory, Version = "2.4.1", Installed = true, ExecutablePath = @"C:\ProgramData\chocolatey\bin\choco.exe", InstalledVersion = "2.4.1" }, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties),
                """{"installDirectory":"","unknownProp":true}"""),
            (chocoHost, "choco-shim",
                JsonSerializer.Serialize(new ChocoShimProperties { Name = "demo", TargetPath = @"C:\Tools\demo.exe", Gui = true, Command = "--version", Exist = true, ShimPath = @"C:\ProgramData\chocolatey\bin\demo.exe", ResolvedTargetPath = @"C:\Tools\demo.exe" }, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoShimProperties),
                """{"name":"demo","unknownProp":true}"""),
        ];

        Assert.Equal(45, cases.Length);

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
    public void ConfigurationDocumentWithAllFortyFiveResources_ConformsToDscDocumentSchema()
    {
        DscConfigurationDocument doc = new()
        {
            Schema = DocumentSchemaUri,
            Resources =
            [
                DscConfigurationResource.FromResource(new DirectoryResource { Name = "r01", Properties = new DirectoryProperties { Path = "/tmp/d", Ensure = true } }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryResource),
                DscConfigurationResource.FromResource(new FileCopyResource { Name = "r02", Properties = new FileCopyProperties { Destination = "/tmp/b", Source = "/tmp/a" } }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyResource),
                DscConfigurationResource.FromResource(new SymbolicLinkResource { Name = "r03", Properties = new SymbolicLinkProperties { Path = "/tmp/l", Target = "/tmp/b" } }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkResource),
                DscConfigurationResource.FromResource(new TextFileResource { Name = "r43", Properties = new TextFileProperties { Path = "app.txt", KnownFolder = "MyDocuments", Content = "inline" } }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.TextFileResource),
                DscConfigurationResource.FromResource(new CopilotPluginResource { Name = "r04", Properties = new CopilotPluginProperties { Source = "shmuelie/demo" } }, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotPluginResource),
                DscConfigurationResource.FromResource(new CopilotMarketplaceResource { Name = "r05", Properties = new CopilotMarketplaceProperties { Name = "skills", Repository = "shmuelie/skills" } }, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotMarketplaceResource),
                DscConfigurationResource.FromResource(new UvToolResource { Name = "r06", Properties = new UvToolProperties { Name = "ruff" } }, ShmueliePythonResourcesJsonSerializerContext.Default.UvToolResource),
                DscConfigurationResource.FromResource(new NuGetSourceResource { Name = "r07", Properties = new NuGetSourceProperties { Name = "nuget.org", Source = "https://api.nuget.org/v3/index.json" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceResource),
                DscConfigurationResource.FromResource(new PythonRuntimeResource { Name = "r08", Properties = new PythonRuntimeProperties { Version = "3.14" } }, ShmueliePythonResourcesJsonSerializerContext.Default.PythonRuntimeResource),
                DscConfigurationResource.FromResource(new ClaudeMcpServersResource { Name = "r09", Properties = new ClaudeMcpServersProperties { SourceFile = "/tmp/mcp.json" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersResource),
                DscConfigurationResource.FromResource(new VsCodeUserProfileResource { Name = "r10", Properties = new VsCodeUserProfileProperties { Name = "Work", SourceDir = "/tmp/vsc" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileResource),
                DscConfigurationResource.FromResource(new EdgeLocalStateFlagsResource { Name = "r11", Properties = new EdgeLocalStateFlagsProperties { LocalStatePath = "/tmp/Local State", FlagsFile = "/tmp/flags.json" } }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsResource),
                DscConfigurationResource.FromResource(new NpmUserConfigResource { Name = "r12", Properties = new NpmUserConfigProperties { Path = "/tmp/.npmrc", Registry = "https://registry.npmjs.org/" } }, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmUserConfigResource),
                DscConfigurationResource.FromResource(new GitHubCliConfigResource { Name = "r13", Properties = new GitHubCliConfigProperties { Key = "git_protocol", Value = "ssh" } }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliConfigResource),
                DscConfigurationResource.FromResource(new GitHubCliExtensionResource { Name = "r14", Properties = new GitHubCliExtensionProperties { Repository = "github/gh-copilot" } }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliExtensionResource),
                DscConfigurationResource.FromResource(new GitHubCliAliasResource { Name = "r15", Properties = new GitHubCliAliasProperties { Name = "co", Expansion = "pr checkout" } }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliAliasResource),
                DscConfigurationResource.FromResource(new GitHubCliGitCredentialResource { Name = "r16", Properties = new GitHubCliGitCredentialProperties { Hostname = "github.com" } }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliGitCredentialResource),
                DscConfigurationResource.FromResource(new NpmPackageResource { Name = "r17", Properties = new NpmPackageProperties { Name = "@scope/tool", Version = "1.0.0" } }, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmPackageResource),
                DscConfigurationResource.FromResource(new PipPackageResource { Name = "r18", Properties = new PipPackageProperties { Name = "requests", Version = "2.32.0" } }, ShmueliePythonResourcesJsonSerializerContext.Default.PipPackageResource),
                DscConfigurationResource.FromResource(new CopilotConfigResource { Name = "r19", Properties = new CopilotConfigProperties { Key = "theme", Value = "dark" } }, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotConfigResource),
                DscConfigurationResource.FromResource(new GitHubReleaseAssetResource { Name = "r20", Properties = new GitHubReleaseAssetProperties { Repository = "example/tool", AssetPattern = "tool-*.zip", Destination = "/tmp/tool" } }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubReleaseAssetResource),
                DscConfigurationResource.FromResource(new RegistryJsonStringResource { Name = "r21", Properties = new RegistryJsonStringProperties { KeyPath = @"HKCU:\Software\Example", ValueName = "V", JsonFile = "a.json" } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringResource),
                DscConfigurationResource.FromResource(new ScheduledTaskResource { Name = "r22", Properties = new ScheduledTaskProperties { Name = "Task1", Execute = "cmd.exe" } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskResource),
                DscConfigurationResource.FromResource(new LocalGroupMemberResource { Name = "r23", Properties = new LocalGroupMemberProperties { GroupName = "Administrators", Members = ["alice"] } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberResource),
                DscConfigurationResource.FromResource(new VsSettingsResource { Name = "r24", Properties = new VsSettingsProperties { ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "18", SettingsFile = "vs.vssettings" } }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsSettingsResource),
                DscConfigurationResource.FromResource(new EnvironmentPathResource { Name = "r25", Properties = new EnvironmentPathProperties { Entry = @"C:\Tools\bin", Scope = "Machine" } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathResource),
                DscConfigurationResource.FromResource(new DevDriveFiltersResource { Name = "r26", Properties = new DevDriveFiltersProperties { DriveLetter = "D", Filters = ["PrjFlt"] } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveFiltersResource),
                DscConfigurationResource.FromResource(new DevDriveResource { Name = "r44", Properties = new DevDriveProperties { DriveLetter = "D", MinimumSizeGb = 50 } }, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveResource),
                DscConfigurationResource.FromResource(new VsExtensionResource { Name = "r27", Properties = new VsExtensionProperties { ExtensionId = "Contoso.Ext", ChannelId = "18" } }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionResource),
                DscConfigurationResource.FromResource(new VsComponentsResource { Name = "r39", Properties = new VsComponentsProperties { ChannelId = "18", Components = ["Microsoft.VisualStudio.Workload.ManagedDesktop"] } }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsResource),
                DscConfigurationResource.FromResource(new VsInstanceResource { Name = "r41", Properties = new VsInstanceProperties { ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "VisualStudio.18.Canary" } }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceResource),
                DscConfigurationResource.FromResource(new VsExtensionListResource { Name = "r42", Properties = new VsExtensionListProperties { Extensions = [new() { VsixId = "Contoso.Ext" }], ChannelId = "18" } }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListResource),
                DscConfigurationResource.FromResource(new StoreAppResource { Name = "r28", Properties = new StoreAppProperties { Product = "9N0DX20HK701" } }, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppResource),
                DscConfigurationResource.FromResource(new StoreAppUpdatesResource { Name = "r29", Properties = new StoreAppUpdatesProperties { Filter = "Microsoft" } }, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesResource),
                DscConfigurationResource.FromResource(new GitRepositoryResource { Name = "r30", Properties = new GitRepositoryProperties { Path = "/tmp/repo", Url = "https://github.com/shmuelie/demo.git" } }, ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryResource),
                DscConfigurationResource.FromResource(new PSResourceRepositoryResource { Name = "r31", Properties = new PSResourceRepositoryProperties { Name = "PSGallery", Uri = "https://www.powershellgallery.com/api/v2" } }, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryResource),
                DscConfigurationResource.FromResource(new PSResourceRepositoryListResource { Name = "r32", Properties = new PSResourceRepositoryListProperties { Repositories = [new PSResourceRepositoryProperties { Name = "PSGallery", Uri = "https://www.powershellgallery.com/api/v2" }] } }, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListResource),
                DscConfigurationResource.FromResource(new SavePSResourceResource { Name = "r33", Properties = new SavePSResourceProperties { Path = "/tmp/modules", Names = ["Pester"], Repository = "PSGallery" } }, ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceResource),
                DscConfigurationResource.FromResource(new WinGetPinResource { Name = "r34", Properties = new WinGetPinProperties { Id = "Git.Git", PinType = "Blocking" } }, ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinResource),
                DscConfigurationResource.FromResource(new PipPackageListResource { Name = "r35", Properties = new PipPackageListProperties { Packages = [new PipPackageListEntry { Name = "requests" }] } }, ShmueliePythonResourcesJsonSerializerContext.Default.PipPackageListResource),
                DscConfigurationResource.FromResource(new UvToolListResource { Name = "r36", Properties = new UvToolListProperties { Tools = [new UvToolListEntry { Name = "ruff" }] } }, ShmueliePythonResourcesJsonSerializerContext.Default.UvToolListResource),
                DscConfigurationResource.FromResource(new NpmPackageListResource { Name = "r37", Properties = new NpmPackageListProperties { Packages = [new NpmPackageListEntry { Name = "@scope/tool" }] } }, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmPackageListResource),
                DscConfigurationResource.FromResource(new DotNetToolResource { Name = "r38", Properties = new DotNetToolProperties { PackageId = "dotnet-ef", Version = "9.0.1" } }, ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolResource),
                DscConfigurationResource.FromResource(new ChocoInstallerResource { Name = "r40", Properties = new ChocoInstallerProperties { InstallDirectory = ChocoInstallerProperties.DefaultInstallDirectory } }, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerResource),
                DscConfigurationResource.FromResource(new ChocoShimResource { Name = "r45", Properties = new ChocoShimProperties { Name = "demo", TargetPath = @"C:\Tools\demo.exe" } }, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoShimResource),
            ],
        };

        string json = JsonSerializer.Serialize(doc, DscJsonSerializerContext.Default.DscConfigurationDocument);
        JsonSchema docSchema = SchemaValidator.LoadSchema("bundled/config/document.json");
        SchemaValidator.AssertValid(docSchema, json, "ConfigurationDocument with all 45 Shmuelie.Dsc domain resources");
    }

    [Fact]
    public void ChocoShimTypedConfigurationDocument_ConformsAndRoundTrips()
    {
        DscTypedConfigurationDocument<ChocoShimResource> document = new()
        {
            Schema = DocumentSchemaUri,
            Resources = [new ChocoShimResource { Name = "shim", Properties = new ChocoShimProperties { Name = "demo", TargetPath = @"C:\Tools\demo.exe", Gui = true, Command = "--version" } }],
        };
        string json = JsonSerializer.Serialize(document, ShmuelieChocolateyResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentChocoShimResource);
        SchemaValidator.AssertValid(SchemaValidator.LoadSchema("bundled/config/document.json"), json, "Typed Chocolatey shim configuration");
        Assert.Equal(document, JsonSerializer.Deserialize(json, ShmuelieChocolateyResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentChocoShimResource));
    }

    [Fact]
    public void DevDriveTypedDocument_RoundTripsAndConformsToDscDocumentSchema()
    {
        DevDriveProperties properties = new()
        {
            DriveLetter = "D",
            MinimumSizeGb = 50,
            SourceDriveLetter = "C",
            SourceMinFreeSpaceGb = 100,
            AutoShrinkSingleDisk = true,
            Label = "Development",
            Exists = true,
            IsDevDrive = true,
            FileSystem = "ReFS",
            SizeGb = 60,
        };
        DscTypedConfigurationDocument<DevDriveResource> document = new()
        {
            Schema = DocumentSchemaUri,
            Resources = [new DevDriveResource { Name = "Dev", Properties = properties }],
        };
        var typeInfo = ShmuelieWindowsResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentDevDriveResource;
        string json = JsonSerializer.Serialize(document, typeInfo);
        DscTypedConfigurationDocument<DevDriveResource> roundTrip = JsonSerializer.Deserialize(json, typeInfo)!;
        Assert.Equal(document, roundTrip);
        Assert.Equal(properties.GetHashCode(), roundTrip.Resources[0].Properties!.GetHashCode());
        Assert.NotEqual(properties, properties with { SizeGb = 61 });
        SchemaValidator.AssertValid(SchemaValidator.LoadSchema("bundled/config/document.json"), json, "Typed Dev Drive document");
    }

    [Theory]
    [InlineData("""{"minimumSizeGb":50}""")]
    [InlineData("""{"driveLetter":"DD"}""")]
    [InlineData("""{"driveLetter":"D","minimumSizeGb":49}""")]
    [InlineData("""{"driveLetter":"D","sourceMinFreeSpaceGb":-1}""")]
    [InlineData("""{"driveLetter":"D","unexpected":true}""")]
    public void DevDriveSchema_RejectsInvalidProperties(string json)
    {
        JsonSchema schema = SchemaValidator.LoadSchemaFromText(DevDriveProperties.JsonSchema);
        SchemaValidator.AssertInvalid(schema, json, "Invalid Dev Drive properties");
    }

    [Fact]
    public void VsInstanceTypedConfiguration_ConformsToDocumentAndResourceSchemas()
    {
        VsInstanceProperties properties = new()
        {
            ProductId = "Microsoft.VisualStudio.Product.Enterprise",
            ChannelId = "VisualStudio.18.Canary",
            ChannelUri = "https://example.org/channel",
            InstallChannelUri = "https://example.org/initial",
            InstallPath = @"C:\VS\Canary",
            VsConfigFile = "initial.vsconfig",
            IncludeRecommended = true,
            TimeoutSeconds = 3600,
            Exist = true,
            InstanceId = "abc123",
            InstallationPath = @"C:\VS\Canary",
            InstallationVersion = "18.0.100.0",
            RestartRequired = [new DscRestartRequired { System = "PC" }],
        };
        DscTypedConfigurationDocument<VsInstanceResource> document = new()
        {
            Schema = DocumentSchemaUri,
            Resources = [new VsInstanceResource { Name = "VisualStudio", Properties = properties }],
        };
        string json = JsonSerializer.Serialize(document,
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentVsInstanceResource);
        SchemaValidator.AssertValid(SchemaValidator.LoadSchema("bundled/config/document.json"), json, "VsInstance typed document");
        JsonSchema resourceSchema = SchemaValidator.LoadSchemaFromText(VsInstanceProperties.JsonSchema);
        SchemaValidator.AssertValid(resourceSchema,
            JsonSerializer.Serialize(properties, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceProperties), "VsInstance properties");
        SchemaValidator.AssertInvalid(resourceSchema, """{"productId":"P","channelId":"C","timeoutSeconds":0}""", "VsInstance timeout minimum");
        SchemaValidator.AssertInvalid(resourceSchema, """{"productId":"P","channelId":"C","unknown":true}""", "VsInstance unknown property");
        SchemaValidator.AssertInvalid(resourceSchema, """{"productId":"P"}""", "VsInstance required channel");
        SchemaValidator.AssertInvalid(resourceSchema, """{"channelId":"C"}""", "VsInstance required product");

        using JsonDocument schema = JsonDocument.Parse(VsInstanceProperties.JsonSchema);
        Assert.False(schema.RootElement.GetProperty("additionalProperties"u8).GetBoolean());
        foreach (string name in new[] { "instanceId", "installationPath", "installationVersion", "_restartRequired" })
        {
            Assert.True(schema.RootElement.GetProperty("properties"u8).GetProperty(name).GetProperty("readOnly"u8).GetBoolean());
        }
    }

    [Fact]
    public void VsExtensionListTypedConfiguration_ConformsToDocumentAndResourceSchemas()
    {
        VsExtensionListProperties properties = new()
        {
            VsextPath = "team.vsext",
            Extensions = [new() { VsixId = "Contoso.Ext", MarketplaceName = "Contoso.Sample", VsixPath = "sample.vsix" }],
            ProductId = "Microsoft.VisualStudio.Product.Enterprise",
            ChannelId = "18",
            AllInstances = true,
            Exist = true,
            TargetInstanceIds = ["release", "canary"],
            MissingExtensions = [],
            InstalledCount = 2,
        };
        DscTypedConfigurationDocument<VsExtensionListResource> document = new()
        {
            Schema = DocumentSchemaUri,
            Resources = [new VsExtensionListResource { Name = "Extensions", Properties = properties }],
        };
        string json = JsonSerializer.Serialize(document,
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentVsExtensionListResource);
        SchemaValidator.AssertValid(SchemaValidator.LoadSchema("bundled/config/document.json"), json, "VsExtensionList typed document");
        Assert.Equal(document, JsonSerializer.Deserialize(json,
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentVsExtensionListResource));
        JsonSchema resourceSchema = SchemaValidator.LoadSchemaFromText(VsExtensionListProperties.JsonSchema);
        SchemaValidator.AssertValid(resourceSchema,
            JsonSerializer.Serialize(properties, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListProperties), "VsExtensionList properties");
        SchemaValidator.AssertInvalid(resourceSchema, """{"extensions":[{"vsixId":""}]}""", "VsExtensionList empty identity");
        SchemaValidator.AssertInvalid(resourceSchema, """{"extensions":[{}]}""", "VsExtensionList required identity");
        SchemaValidator.AssertInvalid(resourceSchema, """{"extensions":[{"vsixId":"A","unknown":true}]}""", "VsExtensionList unknown entry property");
        SchemaValidator.AssertInvalid(resourceSchema, """{"unknown":true}""", "VsExtensionList unknown property");
        using JsonDocument schema = JsonDocument.Parse(VsExtensionListProperties.JsonSchema);
        Assert.False(schema.RootElement.GetProperty("additionalProperties"u8).GetBoolean());
        foreach (string name in new[] { "targetInstanceIds", "missingExtensions", "installedCount" })
        {
            Assert.True(schema.RootElement.GetProperty("properties"u8).GetProperty(name).GetProperty("readOnly"u8).GetBoolean());
        }

        using JsonDocument extensionSchema = JsonDocument.Parse(VsExtensionProperties.JsonSchema);
        Assert.Contains(extensionSchema.RootElement.GetProperty("required"u8).EnumerateArray(), element => element.GetString() == "extensionId");
        Assert.True(extensionSchema.RootElement.GetProperty("properties"u8).GetProperty("installedInstances"u8).GetProperty("readOnly"u8).GetBoolean());
    }

    [Fact]
    public async Task AllFortyFiveResources_AbsentStateGetAndTest_ConformToEmittedSchemas()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-absent-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            string sampleText = Path.Combine(tempRoot, "sample.txt");
            await File.WriteAllTextAsync(sampleText, "hello", TestContext.Current.CancellationToken);

            string sampleJson = Path.Combine(tempRoot, "sample.json");
            await File.WriteAllTextAsync(sampleJson, """{"a":1}""", TestContext.Current.CancellationToken);

            string sampleMcpJson = Path.Combine(tempRoot, "mcp.json");
            await File.WriteAllTextAsync(sampleMcpJson, """{"servers":{"demo":{"command":"echo"}}}""", TestContext.Current.CancellationToken);

            string sampleFlagsJson = Path.Combine(tempRoot, "flags.json");
            await File.WriteAllTextAsync(sampleFlagsJson, """["sample-flag@1"]""", TestContext.Current.CancellationToken);

            string sampleVsSettings = Path.Combine(tempRoot, "vs.vssettings");
            await File.WriteAllTextAsync(sampleVsSettings, "<UserSettings />", TestContext.Current.CancellationToken);

            string sampleProfileDir = Path.Combine(tempRoot, "profile-src");
            Directory.CreateDirectory(sampleProfileDir);

            AbsentProcessRunner absentRunner = new();
            DscResourceHost fsHost = FileSystemProgram.CreateHost();
            DscResourceHost devHost = DevToolsHostFactory.Create(absentRunner);
            DscResourceHost winHost = WindowsHostFactory.Create(
                platform: new FakeWindowsPlatform(),
                registryStore: new EmptyRegistryStore(),
                localGroupStore: new EmptyLocalGroupStore(),
                scheduledTaskStore: new EmptyScheduledTaskStore(),
                processRunner: absentRunner,
                environmentPathStore: new EmptyEnvironmentPathStore(),
                devDriveStore: new EmptyDevDriveStore());
            DscResourceHost vsHost = VisualStudioHostFactory.Create(
                platform: new FakeVisualStudioPlatform(),
                processRunner: absentRunner,
                vsEnvironment: new EmptyVsEnvironment(Path.Combine(tempRoot, "vs-localappdata")));
            DscResourceHost storeHost = StoreHostFactory.Create(
                platform: new FakeStorePlatform(),
                processRunner: absentRunner);
            DscResourceHost gitHost = GitHostFactory.Create(absentRunner);
            DscResourceHost psHost = PowerShellHostFactory.Create(absentRunner, Path.Combine(tempRoot, "missing-ps-repos.xml"));
            DscResourceHost wingetHost = WinGetHostFactory.Create(new FakeWinGetPlatform(), absentRunner);
            DscResourceHost dotnetHost = DotNetHostFactory.Create(absentRunner);
            DscResourceHost chocoHost = ChocolateyHostFactory.Create(new FakeChocolateyPlatform(), absentRunner);
            DscResourceHost githubHost = GitHubHostFactory.Create(absentRunner);
            DscResourceHost copilotHost = CopilotHostFactory.Create(absentRunner);
            DscResourceHost pythonHost = PythonHostFactory.Create(absentRunner);
            DscResourceHost npmHost = NpmHostFactory.Create(absentRunner);

            (DscResourceHost Host, string Command, string InputJson)[] cases =
            [
                // FileSystem (4)
                (fsHost, "directory",
                    JsonSerializer.Serialize(new DirectoryProperties { Path = Path.Combine(tempRoot, "missing-dir"), Ensure = true }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryProperties)),
                (fsHost, "file-copy",
                    JsonSerializer.Serialize(new FileCopyProperties { Destination = Path.Combine(tempRoot, "missing-dest.txt"), Source = sampleText }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyProperties)),
                (fsHost, "symbolic-link",
                    JsonSerializer.Serialize(new SymbolicLinkProperties { Path = Path.Combine(tempRoot, "missing-link"), Target = sampleText }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties)),
                (fsHost, "text-file",
                    JsonSerializer.Serialize(new TextFileProperties { Path = Path.Combine(tempRoot, "missing-text.txt"), Content = "inline" }, ShmuelieFileSystemResourcesJsonSerializerContext.Default.TextFileProperties)),

                // Copilot (3)
                (copilotHost, "copilot-plugin",
                    JsonSerializer.Serialize(new CopilotPluginProperties { Source = "shmuelie/demo" }, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotPluginProperties)),
                (copilotHost, "copilot-marketplace",
                    JsonSerializer.Serialize(new CopilotMarketplaceProperties { Name = "skills", Repository = "shmuelie/skills" }, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotMarketplaceProperties)),
                (copilotHost, "copilot-config",
                    JsonSerializer.Serialize(new CopilotConfigProperties { Key = "theme", Value = "dark" }, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotConfigProperties)),

                // GitHub (5)
                (githubHost, "github-cli-config",
                    JsonSerializer.Serialize(new GitHubCliConfigProperties { Key = "editor", Value = "vim" }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliConfigProperties)),
                (githubHost, "github-cli-extension",
                    JsonSerializer.Serialize(new GitHubCliExtensionProperties { Repository = "github/gh-copilot" }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliExtensionProperties)),
                (githubHost, "github-cli-alias",
                    JsonSerializer.Serialize(new GitHubCliAliasProperties { Name = "co", Expansion = "pr checkout" }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliAliasProperties)),
                (githubHost, "github-cli-git-credential",
                    JsonSerializer.Serialize(new GitHubCliGitCredentialProperties { Hostname = "github.com" }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliGitCredentialProperties)),
                (githubHost, "github-release-asset",
                    JsonSerializer.Serialize(new GitHubReleaseAssetProperties { Repository = "example/tool", AssetPattern = "tool-*.zip", Destination = Path.Combine(tempRoot, "missing-release-asset") }, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties)),

                // Python (5)
                (pythonHost, "uv-tool",
                    JsonSerializer.Serialize(new UvToolProperties { Name = "ruff" }, ShmueliePythonResourcesJsonSerializerContext.Default.UvToolProperties)),
                (pythonHost, "uv-tool-list",
                    JsonSerializer.Serialize(new UvToolListProperties { Tools = [new UvToolListEntry { Name = "ruff" }] }, ShmueliePythonResourcesJsonSerializerContext.Default.UvToolListProperties)),
                (pythonHost, "python-runtime",
                    JsonSerializer.Serialize(new PythonRuntimeProperties { Version = "3.14" }, ShmueliePythonResourcesJsonSerializerContext.Default.PythonRuntimeProperties)),
                (pythonHost, "pip-package",
                    JsonSerializer.Serialize(new PipPackageProperties { Name = "requests" }, ShmueliePythonResourcesJsonSerializerContext.Default.PipPackageProperties)),
                (pythonHost, "pip-package-list",
                    JsonSerializer.Serialize(new PipPackageListProperties { Packages = [new PipPackageListEntry { Name = "requests" }] }, ShmueliePythonResourcesJsonSerializerContext.Default.PipPackageListProperties)),

                // Npm (3)
                (npmHost, "npm-user-config",
                    JsonSerializer.Serialize(new NpmUserConfigProperties { Path = Path.Combine(tempRoot, "missing.npmrc"), Registry = "https://registry.npmjs.org/" }, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmUserConfigProperties)),
                (npmHost, "npm-package",
                    JsonSerializer.Serialize(new NpmPackageProperties { Name = "@scope/tool" }, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmPackageProperties)),
                (npmHost, "npm-package-list",
                    JsonSerializer.Serialize(new NpmPackageListProperties { Packages = [new NpmPackageListEntry { Name = "@scope/tool" }] }, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmPackageListProperties)),

                // DevTools (4)
                (devHost, "nuget-source",
                    JsonSerializer.Serialize(new NuGetSourceProperties { Name = "nuget.org", Source = "https://api.nuget.org/v3/index.json" }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties)),
                (devHost, "claude-mcp-servers",
                    JsonSerializer.Serialize(new ClaudeMcpServersProperties { SourceFile = sampleMcpJson }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersProperties)),
                (devHost, "vscode-user-profile",
                    JsonSerializer.Serialize(new VsCodeUserProfileProperties { Name = "AbsentProfile-" + Guid.NewGuid().ToString("N"), SourceDir = sampleProfileDir }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileProperties)),
                (devHost, "edge-local-state-flags",
                    JsonSerializer.Serialize(new EdgeLocalStateFlagsProperties { LocalStatePath = Path.Combine(tempRoot, "missing-local-state"), FlagsFile = sampleFlagsJson }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsProperties)),

                // Windows (6)
                (winHost, "registry-json-string",
                    JsonSerializer.Serialize(new RegistryJsonStringProperties { KeyPath = @"HKCU:\Software\ShmuelieAbsentTest", ValueName = "Layout", JsonFile = sampleJson }, ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringProperties)),
                (winHost, "scheduled-task",
                    JsonSerializer.Serialize(new ScheduledTaskProperties { Name = "ShmuelieAbsentTask", Execute = "cmd.exe" }, ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties)),
                (winHost, "local-group-member",
                    JsonSerializer.Serialize(new LocalGroupMemberProperties { GroupName = "Hyper-V Administrators", Members = ["alice"] }, ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberProperties)),
                (winHost, "environment-path",
                    JsonSerializer.Serialize(new EnvironmentPathProperties { Entry = @"C:\MissingTools\bin", Scope = "User" }, ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathProperties)),
                (winHost, "dev-drive-filters",
                    JsonSerializer.Serialize(new DevDriveFiltersProperties { DriveLetter = "D", Filters = ["PrjFlt"] }, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveFiltersProperties)),
                (winHost, "dev-drive",
                    JsonSerializer.Serialize(new DevDriveProperties { DriveLetter = "D" }, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveProperties)),

                // VisualStudio (5)
                (vsHost, "vs-settings",
                    JsonSerializer.Serialize(new VsSettingsProperties { ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "18", SettingsFile = sampleVsSettings, LocalAppDataDir = Path.Combine(tempRoot, "vs-localappdata") }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsSettingsProperties)),
                (vsHost, "vs-extension",
                    JsonSerializer.Serialize(new VsExtensionProperties { ExtensionId = "Contoso.MissingExt", ChannelId = "18" }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionProperties)),
                (vsHost, "vs-extension-list",
                    JsonSerializer.Serialize(new VsExtensionListProperties { Extensions = [new() { VsixId = "Contoso.MissingExt" }], ProductId = "Shmuelie.Nonexistent.Product", ChannelId = "18" }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListProperties)),
                (vsHost, "vs-components",
                    JsonSerializer.Serialize(new VsComponentsProperties { ChannelId = "18", Components = ["Microsoft.VisualStudio.Workload.ManagedDesktop"] }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties)),
                (vsHost, "vs-instance",
                    JsonSerializer.Serialize(new VsInstanceProperties { ProductId = "Shmuelie.Nonexistent.Product", ChannelId = "VisualStudio.18.Canary" }, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceProperties)),

                // Store (2)
                (storeHost, "app",
                    JsonSerializer.Serialize(new StoreAppProperties { Product = "9N0DX20HK701" }, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppProperties)),
                (storeHost, "app-updates",
                    JsonSerializer.Serialize(new StoreAppUpdatesProperties(), ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppUpdatesProperties)),

                // Git (1)
                (gitHost, "git-repository",
                    JsonSerializer.Serialize(new GitRepositoryProperties { Path = Path.Combine(tempRoot, "missing-git-repo"), Url = "https://github.com/shmuelie/demo.git" }, ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties)),

                // PowerShell (3)
                (psHost, "ps-resource-repository",
                    JsonSerializer.Serialize(new PSResourceRepositoryProperties { Name = "MissingRepo", Uri = "https://example.test/v3/index.json" }, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties)),
                (psHost, "ps-resource-repository-list",
                    JsonSerializer.Serialize(new PSResourceRepositoryListProperties { Repositories = [new PSResourceRepositoryProperties { Name = "MissingRepo", Uri = "https://example.test/v3/index.json" }] }, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties)),
                (psHost, "save-ps-resource",
                    JsonSerializer.Serialize(new SavePSResourceProperties { Path = Path.Combine(tempRoot, "missing-ps-mods"), Names = ["Pester"], Repository = "MissingRepo" }, ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties)),

                // WinGet (1)
                (wingetHost, "winget-pin",
                    JsonSerializer.Serialize(new WinGetPinProperties { Id = "Git.Git", PinType = "Blocking" }, ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinProperties)),

                // DotNet (1)
                (dotnetHost, "dotnet-tool",
                    JsonSerializer.Serialize(new DotNetToolProperties { PackageId = "dotnet-ef" }, ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties)),

                // Chocolatey (2)
                (chocoHost, "choco-installer",
                    JsonSerializer.Serialize(new ChocoInstallerProperties(), ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties)),
                (chocoHost, "choco-shim",
                    JsonSerializer.Serialize(new ChocoShimProperties { Name = "absent", TargetPath = @"C:\Tools\absent.exe" }, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoShimProperties)),
            ];

            Assert.Equal(45, cases.Length);

            foreach ((DscResourceHost host, string command, string inputJson) in cases)
            {
                StringWriter schemaOut = new();
                int schemaExit = await host.RunAsync([command, "schema"], TextReader.Null, schemaOut, new StringWriter(), TestContext.Current.CancellationToken);
                Assert.Equal(DscHostExitCodes.Success, schemaExit);
                JsonSchema schema = SchemaValidator.LoadSchemaFromText(schemaOut.ToString());

                StringWriter getOut = new();
                StringWriter getErr = new();
                int getExit = await host.RunAsync([command, "get"], new StringReader(inputJson), getOut, getErr, TestContext.Current.CancellationToken);
                Assert.True(getExit == DscHostExitCodes.Success, $"{host.ExecutableName}/{command} get failed ({getExit}): {getErr}");
                SchemaValidator.AssertValid(schema, getOut.ToString().Trim(), $"{host.ExecutableName}/{command} absent get output");

                StringWriter testOut = new();
                StringWriter testErr = new();
                int testExit = await host.RunAsync([command, "test"], new StringReader(inputJson), testOut, testErr, TestContext.Current.CancellationToken);
                Assert.True(testExit == DscHostExitCodes.Success, $"{host.ExecutableName}/{command} test failed ({testExit}): {testErr}");
                string[] lines = testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                Assert.Equal(2, lines.Length);
                SchemaValidator.AssertValid(schema, lines[0], $"{host.ExecutableName}/{command} absent test actualState");
            }
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private sealed class AbsentProcessRunner : IDscToolProcessRunner
    {
        public void RefreshProcessPath()
        {
        }

        public string? ResolveExecutable(string executableName) => "/fake/" + executableName;

        public Task<DscToolProcessResult> RunAsync(string executablePath, IReadOnlyList<string> arguments, TimeSpan? timeout, CancellationToken cancellationToken)
        {
            return Task.FromResult(new DscToolProcessResult(0, string.Empty, string.Empty, true));
        }
    }

    private sealed class EmptyDevDriveStore : IDevDriveStore
    {
        public Task<DevDriveVolumeInfo?> GetVolumeAsync(string driveLetter, CancellationToken cancellationToken) => Task.FromResult<DevDriveVolumeInfo?>(null);

        public Task<DevDriveDiskInfo> GetDiskAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<DevDriveSourceInfo> GetSourceAsync(string driveLetter, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task ResizeSourceAsync(string driveLetter, long sizeBytes, long minimumFreeSpaceBytes, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task CreatePartitionAsync(int diskNumber, string driveLetter, long sizeBytes, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task FormatAsync(string driveLetter, string? label, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task SetLabelAsync(string driveLetter, string label, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FakeWindowsPlatform : IWindowsPlatform
    {
        public bool IsWindows => true;
    }

    private sealed class FakeVisualStudioPlatform : IVisualStudioPlatform
    {
        public bool IsWindows => true;
    }

    private sealed class FakeStorePlatform : IStorePlatform
    {
        public bool IsWindows => true;
    }

    private sealed class FakeWinGetPlatform : IWinGetPlatform
    {
        public bool IsWindows => true;
    }

    private sealed class FakeChocolateyPlatform : IChocolateyPlatform
    {
        public bool IsWindows => true;

        public string? GetEnvironmentVariable(string name, EnvironmentVariableTarget target) => null;

        public void SetEnvironmentVariable(string name, string? value, EnvironmentVariableTarget target)
        {
        }

        public bool FileExists(string path) => false;

        public void DeleteFile(string path) => throw new InvalidOperationException("Unexpected file deletion.");
    }

    private sealed class EmptyRegistryStore : IWindowsRegistryStore
    {
        public string? GetStringValue(string keyPath, string valueName) => null;

        public void SetStringValue(string keyPath, string valueName, string value)
        {
        }
    }

    private sealed class EmptyEnvironmentPathStore : IEnvironmentPathStore
    {
        public string? GetRawPath(string scope) => null;

        public void SetRawExpandPath(string scope, string rawPath)
        {
        }

        public void BroadcastEnvironmentChange()
        {
        }
    }

    private sealed class EmptyLocalGroupStore : ILocalGroupStore
    {
        public IReadOnlyList<string> GetMembers(string groupName) => [];

        public void AddMembers(string groupName, IReadOnlyList<string> members)
        {
        }
    }

    private sealed class EmptyScheduledTaskStore : IScheduledTaskStore
    {
        public Task<ScheduledTaskInfo?> GetTaskAsync(string name, CancellationToken cancellationToken) => Task.FromResult<ScheduledTaskInfo?>(null);

        public Task RegisterTaskXmlAsync(string name, string xmlContent, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class EmptyVsEnvironment(string localAppData) : IVsEnvironment
    {
        public string? ResolveVsWherePath() => null;

        public string? ResolveVsInstallerPath() => null;

        public string? ResolveSetupExePath() => null;

        public Task WaitForActiveSetupProcessesAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Absent-state conformance must not wait for setup.");

        public Task<DscToolProcessResult> RunSetupProcessAsync(
            string setupExePath,
            IReadOnlyList<string> arguments,
            TimeSpan timeout,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Absent-state conformance must not launch setup.");

        public string GetVsInstancesRootPath() => Path.Combine(localAppData, "_Instances");

        public bool IsDevenvRunning(string devenvPath) => false;

        public string GetDefaultLocalAppDataDir() => localAppData;
    }
}