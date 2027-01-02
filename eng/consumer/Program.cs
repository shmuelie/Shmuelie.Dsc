using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Cli;
using Shmuelie.Dsc.ExportMatcher;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources;
using Shmuelie.Dsc.Resources.Appx;
using Shmuelie.Dsc.Resources.FileSystem;
using Shmuelie.Dsc.Resources.Git;
using Shmuelie.Dsc.Resources.PSResourceGet;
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
using Shmuelie.Dsc.Resources.VisualStudio;
using Shmuelie.Dsc.Resources.Windows;
using Shmuelie.Dsc.Resources.WindowsDeveloper;
using Shmuelie.Dsc.Resources.WindowsUpdate;
using Shmuelie.Dsc.Resources.WinGet;
using Shmuelie.Dsc.Settings;
using Shmuelie.Dsc.Yaml;

const string schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

RegistryResource registry = new()
{
    Name = "longPaths",
    Properties = new RegistryProperties
    {
        KeyPath = @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem",
        ValueName = "LongPathsEnabled",
        ValueData = new RegistryDWordValueData(1)
    }
};

WinGetPackageResource winget = new()
{
    Name = "PowerShell",
    Properties = new WinGetPackageProperties { Id = "Microsoft.PowerShell", Source = "winget" }
};

PSResourceListResource psRes = new()
{
    Name = "Modules",
    Properties = new PSResourceListProperties { RepositoryName = "PSGallery" }
};

VSComponentsResource vs = new()
{
    Name = "VS",
    Properties = new VSComponentsProperties
    {
        ProductId = "Microsoft.VisualStudio.Product.Community",
        ChannelId = "VisualStudio.17.Release"
    }
};

AppxPackageResource appx = new()
{
    Name = "App",
    Properties = new AppxPackageProperties { PackageFamilyName = "Contoso.App_8wekyb3d8bbwe" }
};

GitCloneResource git = new()
{
    Name = "Repo",
    Properties = new GitCloneProperties { Url = "https://github.com/example/repo.git" }
};

FileContentResource file = new()
{
    Name = "ConfigFile",
    Properties = new FileContentProperties { Path = @"C:\Temp\app.conf", Content = "ok=true" }
};

UpdateListResource updates = new()
{
    Name = "CriticalUpdates",
    Properties = new UpdateListProperties
    {
        Updates = [new WindowsUpdateEntry { MsrcSeverity = WindowsUpdateSeverity.Critical, IsInstalled = false }]
    }
};

WindowsExplorerResource explorer = new()
{
    Name = "Explorer",
    Properties = new WindowsExplorerProperties { FileExtensions = WindowsExplorerVisibility.Show }
};

DevDriveResource devDrive = new()
{
    Name = "DevelopmentDrive",
    Properties = new DevDriveProperties { DriveLetter = "D", MinimumSizeGb = 50, Label = "Development" }
};

DirectoryResource shmuelieDir = new()
{
    Name = "WorkspaceDir",
    Properties = new DirectoryProperties { Path = "/tmp/workspace", Ensure = true }
};

TextFileResource shmuelieText = new()
{
    Name = "ManagedConfig",
    Properties = new TextFileProperties { Path = "app.conf", KnownFolder = "MyDocuments", Content = "ok=true\n", LineEnding = "CrLf", BackupExisting = true }
};

NuGetSourceResource nugetSource = new()
{
    Name = "NuGetOrg",
    Properties = new NuGetSourceProperties { Name = "nuget.org", Source = "https://api.nuget.org/v3/index.json" }
};

UvToolResource uvTool = new()
{
    Name = "RuffTool",
    Properties = new UvToolProperties { Name = "ruff" }
};

RegistryJsonStringResource regJson = new()
{
    Name = "TaskbarLayout",
    Properties = new RegistryJsonStringProperties { KeyPath = @"HKCU:\Software\Example", ValueName = "Layout", JsonFile = "layout.json" }
};

StoreAppResource storeApp = new()
{
    Name = "Terminal",
    Properties = new StoreAppProperties { Product = "9N0DX20HK701", PackageId = "Microsoft.WindowsTerminal_8wekyb3d8bbwe" }
};

GitRepositoryResource shmuelieGit = new()
{
    Name = "DotfilesRepo",
    Properties = new GitRepositoryProperties { Path = "/tmp/dotfiles", Url = "https://github.com/example/dotfiles.git", Branch = "main" }
};

PSResourceRepositoryResource shmueliePsRepo = new()
{
    Name = "GalleryRepo",
    Properties = new PSResourceRepositoryProperties { Name = "PSGallery", Uri = "https://www.powershellgallery.com/api/v2", Trusted = true }
};

WinGetPinResource shmuelieWinGetPin = new()
{
    Name = "PinGit",
    Properties = new WinGetPinProperties { Id = "Git.Git", Source = "winget", PinType = "Blocking" }
};

DotNetToolResource shmuelieDotNetTool = new()
{
    Name = "DotNetEf",
    Properties = new DotNetToolProperties { PackageId = "dotnet-ef", Version = "9.0.1" }
};

ChocoInstallerResource shmuelieChocoInstaller = new()
{
    Name = "Choco",
    Properties = new ChocoInstallerProperties { InstallDirectory = ChocoInstallerProperties.DefaultInstallDirectory }
};

ChocoShimResource shmuelieChocoShim = new()
{
    Name = "DemoShim",
    Properties = new ChocoShimProperties { Name = "demo", TargetPath = @"C:\Tools\demo.exe", Gui = true, Command = "--version" }
};

GitHubCliConfigResource shmuelieGitHubConfig = new()
{
    Name = "GhConfig",
    Properties = new GitHubCliConfigProperties { Key = "git_protocol", Value = "ssh" }
};

CopilotConfigResource shmuelieCopilotConfig = new()
{
    Name = "CopilotCfg",
    Properties = new CopilotConfigProperties { Key = "theme", Value = "dark" }
};

NpmPackageResource shmuelieNpmPkg = new()
{
    Name = "NpmTool",
    Properties = new NpmPackageProperties { Name = "@scope/tool", Version = "1.0.0" }
};

VsComponentsResource shmuelieVsComp = new()
{
    Name = "VsWorkloads",
    Properties = new VsComponentsProperties { ChannelId = "18", Components = ["Microsoft.VisualStudio.Workload.ManagedDesktop"] }
};

VsInstanceResource shmuelieVsInstance = new()
{
    Name = "VsInstance",
    Properties = new VsInstanceProperties
    {
        ProductId = "Microsoft.VisualStudio.Product.Enterprise",
        ChannelId = "VisualStudio.18.Canary",
        ChannelUri = "https://example.org/vs/channel"
    }
};

VsExtensionListResource shmuelieVsExtensions = new()
{
    Name = "VsExtensions",
    Properties = new VsExtensionListProperties
    {
        ChannelId = "18",
        AllInstances = true,
        Extensions = [new() { VsixId = "Contoso.Extension", MarketplaceName = "Contoso.Sample" }]
    }
};
string vsExtensionListJson = JsonSerializer.Serialize(shmuelieVsExtensions, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListResource);
using JsonDocument vsExtensionListSchema = JsonDocument.Parse(VsExtensionListProperties.JsonSchema);
if (JsonSerializer.Deserialize(vsExtensionListJson, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListResource) != shmuelieVsExtensions
    || vsExtensionListSchema.RootElement.GetProperty("additionalProperties").GetBoolean())
{
    throw new InvalidOperationException("Visual Studio extension-list model smoke check failed.");
}

DscConfigurationDocument doc = new()
{
    Schema = schema,
    Resources =
    [
        DscConfigurationResource.FromResource(registry, DscBuiltinResourcesJsonSerializerContext.Default.RegistryResource),
        DscConfigurationResource.FromResource(winget, WinGetResourcesJsonSerializerContext.Default.WinGetPackageResource),
        DscConfigurationResource.FromResource(psRes, PSResourceGetResourcesJsonSerializerContext.Default.PSResourceListResource),
        DscConfigurationResource.FromResource(vs, VisualStudioResourcesJsonSerializerContext.Default.VSComponentsResource),
        DscConfigurationResource.FromResource(appx, AppxResourcesJsonSerializerContext.Default.AppxPackageResource),
        DscConfigurationResource.FromResource(git, GitResourcesJsonSerializerContext.Default.GitCloneResource),
        DscConfigurationResource.FromResource(file, FileSystemResourcesJsonSerializerContext.Default.FileContentResource),
        DscConfigurationResource.FromResource(updates, WindowsUpdateResourcesJsonSerializerContext.Default.UpdateListResource),
        DscConfigurationResource.FromResource(explorer, WindowsDeveloperResourcesJsonSerializerContext.Default.WindowsExplorerResource),
        DscConfigurationResource.FromResource(shmuelieDir, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryResource),
        DscConfigurationResource.FromResource(shmuelieText, ShmuelieFileSystemResourcesJsonSerializerContext.Default.TextFileResource),
        DscConfigurationResource.FromResource(nugetSource, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceResource),
        DscConfigurationResource.FromResource(uvTool, ShmueliePythonResourcesJsonSerializerContext.Default.UvToolResource),
        DscConfigurationResource.FromResource(regJson, ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringResource),
        DscConfigurationResource.FromResource(devDrive, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveResource),
        DscConfigurationResource.FromResource(storeApp, ShmuelieStoreResourcesJsonSerializerContext.Default.StoreAppResource),
        DscConfigurationResource.FromResource(shmuelieGit, ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryResource),
        DscConfigurationResource.FromResource(shmueliePsRepo, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryResource),
        DscConfigurationResource.FromResource(shmuelieWinGetPin, ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinResource),
        DscConfigurationResource.FromResource(shmuelieDotNetTool, ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolResource),
        DscConfigurationResource.FromResource(shmuelieChocoInstaller, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerResource),
        DscConfigurationResource.FromResource(shmuelieChocoShim, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoShimResource),
        DscConfigurationResource.FromResource(shmuelieGitHubConfig, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliConfigResource),
        DscConfigurationResource.FromResource(shmuelieCopilotConfig, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotConfigResource),
        DscConfigurationResource.FromResource(shmuelieNpmPkg, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmPackageResource),
        DscConfigurationResource.FromResource(shmuelieVsComp, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsResource),
        DscConfigurationResource.FromResource(shmuelieVsInstance, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceResource),
        DscConfigurationResource.FromResource(shmuelieVsExtensions, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListResource)
    ]
};

string json = JsonSerializer.Serialize(doc, DscJsonSerializerContext.Default.DscConfigurationDocument);
DscConfigurationDocument reparsed = JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationDocument)!;

DscExportSelectionResult match = DscExportMatcher.SelectBestMatch(
    doc,
    [new DscExportCandidate("self", reparsed)]);

if (match.BestMatch.Score < 0.999 || match.BestMatch.MatchedResourceCount != 28)
{
    throw new InvalidOperationException($"Expected perfect 28-resource match, got score={match.BestMatch.Score}, matched={match.BestMatch.MatchedResourceCount}.");
}

Console.WriteLine($"Package smoke passed: {match.BestMatch.MatchedResourceCount}/28 resources matched (score {match.BestMatch.Score:F4}).");

DscCliClient cli = new(
    new DscCliOptions { ExecutablePath = "dsc", TraceLevel = DscTraceLevel.Warn },
    new StubProcessRunner("""{"type":"Microsoft.DSC.Debug/Echo","kind":"resource","version":"1.0.0"}"""));
DscCliResult<IReadOnlyList<DscResourceListEntry>> listed = await cli.ResourceListAsync();
if (listed.Value.Count != 1 || listed.Value[0].Type != "Microsoft.DSC.Debug/Echo")
{
    throw new InvalidOperationException("Shmuelie.Dsc.Cli smoke check failed.");
}

string yaml = DscYamlSerializer.SerializeDocument(doc);
DscConfigurationDocument? fromYaml = DscYamlSerializer.DeserializeDocument(yaml);
if (!doc.Equals(fromYaml))
{
    throw new InvalidOperationException("Shmuelie.Dsc.Yaml round-trip smoke check failed.");
}

using AnonymousPipeServerStream clientToServerOut = new(PipeDirection.Out);
using AnonymousPipeClientStream clientToServerIn = new(PipeDirection.In, clientToServerOut.ClientSafePipeHandle);
using AnonymousPipeServerStream serverToClientOut = new(PipeDirection.Out);
using AnonymousPipeClientStream serverToClientIn = new(PipeDirection.In, serverToClientOut.ClientSafePipeHandle);

DscJsonRpcServer rpcServer = new([new SmokeRpcHandler()]);
Task serverTask = rpcServer.ServeAsync(clientToServerIn, serverToClientOut);
await using (DscJsonRpcClient rpcClient = new(serverToClientIn, clientToServerOut))
{
    DscClientInitializeResult init = await rpcClient.InitializeAsync();
    DscGetResponse rpcGet = await rpcClient.ResourceGetAsync("Contoso/Smoke");
    if (init.ProtocolVersion != 1 || rpcGet.ActualState.GetProperty("ok").GetBoolean() is not true)
    {
        throw new InvalidOperationException("Shmuelie.Dsc.JsonRpc smoke check failed.");
    }

    await rpcClient.ShutdownAsync();
    await rpcClient.ExitAsync();
}
await serverTask;

SmokeHostedResource smokeResource = new();
DscResourceHost hosted = new DscResourceHostBuilder("smoke-host", "1.0.0")
    .AddResource(smokeResource)
    .Build();
DscResourceManifest embeddedManifest = hosted.CreateManifest(smokeResource);
DscResourceManifest commandManifest = hosted.CreateManifest(smokeResource, DscManifestTransport.Cli, DscManifestSchemaMode.Command);
StringWriter hostOut = new();
int hostExit = await hosted.RunAsync(["manifest", "print"], new StringReader(string.Empty), hostOut, new StringWriter(), CancellationToken.None);
if (hostExit != 0
    || !hostOut.ToString().Contains("Contoso/HostedSmoke", StringComparison.Ordinal)
    || embeddedManifest.ResourceSchema?.Embedded is null
    || embeddedManifest.ResourceSchema.Command is not null
    || commandManifest.ResourceSchema?.Command is null
    || commandManifest.ResourceSchema.Embedded is not null)
{
    throw new InvalidOperationException("Shmuelie.Dsc.Hosting smoke check failed.");
}

if (!SmokeSchemaModel.JsonSchema.Contains("\"smokeName\"", StringComparison.Ordinal)
    || !DirectoryProperties.JsonSchema.Contains("\"path\"", StringComparison.Ordinal)
    || !TextFileProperties.JsonSchema.Contains("\"knownFolder\"", StringComparison.Ordinal))
{
    throw new InvalidOperationException("Shmuelie.Dsc.SchemaGen smoke check failed.");
}

string settingsDirectory = Path.Combine(Directory.GetCurrentDirectory(), $".settings-smoke-{Guid.NewGuid():N}");
try
{
    JsonSettingsFileStore settingsStore = new(Path.Combine(settingsDirectory, "settings.json"),
        new() { OwnerOnlyPermissions = true, WriteIndented = true });
    await settingsStore.WriteAsync(new JsonObject { ["theme"] = "dark", ["count"] = 7, ["unmanaged"] = true });
    IDscResourceHandler settingsHandler = new SmokeSettingsHandler(settingsStore);
    DscResourceContext actualContext = new("Contoso/SettingsSmoke", DscExecutionKind.Actual,
        (_, _, _) => Task.CompletedTask, (_, _, _) => Task.CompletedTask);
    DscResourceContext whatIfContext = new("Contoso/SettingsSmoke", DscExecutionKind.WhatIf,
        (_, _, _) => Task.CompletedTask, (_, _, _) => Task.CompletedTask);
    using JsonDocument desiredSettings = JsonDocument.Parse("""{"theme":"light"}""");
    DscSetResponse predicted = await settingsHandler.SetAsync(desiredSettings.RootElement, whatIfContext, CancellationToken.None);
    if (predicted.AfterState.GetProperty("theme").GetString() != "light" ||
        (await settingsStore.ReadAsync())["theme"]!.GetValue<string>() != "dark")
    {
        throw new InvalidOperationException("Shmuelie.Dsc.Settings whatIf smoke check failed.");
    }

    await settingsHandler.SetAsync(desiredSettings.RootElement, actualContext, CancellationToken.None);
    using JsonDocument resetSettings = JsonDocument.Parse("""{"theme":null,"count":0}""");
    await settingsHandler.SetAsync(resetSettings.RootElement, actualContext, CancellationToken.None);
    JsonObject persistedSettings = await settingsStore.ReadAsync();
    if (!persistedSettings.ContainsKey("theme") || persistedSettings["theme"] is not null ||
        persistedSettings["count"]!.GetValue<int>() != 0 || !persistedSettings["unmanaged"]!.GetValue<bool>() ||
        !settingsHandler.JsonSchemaText.Contains("\"theme\"", StringComparison.Ordinal))
    {
        throw new InvalidOperationException("Shmuelie.Dsc.Settings projection smoke check failed.");
    }
}
finally
{
    if (Directory.Exists(settingsDirectory))
    {
        Directory.Delete(settingsDirectory, recursive: true);
    }
}

[DscResourceSchema(Title = "SettingsSmoke")]
sealed partial record SmokeSettingsProperties
{
    [JsonPropertyName("theme")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Theme { get; init; }

    [JsonPropertyName("count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Count { get; init; }
}

[JsonSerializable(typeof(SmokeSettingsProperties))]
sealed partial class SmokeSettingsJsonContext : JsonSerializerContext;

sealed class SmokeSettingsHandler(JsonSettingsFileStore store) :
    JsonSettingsResourceHandlerBase<SmokeSettingsProperties>(SmokeSettingsJsonContext.Default.SmokeSettingsProperties)
{
    public override string ResourceType => "Contoso/SettingsSmoke";
    public override string CommandName => "settings-smoke";
    public override string Description => "Smoke test JSON settings.";
    protected override JsonSettingsFileStore GetFileStore(SmokeSettingsProperties desired) => store;
}

[DscResourceSchema(Title = "SmokeSchemaModel")]
sealed partial record SmokeSchemaModel
{
    [System.Text.Json.Serialization.JsonPropertyName("smokeName")]
    public required string SmokeName { get; init; }
}

sealed class SmokeHostedResource : IDscResourceHandler
{
    public string ResourceType => "Contoso/HostedSmoke";
    public string CommandName => "smoke";
    public string Description => "Smoke test resource.";
    public IReadOnlyList<string> Tags => [];
    public DscResourceCapabilities Capabilities => DscResourceCapabilities.Get;
    public bool ImplementsPretest => true;
    public bool HandlesExist => false;
    public string JsonSchemaText => """{"type":"object"}""";

    public Task<DscGetResponse> GetAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken) =>
        Task.FromResult(new DscGetResponse { ActualState = JsonDocument.Parse("""{"ok":true}""").RootElement.Clone() });

    public Task<DscTestResponse> TestAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken) =>
        throw new DscResourceUnsupportedException("test");

    public Task<DscSetResponse> SetAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken) =>
        throw new DscResourceUnsupportedException("set");

    public Task DeleteAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken) =>
        throw new DscResourceUnsupportedException("delete");

    public Task<DscConfigurationDocument> ExportAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken) =>
        throw new DscResourceUnsupportedException("export");
}

sealed class SmokeRpcHandler : IDscResourceRpcHandler
{
    public string ResourceType => "Contoso/Smoke";

    public Task<DscGetResponse> GetAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(new DscGetResponse { ActualState = JsonDocument.Parse("""{"ok":true}""").RootElement.Clone() });
}

sealed class StubProcessRunner(string stdout) : IDscProcessRunner
{
    public Task<DscProcessResult> RunAsync(DscProcessRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new DscProcessResult(0, stdout, string.Empty));
}