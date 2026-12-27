# Shmuelie.Dsc.Resources.PSResourceGet

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and
`System.Text.Json` serializer context (`PSResourceGetResourcesJsonSerializerContext`)
for `Microsoft.PowerShell.PSResourceGet/PSResourceList`.

## Installation

```powershell
dotnet add package Shmuelie.Dsc.Resources.PSResourceGet
```

## Included types

- `PSResourceListResource` (`Microsoft.PowerShell.PSResourceGet/PSResourceList`)
- `PSResourceListProperties`, `PSResourceEntry`, `PSResourceScope`
- `PSResourceGetResourcesJsonSerializerContext`

## Usage

```csharp
using System.Text.Json;
using Shmuelie.Dsc.Resources.PSResourceGet;

PSResourceListResource modules = new()
{
    Name = "PowerShellModules",
    Properties = new PSResourceListProperties
    {
        RepositoryName = "PSGallery",
        TrustedRepository = true,
        Resources =
        [
            new PSResourceEntry
            {
                Name = "Pester",
                Scope = PSResourceScope.CurrentUser
            }
        ]
    }
};

string json = JsonSerializer.Serialize(
    modules,
    PSResourceGetResourcesJsonSerializerContext.Default.PSResourceListResource);
```
