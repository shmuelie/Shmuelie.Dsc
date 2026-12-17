using System.Text.Json;
using Corvus.Text.Json.Validator;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources;
using Shmuelie.Dsc.Resources.Debug;
using Shmuelie.Dsc.Resources.Dsc;
using Shmuelie.Dsc.Resources.OS;
using Shmuelie.Dsc.Resources.PackageManagement;
using Shmuelie.Dsc.Resources.Transitional;
using Shmuelie.Dsc.Resources.Windows;

namespace Shmuelie.Dsc.SchemaConformance.Tests;

public sealed class BuiltinResourceSchemaConformanceTests
{
    private const string DocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    [Fact]
    public void AssertionPropertiesConformToDocumentSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("bundled/config/document.json");
        DscAssertionResource resource = new()
        {
            Name = "assertState",
            Properties = new DscConfigurationDocument
            {
                Schema = DocumentSchemaUri,
                Resources =
                [
                    DscConfigurationResource.FromResource(
                        new OSInfoResource
                        {
                            Name = "windows",
                            Properties = new OSInfoProperties { Family = OSFamily.Windows }
                        },
                        DscBuiltinResourcesJsonSerializerContext.Default.OSInfoResource)
                ]
            }
        };

        string json = JsonSerializer.Serialize(resource.Properties, DscJsonSerializerContext.Default.DscConfigurationDocument);
        SchemaValidator.AssertValid(schema, json, DscAssertionResource.ResourceType);
    }

    [Fact]
    public void EchoPropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.DSC.Debug.Echo.schema.json");
        DscEchoProperties properties = new()
        {
            Output = JsonDocument.Parse("""{"message":"hello","count":42}""").RootElement.Clone()
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.DscEchoProperties);
        SchemaValidator.AssertValid(schema, json, DscEchoResource.ResourceType);
        SchemaValidator.AssertInvalid(schema, """{"unknown":1}""", $"{DscEchoResource.ResourceType} invalid payload");
    }

    [Fact]
    public void OSInfoPropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.OSInfo.schema.json");
        OSInfoProperties properties = new()
        {
            Family = OSFamily.Windows,
            Version = "10.0.26100",
            Architecture = "x86_64",
            Edition = "Enterprise",
            Codename = "24H2",
            InDesiredState = true
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.OSInfoProperties);
        SchemaValidator.AssertValid(schema, json, OSInfoResource.ResourceType);
    }

    [Fact]
    public void RebootPendingPropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.Windows.RebootPending.schema.json");
        RebootPendingProperties properties = new()
        {
            RebootPending = true,
            Reasons = ["CBS"]
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.RebootPendingProperties);
        SchemaValidator.AssertValid(schema, json, RebootPendingResource.ResourceType);
    }

    [Fact]
    public void RegistryPropertiesAndAllValueDataVariantsConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.Windows.Registry.schema.json");

        RegistryValueData[] variants =
        [
            new RegistryNoneValueData(),
            new RegistryStringValueData("hello"),
            new RegistryExpandStringValueData("%SystemRoot%\\System32"),
            new RegistryMultiStringValueData(["alpha", "beta"]),
            new RegistryBinaryValueData([0x01, 0x02, 0xFF]),
            new RegistryDWordValueData(42u),
            new RegistryQWordValueData(12345678901234ul)
        ];

        foreach (RegistryValueData variant in variants)
        {
            RegistryProperties properties = new()
            {
                KeyPath = @"HKLM\SOFTWARE\Contoso",
                ValueName = "Sample",
                ValueData = variant,
                Exist = true,
                RegistryFilePath = @"C:\temp\offline.dat",
                ResourceMetadata = new RegistryWhatIfMetadata { WhatIf = ["Would set value"] }
            };

            string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.RegistryProperties);
            SchemaValidator.AssertValid(schema, json, $"{RegistryResource.ResourceType} ({variant.GetType().Name})");
        }

        SchemaValidator.AssertInvalid(schema, """{"valueName":"missingKeyPath"}""", $"{RegistryResource.ResourceType} missing required keyPath");
    }

    [Fact]
    public void ServicePropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.Windows.Service.schema.json");
        ServiceProperties properties = new()
        {
            Name = "w32time",
            Status = ServiceStatus.Running,
            StartType = ServiceStartType.Automatic,
            ErrorControl = ServiceErrorControl.Normal,
            DisplayName = "Windows Time",
            Exist = true
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.ServiceProperties);
        SchemaValidator.AssertValid(schema, json, ServiceResource.ResourceType);
    }

    [Fact]
    public void FeatureOnDemandListPropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.Windows.FeatureOnDemandList.schema.json");
        FeatureOnDemandListProperties properties = new()
        {
            Capabilities =
            [
                new FeatureOnDemandCapability
                {
                    Identity = "OpenSSH.Client~~~~0.0.1.0",
                    State = DismFeatureState.Installed
                }
            ]
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.FeatureOnDemandListProperties);
        SchemaValidator.AssertValid(schema, json, FeatureOnDemandListResource.ResourceType);
    }

    [Fact]
    public void OptionalFeatureListPropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.Windows.OptionalFeatureList.schema.json");
        OptionalFeatureListProperties properties = new()
        {
            Features =
            [
                new OptionalFeatureEntry
                {
                    FeatureName = "Microsoft-Hyper-V",
                    State = DismFeatureState.InstallPending,
                    RestartRequired = OptionalFeatureRestartRequired.Possible
                }
            ]
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.OptionalFeatureListProperties);
        SchemaValidator.AssertValid(schema, json, OptionalFeatureListResource.ResourceType);
    }

    [Fact]
    public void FirewallRuleListPropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.Windows.FirewallRuleList.schema.json");
        FirewallRuleListProperties properties = new()
        {
            Rules =
            [
                new FirewallRule
                {
                    Name = "Allow-Https",
                    Description = "Allow HTTPS traffic",
                    Direction = FirewallRuleDirection.Inbound,
                    Action = FirewallRuleAction.Allow,
                    Profiles = [FirewallProfile.Domain, FirewallProfile.Private],
                    InterfaceTypes = [FirewallInterfaceType.Lan, FirewallInterfaceType.Wireless],
                    Enabled = true,
                    Protocol = 6,
                    LocalPorts = "443",
                    RemoteAddresses = "10.0.0.0/8"
                }
            ]
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.FirewallRuleListProperties);
        SchemaValidator.AssertValid(schema, json, FirewallRuleListResource.ResourceType);
    }

    [Fact]
    public void AptPackagePropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/DSC.PackageManagement.Apt.schema.json");
        AptPackageProperties properties = new()
        {
            PackageName = "git",
            Version = "2.43.0",
            Exist = true
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.AptPackageProperties);
        SchemaValidator.AssertValid(schema, json, AptPackageResource.ResourceType);
    }

    [Fact]
    public void BrewPackagePropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/DSC.PackageManagement.Brew.schema.json");
        BrewPackageProperties properties = new()
        {
            PackageName = "jq",
            Version = "1.7.1",
            Exist = true
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.BrewPackageProperties);
        SchemaValidator.AssertValid(schema, json, BrewPackageResource.ResourceType);
    }

    [Fact]
    public void RunCommandOnSetPropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.DSC.Transitional.RunCommandOnSet.schema.json");
        RunCommandOnSetProperties properties = new()
        {
            Executable = "whoami",
            Arguments = ["/upn"],
            ExitCode = 0
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.RunCommandOnSetProperties);
        SchemaValidator.AssertValid(schema, json, RunCommandOnSetResource.ResourceType);
    }

    [Fact]
    public void PowerShellScriptPropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.DSC.Transitional.PowerShellScript.schema.json");
        PowerShellScriptProperties properties = new()
        {
            GetScript = "'ok'",
            TestScript = "$true",
            SetScript = "Write-Output 'done'"
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.PowerShellScriptProperties);
        SchemaValidator.AssertValid(schema, json, PowerShellScriptResource.ResourceType);
    }

    [Fact]
    public void WindowsPowerShellScriptPropertiesConformToOfficialSchema()
    {
        JsonSchema schema = SchemaValidator.LoadSchema("resources/Microsoft.DSC.Transitional.WindowsPowerShellScript.schema.json");
        WindowsPowerShellScriptProperties properties = new()
        {
            GetScript = "'ok'",
            TestScript = "$true",
            SetScript = "Write-Output 'done'"
        };

        string json = JsonSerializer.Serialize(properties, DscBuiltinResourcesJsonSerializerContext.Default.WindowsPowerShellScriptProperties);
        SchemaValidator.AssertValid(schema, json, WindowsPowerShellScriptResource.ResourceType);
    }
}