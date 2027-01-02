# Shmuelie.Dsc.Resources.Shmuelie.VisualStudio

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and a source-generated `System.Text.Json` serializer context for the `Shmuelie.Dsc.VisualStudio` resources hosted by `Shmuelie.Dsc.Tools.VisualStudio` (`shmuelie-dsc-vs`).

## Resource Types

- `VsSettingsResource` / `VsSettingsProperties` (`Shmuelie.Dsc.VisualStudio/VsSettings`)
- `VsExtensionResource` / `VsExtensionProperties` (`Shmuelie.Dsc.VisualStudio/VsExtension`)
- `VsComponentsResource` / `VsComponentsProperties` (`Shmuelie.Dsc.VisualStudio/VsComponents`)
- `VsInstanceResource` / `VsInstanceProperties` (`Shmuelie.Dsc.VisualStudio/VsInstance`)

## Visual Studio Instance Installation

`VsInstanceProperties` identifies an instance by required `productId` and exact `channelId`. Optional `installPath` targets a side-by-side installation. Set `_exist` to `false` to uninstall; it defaults to `true`.

`channelUri` selects a custom channel, and `installChannelUri` defaults to it when omitted. `vsConfigFile` supplies an initial `.vsconfig` file. `includeRecommended` defaults to `true`, and `timeoutSeconds` defaults to `3600` (minimum `1`).

Detected `instanceId`, `installationPath`, `installationVersion`, and `_restartRequired` are read-only. The generated schema rejects unknown properties.
