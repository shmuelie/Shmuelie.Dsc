# Shmuelie.Dsc.Tools.VisualStudio (`shmuelie-dsc-vs`)

.NET 11 Windows DSC v3 tool hosting the `Shmuelie.Dsc.VisualStudio/*` resources over both CLI (`get`/`test`/`set`/`delete`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.VisualStudio
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-vs-win-x64.zip` / `win-arm64.zip`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
shmuelie-dsc-vs manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.VisualStudio/VsSettings` (`vs-settings`)
- `Shmuelie.Dsc.VisualStudio/VsExtension` (`vs-extension`)
- `Shmuelie.Dsc.VisualStudio/VsComponents` (`vs-components`)
