using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Debug;
using Shmuelie.Dsc.Resources.Dsc;
using Shmuelie.Dsc.Resources.OS;
using Shmuelie.Dsc.Resources.PackageManagement;
using Shmuelie.Dsc.Resources.Transitional;
using Shmuelie.Dsc.Resources.Windows;

namespace Shmuelie.Dsc.Resources.Tests;

public sealed class BuiltinResourcesTests
{
    private const string DocumentSchema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            DscBuiltinResourcesJsonSerializerContext.Default,
            DscJsonSerializerContext.Default)
    };

    [Fact]
    public void ConstructorsPopulateExpectedResourceTypesAndRequireTypeOnDeserialize()
    {
        Assert.Equal(DscAssertionResource.ResourceType, new DscAssertionResource { Name = "a" }.Type);
        Assert.Equal(DscEchoResource.ResourceType, new DscEchoResource { Name = "e" }.Type);
        Assert.Equal(OSInfoResource.ResourceType, new OSInfoResource { Name = "o" }.Type);
        Assert.Equal(RebootPendingResource.ResourceType, new RebootPendingResource { Name = "r" }.Type);
        Assert.Equal(RegistryResource.ResourceType, new RegistryResource { Name = "reg" }.Type);
        Assert.Equal(ServiceResource.ResourceType, new ServiceResource { Name = "svc" }.Type);
        Assert.Equal(FeatureOnDemandListResource.ResourceType, new FeatureOnDemandListResource { Name = "fod" }.Type);
        Assert.Equal(OptionalFeatureListResource.ResourceType, new OptionalFeatureListResource { Name = "opt" }.Type);
        Assert.Equal(FirewallRuleListResource.ResourceType, new FirewallRuleListResource { Name = "fw" }.Type);
        Assert.Equal(AptPackageResource.ResourceType, new AptPackageResource { Name = "apt" }.Type);
        Assert.Equal(BrewPackageResource.ResourceType, new BrewPackageResource { Name = "brew" }.Type);
        Assert.Equal(RunCommandOnSetResource.ResourceType, new RunCommandOnSetResource { Name = "cmd" }.Type);
        Assert.Equal(PowerShellScriptResource.ResourceType, new PowerShellScriptResource { Name = "ps" }.Type);
        Assert.Equal(WindowsPowerShellScriptResource.ResourceType, new WindowsPowerShellScriptResource { Name = "wps" }.Type);

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize("""{"name":"missingType"}""", DscBuiltinResourcesJsonSerializerContext.Default.ServiceResource));
    }

    [Fact]
    public void AssertionAndEchoResourcesRoundTrip()
    {
        DscEchoResource echo = new()
        {
            Name = "echoValue",
            Properties = new DscEchoProperties
            {
                Output = JsonDocument.Parse("""{"count":42,"items":["a","b"]}""").RootElement.Clone()
            }
        };

        string echoJson = JsonSerializer.Serialize(echo, CombinedOptions);
        DscEchoResource? parsedEcho = JsonSerializer.Deserialize(echoJson, DscBuiltinResourcesJsonSerializerContext.Default.DscEchoResource);
        Assert.NotNull(parsedEcho);
        Assert.Equal(echo, parsedEcho);
        Assert.Equal(42, parsedEcho.Properties!.Output.GetProperty("count").GetInt32());

        DscAssertionResource assertion = new()
        {
            Name = "assertOs",
            Properties = new DscConfigurationDocument
            {
                Schema = DocumentSchema,
                Resources =
                [
                    DscConfigurationResource.FromResource(echo, DscBuiltinResourcesJsonSerializerContext.Default.DscEchoResource)
                ]
            }
        };

        string assertionJson = JsonSerializer.Serialize(assertion, CombinedOptions);
        DscAssertionResource? parsedAssertion = JsonSerializer.Deserialize(
            assertionJson,
            DscBuiltinResourcesJsonSerializerContext.Default.DscAssertionResource);
        Assert.NotNull(parsedAssertion);
        Assert.Equal(assertion, parsedAssertion);
    }

    [Fact]
    public void OSInfoAndRebootPendingResourcesRoundTrip()
    {
        OSInfoResource osInfo = new()
        {
            Name = "os",
            Properties = new OSInfoProperties
            {
                Family = OSFamily.Windows,
                Version = "10.0.26100",
                Architecture = "x86_64",
                Edition = "Enterprise",
                Codename = "24H2",
                InDesiredState = true
            }
        };

        string osJson = JsonSerializer.Serialize(osInfo, CombinedOptions);
        OSInfoResource? parsedOs = JsonSerializer.Deserialize(osJson, DscBuiltinResourcesJsonSerializerContext.Default.OSInfoResource);
        Assert.Equal(osInfo, parsedOs);
        Assert.Contains("\"family\":\"Windows\"", osJson, StringComparison.Ordinal);

        RebootPendingResource reboot = new()
        {
            Name = "reboot",
            Properties = new RebootPendingProperties
            {
                RebootPending = true,
                Reasons = ["CBS"]
            }
        };

        string rebootJson = JsonSerializer.Serialize(reboot, CombinedOptions);
        RebootPendingResource? parsedReboot = JsonSerializer.Deserialize(
            rebootJson,
            DscBuiltinResourcesJsonSerializerContext.Default.RebootPendingResource);
        Assert.Equal(reboot, parsedReboot);
    }

    [Fact]
    public void WindowsServiceFeatureAndFirewallResourcesRoundTrip()
    {
        ServiceResource service = new()
        {
            Name = "w32time",
            Properties = new ServiceProperties
            {
                Name = "w32time",
                Status = ServiceStatus.Running,
                StartType = ServiceStartType.Automatic,
                ErrorControl = ServiceErrorControl.Normal,
                DisplayName = "Windows Time",
                Exist = true
            }
        };

        string serviceJson = JsonSerializer.Serialize(service, CombinedOptions);
        Assert.Equal(service, JsonSerializer.Deserialize(serviceJson, DscBuiltinResourcesJsonSerializerContext.Default.ServiceResource));

        FeatureOnDemandListResource fod = new()
        {
            Name = "fods",
            Properties = new FeatureOnDemandListProperties
            {
                Capabilities =
                [
                    new FeatureOnDemandCapability
                    {
                        Identity = "OpenSSH.Client~~~~0.0.1.0",
                        State = DismFeatureState.Installed
                    }
                ]
            }
        };

        string fodJson = JsonSerializer.Serialize(fod, CombinedOptions);
        Assert.Equal(fod, JsonSerializer.Deserialize(fodJson, DscBuiltinResourcesJsonSerializerContext.Default.FeatureOnDemandListResource));

        OptionalFeatureListResource optional = new()
        {
            Name = "optional",
            Properties = new OptionalFeatureListProperties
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
            }
        };

        string optionalJson = JsonSerializer.Serialize(optional, CombinedOptions);
        Assert.Equal(optional, JsonSerializer.Deserialize(optionalJson, DscBuiltinResourcesJsonSerializerContext.Default.OptionalFeatureListResource));

        FirewallRuleListResource firewall = new()
        {
            Name = "rules",
            Properties = new FirewallRuleListProperties
            {
                Rules =
                [
                    new FirewallRule
                    {
                        Name = "Allow-Https",
                        Description = "Allow HTTPS",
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
            }
        };

        string firewallJson = JsonSerializer.Serialize(firewall, CombinedOptions);
        Assert.Equal(firewall, JsonSerializer.Deserialize(firewallJson, DscBuiltinResourcesJsonSerializerContext.Default.FirewallRuleListResource));
    }

    [Fact]
    public void PackageManagementAndTransitionalResourcesRoundTrip()
    {
        AptPackageResource apt = new()
        {
            Name = "git",
            Properties = new AptPackageProperties { PackageName = "git", Version = "2.43.0", Exist = true }
        };
        Assert.Equal(apt, JsonSerializer.Deserialize(JsonSerializer.Serialize(apt, CombinedOptions), DscBuiltinResourcesJsonSerializerContext.Default.AptPackageResource));

        BrewPackageResource brew = new()
        {
            Name = "jq",
            Properties = new BrewPackageProperties { PackageName = "jq", Version = "1.7.1", Exist = true }
        };
        Assert.Equal(brew, JsonSerializer.Deserialize(JsonSerializer.Serialize(brew, CombinedOptions), DscBuiltinResourcesJsonSerializerContext.Default.BrewPackageResource));

        RunCommandOnSetResource runCmd = new()
        {
            Name = "runCmd",
            Properties = new RunCommandOnSetProperties
            {
                Executable = "whoami",
                Arguments = ["/upn"],
                ExitCode = 0
            }
        };
        Assert.Equal(runCmd, JsonSerializer.Deserialize(JsonSerializer.Serialize(runCmd, CombinedOptions), DscBuiltinResourcesJsonSerializerContext.Default.RunCommandOnSetResource));

        PowerShellScriptResource ps = new()
        {
            Name = "ps",
            Properties = new PowerShellScriptProperties
            {
                GetScript = "'ok'",
                TestScript = "$true",
                SetScript = "Write-Output 'done'"
            }
        };
        Assert.Equal(ps, JsonSerializer.Deserialize(JsonSerializer.Serialize(ps, CombinedOptions), DscBuiltinResourcesJsonSerializerContext.Default.PowerShellScriptResource));

        WindowsPowerShellScriptResource wps = new()
        {
            Name = "wps",
            Properties = new WindowsPowerShellScriptProperties
            {
                GetScript = "'ok'",
                TestScript = "$true",
                SetScript = "Write-Output 'done'"
            }
        };
        Assert.Equal(wps, JsonSerializer.Deserialize(JsonSerializer.Serialize(wps, CombinedOptions), DscBuiltinResourcesJsonSerializerContext.Default.WindowsPowerShellScriptResource));
    }
}