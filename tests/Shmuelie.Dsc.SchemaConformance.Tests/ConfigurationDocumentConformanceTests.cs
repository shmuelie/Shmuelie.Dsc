using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Corvus.Text.Json.Validator;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources;
using Shmuelie.Dsc.Resources.Appx;
using Shmuelie.Dsc.Resources.Debug;
using Shmuelie.Dsc.Resources.Dsc;
using Shmuelie.Dsc.Resources.Git;
using Shmuelie.Dsc.Resources.OS;
using Shmuelie.Dsc.Resources.PackageManagement;
using Shmuelie.Dsc.Resources.PSResourceGet;
using Shmuelie.Dsc.Resources.Transitional;
using Shmuelie.Dsc.Resources.VisualStudio;
using Shmuelie.Dsc.Resources.Windows;
using Shmuelie.Dsc.Resources.WinGet;

namespace Shmuelie.Dsc.SchemaConformance.Tests;

public sealed class ConfigurationDocumentConformanceTests
{
    private const string DocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    private static readonly JsonSchema DocumentSchema = SchemaValidator.LoadSchema("bundled/config/document.json");

    private static readonly JsonSerializerOptions CombinedOptions = new()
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

    [Fact]
    public void MinimalConfigurationDocumentConformsToSchema()
    {
        DscConfigurationDocument document = new()
        {
            Schema = DocumentSchemaUri,
            Resources = []
        };

        string json = JsonSerializer.Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument);
        SchemaValidator.AssertValid(DocumentSchema, json, nameof(MinimalConfigurationDocumentConformsToSchema));
    }

    [Fact]
    public void RichConfigurationDocumentWithParametersVariablesMetadataAndResourcesConformsToSchema()
    {
        DscMetadata metadata = new()
        {
            MicrosoftDsc = new DscExecutionInformation
            {
                SecurityContext = DscSecurityContextKind.Elevated
            },
            ExtensionData = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["purpose"] = JsonDocument.Parse("\"conformance\"").RootElement.Clone()
            }
        };

        DscConfigurationResource echoResource = DscConfigurationResource.FromResource(
            new DscEchoResource
            {
                Name = "echo",
                Properties = new DscEchoProperties
                {
                    Output = JsonDocument.Parse("\"hello\"").RootElement.Clone()
                }
            },
            DscBuiltinResourcesJsonSerializerContext.Default.DscEchoResource);

        DscConfigurationResource dependentResource = new()
        {
            Name = "registry",
            Type = RegistryResource.ResourceType,
            DependsOn = ["[resourceId('Microsoft.DSC.Debug/Echo', 'echo')]"],
            Properties = JsonDocument.Parse("""{"keyPath":"HKCU\\Software\\Example"}""").RootElement.Clone()
        };

        DscGroupResource group = new()
        {
            Name = "grouped",
            Properties = new DscConfigurationDocument
            {
                Schema = DocumentSchemaUri,
                Resources = [echoResource]
            }
        };

        DscIncludeResource include = new()
        {
            Name = "included",
            Properties = new DscIncludeProperties
            {
                ConfigurationFile = "./nested.dsc.yaml"
            }
        };

        DscConfigurationDocument document = new()
        {
            Schema = DocumentSchemaUri,
            Metadata = metadata,
            Parameters = new Dictionary<string, DscParameter>(StringComparer.Ordinal)
            {
                ["environment"] = new DscParameter
                {
                    Type = DscDataType.String,
                    DefaultValue = JsonDocument.Parse("\"dev\"").RootElement.Clone(),
                    AllowedValues =
                    [
                        JsonDocument.Parse("\"dev\"").RootElement.Clone(),
                        JsonDocument.Parse("\"prod\"").RootElement.Clone()
                    ],
                    MinLength = 2,
                    MaxLength = 16,
                    Description = "Target environment name."
                },
                ["retryCount"] = new DscParameter
                {
                    Type = DscDataType.Int,
                    DefaultValue = JsonDocument.Parse("3").RootElement.Clone(),
                    MinValue = 0,
                    MaxValue = 10
                },
                ["enabled"] = new DscParameter { Type = DscDataType.Bool },
                ["tags"] = new DscParameter { Type = DscDataType.Array },
                ["settings"] = new DscParameter { Type = DscDataType.Object }
            },
            Variables = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["prefix"] = JsonDocument.Parse("\"contoso\"").RootElement.Clone()
            },
            Resources =
            [
                echoResource,
                dependentResource,
                DscConfigurationResource.FromResource(group, DscJsonSerializerContext.Default.DscGroupResource),
                DscConfigurationResource.FromResource(include, DscJsonSerializerContext.Default.DscIncludeResource)
            ]
        };

        string json = JsonSerializer.Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument);
        SchemaValidator.AssertValid(DocumentSchema, json, nameof(RichConfigurationDocumentWithParametersVariablesMetadataAndResourcesConformsToSchema));
    }

    [Fact]
    public void ConfigurationDocumentWithAllBuiltinAndProviderResourcesConformsToSchema()
    {
        DscConfigurationDocument document = new()
        {
            Schema = DocumentSchemaUri,
            Resources =
            [
                DscConfigurationResource.FromResource(
                    new DscEchoResource
                    {
                        Name = "echo",
                        Properties = new DscEchoProperties { Output = JsonDocument.Parse("\"ok\"").RootElement.Clone() }
                    },
                    DscBuiltinResourcesJsonSerializerContext.Default.DscEchoResource),
                DscConfigurationResource.FromResource(
                    new OSInfoResource
                    {
                        Name = "os",
                        Properties = new OSInfoProperties { Family = OSFamily.Windows }
                    },
                    DscBuiltinResourcesJsonSerializerContext.Default.OSInfoResource),
                DscConfigurationResource.FromResource(
                    new RebootPendingResource { Name = "reboot", Properties = new RebootPendingProperties() },
                    DscBuiltinResourcesJsonSerializerContext.Default.RebootPendingResource),
                DscConfigurationResource.FromResource(
                    new RegistryResource
                    {
                        Name = "reg",
                        Properties = new RegistryProperties
                        {
                            KeyPath = @"HKLM\SOFTWARE\Contoso",
                            ValueName = "Enabled",
                            ValueData = new RegistryDWordValueData(1)
                        }
                    },
                    DscBuiltinResourcesJsonSerializerContext.Default.RegistryResource),
                DscConfigurationResource.FromResource(
                    new ServiceResource
                    {
                        Name = "svc",
                        Properties = new ServiceProperties { Name = "w32time", Status = ServiceStatus.Running }
                    },
                    DscBuiltinResourcesJsonSerializerContext.Default.ServiceResource),
                DscConfigurationResource.FromResource(
                    new FeatureOnDemandListResource
                    {
                        Name = "fod",
                        Properties = new FeatureOnDemandListProperties
                        {
                            Capabilities = [new FeatureOnDemandCapability { Identity = "OpenSSH.Client~~~~0.0.1.0", State = DismFeatureState.Installed }]
                        }
                    },
                    DscBuiltinResourcesJsonSerializerContext.Default.FeatureOnDemandListResource),
                DscConfigurationResource.FromResource(
                    new OptionalFeatureListResource
                    {
                        Name = "opt",
                        Properties = new OptionalFeatureListProperties
                        {
                            Features = [new OptionalFeatureEntry { FeatureName = "Microsoft-Hyper-V", State = DismFeatureState.Installed }]
                        }
                    },
                    DscBuiltinResourcesJsonSerializerContext.Default.OptionalFeatureListResource),
                DscConfigurationResource.FromResource(
                    new FirewallRuleListResource
                    {
                        Name = "fw",
                        Properties = new FirewallRuleListProperties
                        {
                            Rules = [new FirewallRule { Name = "Allow-Https", Direction = FirewallRuleDirection.Inbound, Action = FirewallRuleAction.Allow }]
                        }
                    },
                    DscBuiltinResourcesJsonSerializerContext.Default.FirewallRuleListResource),
                DscConfigurationResource.FromResource(
                    new AptPackageResource { Name = "apt", Properties = new AptPackageProperties { PackageName = "git" } },
                    DscBuiltinResourcesJsonSerializerContext.Default.AptPackageResource),
                DscConfigurationResource.FromResource(
                    new BrewPackageResource { Name = "brew", Properties = new BrewPackageProperties { PackageName = "jq" } },
                    DscBuiltinResourcesJsonSerializerContext.Default.BrewPackageResource),
                DscConfigurationResource.FromResource(
                    new RunCommandOnSetResource { Name = "run", Properties = new RunCommandOnSetProperties { Executable = "whoami" } },
                    DscBuiltinResourcesJsonSerializerContext.Default.RunCommandOnSetResource),
                DscConfigurationResource.FromResource(
                    new PowerShellScriptResource { Name = "ps", Properties = new PowerShellScriptProperties { GetScript = "'ok'" } },
                    DscBuiltinResourcesJsonSerializerContext.Default.PowerShellScriptResource),
                DscConfigurationResource.FromResource(
                    new WindowsPowerShellScriptResource { Name = "wps", Properties = new WindowsPowerShellScriptProperties { GetScript = "'ok'" } },
                    DscBuiltinResourcesJsonSerializerContext.Default.WindowsPowerShellScriptResource),
                DscConfigurationResource.FromResource(
                    new DscAssertionResource
                    {
                        Name = "assert",
                        Properties = new DscConfigurationDocument
                        {
                            Schema = DocumentSchemaUri,
                            Resources = []
                        }
                    },
                    DscBuiltinResourcesJsonSerializerContext.Default.DscAssertionResource),
                DscConfigurationResource.FromResource(
                    new WinGetPackageResource { Name = "winget", Properties = new WinGetPackageProperties { Id = "Microsoft.PowerShell" } },
                    WinGetResourcesJsonSerializerContext.Default.WinGetPackageResource),
                DscConfigurationResource.FromResource(
                    new PSResourceListResource { Name = "psres", Properties = new PSResourceListProperties { RepositoryName = "PSGallery" } },
                    PSResourceGetResourcesJsonSerializerContext.Default.PSResourceListResource),
                DscConfigurationResource.FromResource(
                    new VSComponentsResource { Name = "vs", Properties = new VSComponentsProperties { ProductId = "Microsoft.VisualStudio.Product.Community", ChannelId = "VisualStudio.17.Release" } },
                    VisualStudioResourcesJsonSerializerContext.Default.VSComponentsResource),
                DscConfigurationResource.FromResource(
                    new AppxPackageResource { Name = "appx", Properties = new AppxPackageProperties { PackageFamilyName = "Contoso.App_8wekyb3d8bbwe" } },
                    AppxResourcesJsonSerializerContext.Default.AppxPackageResource),
                DscConfigurationResource.FromResource(
                    new GitCloneResource { Name = "git", Properties = new GitCloneProperties { Url = "https://github.com/example/repo.git" } },
                    GitResourcesJsonSerializerContext.Default.GitCloneResource)
            ]
        };

        string json = JsonSerializer.Serialize(document, CombinedOptions);
        SchemaValidator.AssertValid(DocumentSchema, json, nameof(ConfigurationDocumentWithAllBuiltinAndProviderResourcesConformsToSchema));
    }

    [Fact]
    public void TypedConfigurationDocumentsConformToSchema()
    {
        DscTypedConfigurationDocument<WinGetPackageResource> wingetDoc = new()
        {
            Schema = DocumentSchemaUri,
            Resources =
            [
                new WinGetPackageResource
                {
                    Name = "pwsh",
                    Properties = new WinGetPackageProperties { Id = "Microsoft.PowerShell", Source = "winget" }
                }
            ]
        };

        string wingetJson = JsonSerializer.Serialize(
            wingetDoc,
            WinGetResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentWinGetPackageResource);
        SchemaValidator.AssertValid(DocumentSchema, wingetJson, "WinGet typed document");

        DscTypedConfigurationDocument<RegistryResource> registryDoc = new()
        {
            Schema = DocumentSchemaUri,
            Resources =
            [
                new RegistryResource
                {
                    Name = "reg",
                    Properties = new RegistryProperties { KeyPath = @"HKCU\Software\Example" }
                }
            ]
        };

        string registryJson = JsonSerializer.Serialize(
            registryDoc,
            DscBuiltinResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentRegistryResource);
        SchemaValidator.AssertValid(DocumentSchema, registryJson, "Registry typed document");
    }

    [Fact]
    public void InvalidConfigurationDocumentIsRejectedBySchema()
    {
        const string missingResources = """{"$schema":"https://aka.ms/dsc/schemas/v3/bundled/config/document.json"}""";
        SchemaValidator.AssertInvalid(DocumentSchema, missingResources, "Missing required 'resources' property");

        const string invalidResourceType = """{"$schema":"https://aka.ms/dsc/schemas/v3/bundled/config/document.json","resources":[{"name":"bad","type":"not a valid type"}]}""";
        SchemaValidator.AssertInvalid(DocumentSchema, invalidResourceType, "Invalid resource type format");
    }
}