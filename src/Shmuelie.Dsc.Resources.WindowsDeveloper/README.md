# Shmuelie.Dsc.Resources.WindowsDeveloper

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and a source-generated `System.Text.Json` serializer context for the `Microsoft.Windows.Developer` WinGet Configuration / Dev Home resources.

## Resource Types

- `DeveloperModeResource` / `DeveloperModeProperties` (`Microsoft.Windows.Developer/DeveloperMode`)
- `EnableDarkModeResource` / `EnableDarkModeProperties` (`Microsoft.Windows.Developer/EnableDarkMode`)
- `ShowSecondsInClockResource` / `ShowSecondsInClockProperties` (`Microsoft.Windows.Developer/ShowSecondsInClock`)
- `WindowsExplorerResource` / `WindowsExplorerProperties` (`Microsoft.Windows.Developer/WindowsExplorer`)

## Example

```csharp
using System.Text.Json;
using Shmuelie.Dsc.Resources.WindowsDeveloper;

WindowsExplorerResource resource = new()
{
    Name = "explorer-settings",
    Properties = new WindowsExplorerProperties
    {
        FileExtensions = WindowsExplorerVisibility.Show,
        HiddenFiles = WindowsExplorerVisibility.Show,
        RestartExplorer = true
    }
};

string json = JsonSerializer.Serialize(resource, WindowsDeveloperResourcesJsonSerializerContext.Default.WindowsExplorerResource);
```
