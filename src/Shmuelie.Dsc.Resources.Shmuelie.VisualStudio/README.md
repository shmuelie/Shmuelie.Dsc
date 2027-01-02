# Shmuelie.Dsc.Resources.Shmuelie.VisualStudio

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and a source-generated `System.Text.Json` serializer context for the `Shmuelie.Dsc.VisualStudio` resources hosted by `Shmuelie.Dsc.Tools.VisualStudio` (`shmuelie-dsc-vs`).

## Resource Types

- `VsSettingsResource` / `VsSettingsProperties` (`Shmuelie.Dsc.VisualStudio/VsSettings`)
- `VsExtensionResource` / `VsExtensionProperties` (`Shmuelie.Dsc.VisualStudio/VsExtension`)
- `VsExtensionListResource` / `VsExtensionListProperties` / `VsExtensionListEntry` (`Shmuelie.Dsc.VisualStudio/VsExtensionList`)
- `VsComponentsResource` / `VsComponentsProperties` (`Shmuelie.Dsc.VisualStudio/VsComponents`)
- `VsInstanceResource` / `VsInstanceProperties` (`Shmuelie.Dsc.VisualStudio/VsInstance`)

## Visual Studio Instance Installation

`VsInstanceProperties` identifies an instance by required `productId` and exact `channelId`. Optional `installPath` targets a side-by-side installation. Set `_exist` to `false` to uninstall; it defaults to `true`.

`channelUri` selects a custom channel, and `installChannelUri` defaults to it when omitted. `vsConfigFile` supplies an initial `.vsconfig` file. `includeRecommended` defaults to `true`, and `timeoutSeconds` defaults to `3600` (minimum `1`).

Detected `instanceId`, `installationPath`, `installationVersion`, and `_restartRequired` are read-only. The generated schema rejects unknown properties.

## Extension Targeting and Lists

`VsExtensionProperties.ExtensionId` remains required. Optional `allInstances` defaults to `false`, preserving single-best-instance targeting. When `true`, `_exist: true` requires installation in every matching instance; `_exist: false` requires absence from every instance. Read-only `installedInstances` reports the installed instance IDs.

`VsExtensionListProperties` accepts a standard `.vsext` JSON manifest through `vsextPath`, an inline `extensions` array, or both. Each inline `VsExtensionListEntry` requires `vsixId` and optionally specifies `marketplaceName` or `vsixPath` (a local file or download URL). Merged identities are deduplicated case-insensitively; inline entries override matching manifest entries. The merged list must not be empty.

Both resources accept optional `productId` and `channelId` selectors. The channel may be an exact ID or a major-version prefix such as `"18"`. Extension lists default `allInstances` to `true`, converging matching Release and Canary/Insiders instances together; `_exist` defaults to `true`.

List diagnostics `targetInstanceIds`, `missingExtensions`, and `installedCount` are read-only. `installedCount` counts installed instance-extension pairs. `missingExtensions` lists identities missing from at least one target, or still present anywhere when `_exist: false`. With no matching targets, installation is noncompliant and removal is compliant. Generated schemas reject unknown properties.
