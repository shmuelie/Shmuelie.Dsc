# Shmuelie.Dsc.Tools.GitHub (`shmuelie-dsc-github`)

.NET 11 cross-platform DSC v3 tool hosting the `Shmuelie.Dsc.GitHub/*` resources over both CLI (`get`/`test`/`set`/`delete`/`export`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.GitHub
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-github-{win-x64,win-arm64}.zip` or `{linux-x64,linux-arm64,osx-arm64}.tar.gz`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
shmuelie-dsc-github manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.GitHub/GitHubCliConfig` (`github-cli-config`)
- `Shmuelie.Dsc.GitHub/GitHubCliExtension` (`github-cli-extension`)
- `Shmuelie.Dsc.GitHub/GitHubCliAlias` (`github-cli-alias`)
- `Shmuelie.Dsc.GitHub/GitHubCliGitCredential` (`github-cli-git-credential`)
- `Shmuelie.Dsc.GitHub/GitHubReleaseAsset` (`github-release-asset`)
