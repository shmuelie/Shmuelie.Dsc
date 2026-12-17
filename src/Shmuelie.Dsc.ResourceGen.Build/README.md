# Shmuelie.Dsc.ResourceGen.Build

MSBuild task and build targets package (`DevelopmentDependency=true`) that runs `Shmuelie.Dsc.ResourceGen` before `CoreCompile` and adds emitted `.g.cs` files directly to `@(Compile)` and `@(FileWrites)`.

Because Roslyn source generators cannot observe types produced by other source generators, emitting resource types during the MSBuild phase allows `System.Text.Json`'s source generator (`JsonSerializerContext`) to consume generated DSC resource records cleanly with `JsonSerializerIsReflectionEnabledByDefault=false` and `PublishAot=true`.

## Usage

```xml
<ItemGroup>
  <PackageReference Include="Shmuelie.Dsc.Json" Version="0.1.0-alpha.1" />
  <PackageReference Include="Shmuelie.Dsc.ResourceGen.Build" Version="0.1.0-alpha.1" PrivateAssets="all" />
</ItemGroup>

<PropertyGroup>
  <DscResourceGenRootNamespace>MyApp.Dsc</DscResourceGenRootNamespace>
  <DscResourceGenContextName>MyGeneratedResourcesContext</DscResourceGenContextName>
</PropertyGroup>

<ItemGroup>
  <DscResourceSchema Include="schemas\widget.schema.json" ResourceType="Contoso.Example/Widget" />
  <DscResourceManifest Include="schemas\osinfo.dsc.resource.json" />
</ItemGroup>
```

## Supported Properties & Item Metadata

- `DscResourceGenRootNamespace` (defaults to `$(RootNamespace)`)
- `DscResourceGenContextName` (optional generated `JsonSerializerContext` class name)
- `DscResourceGenMetadataType` (default: `DscMetadata`)
- `DscResourceGenLayout` (`per-type` or `per-resource`, default: `per-type`)
- `DscResourceGenFriendAssembly` (`true` / `false`, default: `false`)
- `DscResourceGenOutputDir` (default: `$(IntermediateOutputPath)DscResourceGen\`)
- `@(DscResourceSchema)` metadata: `ResourceType` (required), optional `Namespace`, `ClassName`, `MetadataType`
- `@(DscResourceManifest)`: batch `manifest.json`, `*.dsc.resource.json`, or `*.dsc.manifests.json`
