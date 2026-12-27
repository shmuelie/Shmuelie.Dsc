# Shmuelie.Dsc.Resources.Git

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and
`System.Text.Json` serializer context (`GitResourcesJsonSerializerContext`)
for `Microsoft.Git/Clone`.

## Installation

```powershell
dotnet add package Shmuelie.Dsc.Resources.Git
```

## Included types

- `GitCloneResource` (`Microsoft.Git/Clone`)
- `GitCloneProperties`
- `GitResourcesJsonSerializerContext`

## Usage

```csharp
using System.Text.Json;
using Shmuelie.Dsc.Resources.Git;

GitCloneResource repo = new()
{
    Name = "CloneRepo",
    Properties = new GitCloneProperties
    {
        Url = "https://github.com/example/repo.git",
        Path = @"C:\src\repo",
        Branch = "main",
        Depth = 1
    }
};

string json = JsonSerializer.Serialize(
    repo,
    GitResourcesJsonSerializerContext.Default.GitCloneResource);
```
