# Shmuelie.Dsc.Tools.Chocolatey (`shmuelie-dsc-chocolatey`)

.NET 11 Windows DSC v3 tool hosting `Shmuelie.Dsc.Chocolatey/ChocoInstaller` and `Shmuelie.Dsc.Chocolatey/ChocoShim` over both CLI and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Chocolatey
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-chocolatey-win-x64.zip` / `win-arm64.zip`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests with schema.embedded; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-chocolatey manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Chocolatey/ChocoInstaller` (`choco-installer`)
- `Shmuelie.Dsc.Chocolatey/ChocoShim` (`choco-shim`): `get`, `test`, `set`, `delete`, `schema`, and `set --what-if`.

## Manage a Chocolatey Shim

```powershell
'{"name":"demo","targetPath":"C:\\Tools\\demo.exe","gui":true,"command":"--version"}' |
    shmuelie-dsc-chocolatey choco-shim set
'{"name":"demo","_exist":false}' | shmuelie-dsc-chocolatey choco-shim set --what-if
'{"name":"demo"}' | shmuelie-dsc-chocolatey choco-shim delete
```

Names must omit `.exe` and cannot contain path separators, control characters,
invalid filename characters, surrounding whitespace, a trailing dot, or a
leading `-`. `targetPath` is required for `test` and `set` when `_exist` defaults
to `true`; the target executable must exist for a real creation or update.

The Chocolatey root is resolved from `installDirectory`, process
`ChocolateyInstall`, machine `ChocolateyInstall`, then
`C:\ProgramData\chocolatey`. Creation uses `<root>\tools\shimgen.exe` and writes
`<root>\bin\<name>.exe`; it does not bootstrap Chocolatey.

Existing shims are inspected with `--shimgen-noop`. Available target, GUI, and
command metadata detect drift; unavailable or unparseable metadata falls back
to existence-only compliance. `get` accepts a name without a target and reports
read-only `shimPath` and, when inspectable, `resolvedTargetPath`. Compliant sets
are no-ops. What-if simulates creation, update, or removal without mutations.
