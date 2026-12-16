using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.ExportMatcher;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources;
using Shmuelie.Dsc.Resources.Appx;
using Shmuelie.Dsc.Resources.Git;
using Shmuelie.Dsc.Resources.PSResourceGet;
using Shmuelie.Dsc.Resources.VisualStudio;
using Shmuelie.Dsc.Resources.Windows;
using Shmuelie.Dsc.Resources.WinGet;

JsonSerializerOptions options = new()
{
    TypeInfoResolver = JsonTypeInfoResolver.Combine(
        WinGetResourcesJsonSerializerContext.Default,
        PSResourceGetResourcesJsonSerializerContext.Default,
        VisualStudioResourcesJsonSerializerContext.Default,
        AppxResourcesJsonSerializerContext.Default,
        GitResourcesJsonSerializerContext.Default,
        DscBuiltinResourcesJsonSerializerContext.Default,
        DscJsonSerializerContext.Default)
};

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
        DscConfigurationResource.FromResource(git, GitResourcesJsonSerializerContext.Default.GitCloneResource)
    ]
};

string json = JsonSerializer.Serialize(doc, options);
DscConfigurationDocument reparsed = JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationDocument)!;

DscExportSelectionResult match = DscExportMatcher.SelectBestMatch(
    doc,
    [new DscExportCandidate("self", reparsed)]);

if (match.BestMatch.Score < 0.999 || match.BestMatch.MatchedResourceCount != 6)
{
    throw new InvalidOperationException($"Expected perfect 6-resource match, got score={match.BestMatch.Score}, matched={match.BestMatch.MatchedResourceCount}.");
}

Console.WriteLine($"Package smoke passed: {match.BestMatch.MatchedResourceCount}/6 resources matched (score {match.BestMatch.Score:F4}).");
