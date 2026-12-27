# Shmuelie.Dsc.Resources.FileSystem

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and a source-generated `System.Text.Json` serializer context for the official `Microsoft.Filesystem.File/Content` resource.

## Resource Types

- `FileContentResource` / `FileContentProperties` (`Microsoft.Filesystem.File/Content`)

## Example

```csharp
using System.Text.Json;
using Shmuelie.Dsc.Resources.FileSystem;

FileContentResource resource = new()
{
    Name = "app-settings",
    Properties = new FileContentProperties
    {
        Path = @"C:\ProgramData\Contoso\settings.json",
        Content = "{\"enabled\":true}",
        Exist = true
    }
};

string json = JsonSerializer.Serialize(resource, FileSystemResourcesJsonSerializerContext.Default.FileContentResource);
```
