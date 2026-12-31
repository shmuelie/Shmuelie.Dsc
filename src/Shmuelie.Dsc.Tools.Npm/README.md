# Shmuelie.Dsc.Tools.Npm (`shmuelie-dsc-npm`)

.NET 11 cross-platform DSC v3 tool hosting the `Shmuelie.Dsc.Npm/*` resources over both CLI (`get`/`test`/`set`/`delete`/`export`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Npm
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-npm-{win-x64,win-arm64}.zip` or `{linux-x64,linux-arm64,osx-arm64}.tar.gz`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
shmuelie-dsc-npm manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Npm/NpmUserConfig` (`npm-user-config`)
- `Shmuelie.Dsc.Npm/NpmPackage` (`npm-package`)
- `Shmuelie.Dsc.Npm/NpmPackageList` (`npm-package-list`)
