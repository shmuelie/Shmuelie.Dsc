# Shmuelie.Dsc.Tools.Copilot (`shmuelie-dsc-copilot`)

.NET 11 cross-platform DSC v3 tool hosting the `Shmuelie.Dsc.Copilot/*` resources over both CLI (`get`/`test`/`set`/`delete`/`export`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Copilot
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-copilot-{win-x64,win-arm64}.zip` or `{linux-x64,linux-arm64,osx-arm64}.tar.gz`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
shmuelie-dsc-copilot manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Copilot/CopilotPlugin` (`copilot-plugin`)
- `Shmuelie.Dsc.Copilot/CopilotMarketplace` (`copilot-marketplace`)
- `Shmuelie.Dsc.Copilot/CopilotConfig` (`copilot-config`)
