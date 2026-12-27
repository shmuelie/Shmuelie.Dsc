# Shmuelie.Dsc.Resources.Appx

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and
`System.Text.Json` serializer context (`AppxResourcesJsonSerializerContext`)
for `Microsoft.Appx/Package`.

## Installation

```powershell
dotnet add package Shmuelie.Dsc.Resources.Appx
```

## Included types

- `AppxPackageResource` (`Microsoft.Appx/Package`)
- `AppxPackageProperties`
- `AppxResourcesJsonSerializerContext`

## Usage

```csharp
using System.Text.Json;
using Shmuelie.Dsc.Resources.Appx;

AppxPackageResource appx = new()
{
    Name = "AppPackage",
    Properties = new AppxPackageProperties
    {
        PackageFamilyName = "Contoso.App_8wekyb3d8bbwe",
        Path = @"C:\packages\Contoso.msix",
        ForceApplicationShutdown = true
    }
};

string json = JsonSerializer.Serialize(
    appx,
    AppxResourcesJsonSerializerContext.Default.AppxPackageResource);
```
