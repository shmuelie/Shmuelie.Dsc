using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Debug;
using Shmuelie.Dsc.Resources.Dsc;
using Shmuelie.Dsc.Resources.OS;
using Shmuelie.Dsc.Resources.PackageManagement;
using Shmuelie.Dsc.Resources.Transitional;
using Shmuelie.Dsc.Resources.Windows;

namespace Shmuelie.Dsc.Resources;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for all built-in DSC 3.0 concrete-schema resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DscAssertionResource))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<DscAssertionResource>))]
[JsonSerializable(typeof(DscEchoResource))]
[JsonSerializable(typeof(DscEchoProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<DscEchoResource>))]
[JsonSerializable(typeof(OSInfoResource))]
[JsonSerializable(typeof(OSInfoProperties))]
[JsonSerializable(typeof(OSFamily))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<OSInfoResource>))]
[JsonSerializable(typeof(RebootPendingResource))]
[JsonSerializable(typeof(RebootPendingProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<RebootPendingResource>))]
[JsonSerializable(typeof(RegistryResource))]
[JsonSerializable(typeof(RegistryProperties))]
[JsonSerializable(typeof(RegistryWhatIfMetadata))]
[JsonSerializable(typeof(RegistryValueData))]
[JsonSerializable(typeof(RegistryNoneValueData))]
[JsonSerializable(typeof(RegistryStringValueData))]
[JsonSerializable(typeof(RegistryExpandStringValueData))]
[JsonSerializable(typeof(RegistryMultiStringValueData))]
[JsonSerializable(typeof(RegistryBinaryValueData))]
[JsonSerializable(typeof(RegistryDWordValueData))]
[JsonSerializable(typeof(RegistryQWordValueData))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<RegistryResource>))]
[JsonSerializable(typeof(ServiceResource))]
[JsonSerializable(typeof(ServiceProperties))]
[JsonSerializable(typeof(ServiceStatus))]
[JsonSerializable(typeof(ServiceStartType))]
[JsonSerializable(typeof(ServiceErrorControl))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<ServiceResource>))]
[JsonSerializable(typeof(FeatureOnDemandListResource))]
[JsonSerializable(typeof(FeatureOnDemandListProperties))]
[JsonSerializable(typeof(FeatureOnDemandCapability))]
[JsonSerializable(typeof(DismFeatureState))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<FeatureOnDemandListResource>))]
[JsonSerializable(typeof(OptionalFeatureListResource))]
[JsonSerializable(typeof(OptionalFeatureListProperties))]
[JsonSerializable(typeof(OptionalFeatureEntry))]
[JsonSerializable(typeof(OptionalFeatureRestartRequired))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<OptionalFeatureListResource>))]
[JsonSerializable(typeof(FirewallRuleListResource))]
[JsonSerializable(typeof(FirewallRuleListProperties))]
[JsonSerializable(typeof(FirewallRule))]
[JsonSerializable(typeof(FirewallRuleDirection))]
[JsonSerializable(typeof(FirewallRuleAction))]
[JsonSerializable(typeof(FirewallProfile))]
[JsonSerializable(typeof(FirewallInterfaceType))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<FirewallRuleListResource>))]
[JsonSerializable(typeof(AptPackageResource))]
[JsonSerializable(typeof(AptPackageProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<AptPackageResource>))]
[JsonSerializable(typeof(BrewPackageResource))]
[JsonSerializable(typeof(BrewPackageProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<BrewPackageResource>))]
[JsonSerializable(typeof(RunCommandOnSetResource))]
[JsonSerializable(typeof(RunCommandOnSetProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<RunCommandOnSetResource>))]
[JsonSerializable(typeof(PowerShellScriptResource))]
[JsonSerializable(typeof(PowerShellScriptProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PowerShellScriptResource>))]
[JsonSerializable(typeof(WindowsPowerShellScriptResource))]
[JsonSerializable(typeof(WindowsPowerShellScriptProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<WindowsPowerShellScriptResource>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(IReadOnlyList<byte>))]
public sealed partial class DscBuiltinResourcesJsonSerializerContext : JsonSerializerContext;