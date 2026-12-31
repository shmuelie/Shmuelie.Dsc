# Shmuelie.Dsc.Tools.DevTools (`shmuelie-dsc-devtools`)

Cross-platform .NET 11 DSC v3 tool hosting the `Shmuelie.Dsc.DevTools/*` resources over both CLI (`get`/`test`/`set`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.DevTools
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-devtools-<rid>.zip` / `.tar.gz`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-devtools manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.DevTools/CopilotPlugin` (`copilot-plugin`)
- `Shmuelie.Dsc.DevTools/CopilotMarketplace` (`copilot-marketplace`)
- `Shmuelie.Dsc.DevTools/UvTool` (`uv-tool`)
- `Shmuelie.Dsc.DevTools/UvToolList` (`uv-tool-list`)
- `Shmuelie.Dsc.DevTools/NuGetSource` (`nuget-source`)
- `Shmuelie.Dsc.DevTools/PythonRuntime` (`python-runtime`)
- `Shmuelie.Dsc.DevTools/ClaudeMcpServers` (`claude-mcp-servers`)
- `Shmuelie.Dsc.DevTools/VsCodeUserProfile` (`vscode-user-profile`)
- `Shmuelie.Dsc.DevTools/EdgeLocalStateFlags` (`edge-local-state-flags`)
- `Shmuelie.Dsc.DevTools/NpmUserConfig` (`npm-user-config`)
- `Shmuelie.Dsc.DevTools/GitHubCliConfig` (`github-cli-config`)
- `Shmuelie.Dsc.DevTools/GitHubCliExtension` (`github-cli-extension`)
- `Shmuelie.Dsc.DevTools/GitHubCliAlias` (`github-cli-alias`)
- `Shmuelie.Dsc.DevTools/GitHubCliGitCredential` (`github-cli-git-credential`)
- `Shmuelie.Dsc.DevTools/NpmPackage` (`npm-package`)
- `Shmuelie.Dsc.DevTools/NpmPackageList` (`npm-package-list`)
- `Shmuelie.Dsc.DevTools/PipPackage` (`pip-package`)
- `Shmuelie.Dsc.DevTools/PipPackageList` (`pip-package-list`)
- `Shmuelie.Dsc.DevTools/CopilotConfig` (`copilot-config`)
- `Shmuelie.Dsc.DevTools/GitHubReleaseAsset` (`github-release-asset`)
