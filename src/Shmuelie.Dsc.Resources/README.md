# Shmuelie.Dsc.Resources

Strongly-typed .NET 10 & .NET 11 resource models and a `System.Text.Json` source-generated
serializer context (`DscBuiltinResourcesJsonSerializerContext`) for the 14
concrete-schema DSC 3.0 built-in resources. All types are trim-safe,
NativeAOT-compatible (`IsAotCompatible=true`), and implement structural
`IEquatable<T>` and `GetHashCode()`.

## Installation

```powershell
dotnet add package Shmuelie.Dsc.Resources
```

## Included resources

| DSC Resource Type | Model Types |
| --- | --- |
| `Microsoft.DSC/Assertion` | `DscAssertionResource` |
| `Microsoft.DSC.Debug/Echo` | `DscEchoResource`, `DscEchoProperties` |
| `Microsoft/OSInfo` | `OSInfoResource`, `OSInfoProperties`, `OSFamily` |
| `Microsoft.Windows/RebootPending` | `RebootPendingResource`, `RebootPendingProperties` |
| `Microsoft.Windows/Registry` | `RegistryResource`, `RegistryProperties`, `RegistryValueData` (`None`, `String`, `ExpandString`, `MultiString`, `Binary`, `DWord`, `QWord`), `RegistryWhatIfMetadata` |
| `Microsoft.Windows/Service` | `ServiceResource`, `ServiceProperties`, `ServiceStatus`, `ServiceStartType`, `ServiceErrorControl` |
| `Microsoft.Windows/FeatureOnDemandList` | `FeatureOnDemandListResource`, `FeatureOnDemandListProperties`, `FeatureOnDemandCapability`, `DismFeatureState` |
| `Microsoft.Windows/OptionalFeatureList` | `OptionalFeatureListResource`, `OptionalFeatureListProperties`, `OptionalFeatureEntry`, `OptionalFeatureRestartRequired` |
| `Microsoft.Windows/FirewallRuleList` | `FirewallRuleListResource`, `FirewallRuleListProperties`, `FirewallRule`, `FirewallRuleDirection`, `FirewallRuleAction`, `FirewallProfile`, `FirewallInterfaceType` |
| `DSC.PackageManagement/Apt` | `AptPackageResource`, `AptPackageProperties` |
| `DSC.PackageManagement/Brew` | `BrewPackageResource`, `BrewPackageProperties` |
| `Microsoft.DSC.Transitional/RunCommandOnSet` | `RunCommandOnSetResource`, `RunCommandOnSetProperties` |
| `Microsoft.DSC.Transitional/PowerShellScript` | `PowerShellScriptResource`, `PowerShellScriptProperties` |
| `Microsoft.DSC.Transitional/WindowsPowerShellScript` | `WindowsPowerShellScriptResource`, `WindowsPowerShellScriptProperties` |

`Microsoft.DSC/Group` (`DscGroupResource`) and `Microsoft.DSC/Include`
(`DscIncludeResource`) live in `Shmuelie.Dsc.Json`.

## Usage

```csharp
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources;
using Shmuelie.Dsc.Resources.Windows;

JsonSerializerOptions options = new()
{
    TypeInfoResolver = JsonTypeInfoResolver.Combine(
        DscBuiltinResourcesJsonSerializerContext.Default,
        DscJsonSerializerContext.Default)
};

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

string json = JsonSerializer.Serialize(
    registry,
    DscBuiltinResourcesJsonSerializerContext.Default.RegistryResource);
```
