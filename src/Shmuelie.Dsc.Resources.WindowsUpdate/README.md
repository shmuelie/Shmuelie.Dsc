# Shmuelie.Dsc.Resources.WindowsUpdate

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and a source-generated `System.Text.Json` serializer context for the official `Microsoft.Windows/UpdateList` resource.

## Resource Types

- `UpdateListResource` / `UpdateListProperties` / `WindowsUpdateEntry` (`Microsoft.Windows/UpdateList`)
- Enums: `WindowsUpdateSeverity`, `WindowsUpdateType`, `WindowsUpdateInstallationBehavior`

## Example

```csharp
using System.Text.Json;
using Shmuelie.Dsc.Resources.WindowsUpdate;

UpdateListResource resource = new()
{
    Name = "critical-updates",
    Properties = new UpdateListProperties
    {
        Updates =
        [
            new WindowsUpdateEntry
            {
                IsInstalled = false,
                MsrcSeverity = WindowsUpdateSeverity.Critical,
                UpdateType = WindowsUpdateType.Software
            }
        ]
    }
};

string json = JsonSerializer.Serialize(resource, WindowsUpdateResourcesJsonSerializerContext.Default.UpdateListResource);
```
