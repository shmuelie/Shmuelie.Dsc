---
title: Getting Started
description: Install Shmuelie.Dsc packages, build .dsc.json and .dsc.yaml configuration documents, and invoke Microsoft DSC v3 from .NET 10 or .NET 11.
---

# Getting Started

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) (libraries also target [.NET 10](https://dotnet.microsoft.com/download/dotnet/10.0))
- Optional: [Microsoft DSC v3 CLI (`dsc`)](https://github.com/PowerShell/DSC) if invoking `Shmuelie.Dsc.Cli` against a live host or running `dsc-resourcegen --from-dsc`.

## Installing Packages

Install `Shmuelie.Dsc.Json` along with any built-in or provider resource packages you need:

```powershell
dotnet add package Shmuelie.Dsc.Json
dotnet add package Shmuelie.Dsc.Yaml
dotnet add package Shmuelie.Dsc.Resources
dotnet add package Shmuelie.Dsc.Resources.WinGet
```

## Building a Configuration Document

Use `DscConfigurationDocumentBuilder` to compose typed resources and `dependsOn` references cleanly:

```csharp
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources;
using Shmuelie.Dsc.Resources.Windows;
using Shmuelie.Dsc.Resources.WinGet;
using Shmuelie.Dsc.Yaml;

DscConfigurationDocument document = new DscConfigurationDocumentBuilder()
    .AddResource(
        new RegistryResource
        {
            Name = "longPaths",
            Properties = new RegistryProperties
            {
                KeyPath = @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem",
                ValueName = "LongPathsEnabled",
                ValueData = new RegistryDWordValueData(1)
            }
        },
        DscBuiltinResourcesJsonSerializerContext.Default.RegistryResource,
        out DscResourceReference longPathsRef)
    .AddResource(
        new WinGetPackageResource
        {
            Name = "pwsh",
            Properties = new WinGetPackageProperties
            {
                Id = "Microsoft.PowerShell",
                Source = "winget"
            }
        },
        WinGetResourcesJsonSerializerContext.Default.WinGetPackageResource,
        r => r.DependsOn(longPathsRef))
    .Build();

string yaml = DscYamlSerializer.SerializeDocument(document);
```

## Invoking the `dsc` CLI

`Shmuelie.Dsc.Cli` wraps `dsc config` and `dsc resource` commands asynchronously with strongly-typed responses and injectable process execution (`IDscProcessRunner`):

```csharp
using Shmuelie.Dsc.Cli;
using Shmuelie.Dsc.Json;

DscCliClient client = new(new DscCliOptions { TraceLevel = DscTraceLevel.Warn });
DscCliResult<DscConfigurationTestResult> result = await client.ConfigTestAsync(document);
```

## Hosting a .NET DSC Resource over JSON-RPC

`Shmuelie.Dsc.JsonRpc.Server` lets you implement `IDscResourceRpcHandler` and serve DSC v3 newline-delimited JSON-RPC 2.0 over stdio or any `Stream`/`TextReader`/`TextWriter` pair without reflection. Pair with `Shmuelie.Dsc.JsonRpc.Client` to test handlers in-process over anonymous pipes.
