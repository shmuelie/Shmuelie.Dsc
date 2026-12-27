# Shmuelie.Dsc.Resources.VisualStudio

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and
`System.Text.Json` serializer context (`VisualStudioResourcesJsonSerializerContext`)
for `Microsoft.VisualStudio.DSC/VSComponents`.

## Installation

```powershell
dotnet add package Shmuelie.Dsc.Resources.VisualStudio
```

## Included types

- `VSComponentsResource` (`Microsoft.VisualStudio.DSC/VSComponents`)
- `VSComponentsProperties`
- `VisualStudioResourcesJsonSerializerContext`

## Usage

```csharp
using System.Text.Json;
using Shmuelie.Dsc.Resources.VisualStudio;

VSComponentsResource vs = new()
{
    Name = "VisualStudio",
    Properties = new VSComponentsProperties
    {
        ProductId = "Microsoft.VisualStudio.Product.Community",
        ChannelId = "VisualStudio.17.Release",
        Components = ["Microsoft.VisualStudio.Workload.ManagedDesktop"],
        IncludeRecommended = true
    }
};

string json = JsonSerializer.Serialize(
    vs,
    VisualStudioResourcesJsonSerializerContext.Default.VSComponentsResource);
```
