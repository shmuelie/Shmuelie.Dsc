# Shmuelie.Dsc.Tools.Python (`shmuelie-dsc-python`)

.NET 11 cross-platform DSC v3 tool hosting the `Shmuelie.Dsc.Python/*` resources over both CLI (`get`/`test`/`set`/`delete`/`export`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Python
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-python-{win-x64,win-arm64}.zip` or `{linux-x64,linux-arm64,osx-arm64}.tar.gz`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
shmuelie-dsc-python manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Python/PythonRuntime` (`python-runtime`)
- `Shmuelie.Dsc.Python/UvTool` (`uv-tool`)
- `Shmuelie.Dsc.Python/UvToolList` (`uv-tool-list`)
- `Shmuelie.Dsc.Python/PipPackage` (`pip-package`)
- `Shmuelie.Dsc.Python/PipPackageList` (`pip-package-list`)
