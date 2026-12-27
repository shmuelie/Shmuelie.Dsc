# Shmuelie.Dsc.Resources.WinGet

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and
`System.Text.Json` serializer context (`WinGetResourcesJsonSerializerContext`)
for `Microsoft.WinGet/Package` and `DscWinGetMetadata`.

## Installation

```powershell
dotnet add package Shmuelie.Dsc.Resources.WinGet
```

## Included types

- `WinGetPackageResource` (`Microsoft.WinGet/Package`)
- `WinGetPackageProperties`, `WinGetInstallMode`, `WinGetMatchOption`
- `DscWinGetMetadata` (`metadata.winget.securityContext`)
- `WinGetResourcesJsonSerializerContext`

## Usage

```csharp
using System.Text.Json;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.WinGet;

DscMetadata metadata = new();
metadata.SetProperty(
    "winget",
    new DscWinGetMetadata { SecurityContext = DscSecurityContextKind.Elevated },
    WinGetResourcesJsonSerializerContext.Default.DscWinGetMetadata);

WinGetPackageResource package = new()
{
    Name = "PowerShell",
    Metadata = metadata,
    Properties = new WinGetPackageProperties
    {
        Id = "Microsoft.PowerShell",
        Source = "winget",
        AcceptAgreements = true
    }
};

string json = JsonSerializer.Serialize(
    package,
    WinGetResourcesJsonSerializerContext.Default.WinGetPackageResource);
```
