# Contributing to Shmuelie.Dsc

Thank you for your interest in contributing to `Shmuelie.Dsc`!

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) (pinned via `global.json`) and the [.NET 10 runtime](https://dotnet.microsoft.com/download/dotnet/10.0) for executing multi-targeted `net10.0` tests
- PowerShell 7.4+ (`pwsh`) for running the packaging verification harness

## Building, Testing, and Validating Locally

From the repository root:

```powershell
dotnet build Shmuelie.Dsc.slnx -c Release
dotnet test --solution Shmuelie.Dsc.slnx -c Release --no-build
dotnet format Shmuelie.Dsc.slnx --verify-no-changes --no-restore
dotnet pack Shmuelie.Dsc.slnx -c Release --no-build
./eng/package/Test-Packages.ps1 -Configuration Release
```

## Coding & Package Standards

- **Trim-safe and NativeAOT-compatible**: All library packages set `IsAotCompatible=true`, `TrimmerSingleWarn=false`, and `JsonSerializerIsReflectionEnabledByDefault=false`. Never rely on reflection-based `System.Text.Json` serialization — register every public model in the appropriate source-generated `JsonSerializerContext`.
- **Structural equality**: Model records implement value-based structural equality (`Equals` / `GetHashCode`) across collections, dictionaries, and `JsonElement` properties.
- **Formatting**: Follow `.editorconfig` and verify with `dotnet format Shmuelie.Dsc.slnx --verify-no-changes --no-restore`.
- **Tests**: Add focused xUnit v3 tests covering new behavior and edge cases. Tests must run offline without requiring live network access or a locally installed `dsc` binary.
- **New packages**: Every new packable project under `src/` must include XML doc comments, a package `README.md`, xUnit v3 tests under `tests/`, an entry in `package-policy.json`, and consumer smoke-test coverage in `eng/consumer/`.

## Pull Request Process

1. Open an issue first for substantial features or API changes so the design can be discussed before implementation.
2. Create a topic branch from `main` with clear, focused commits.
3. Ensure all builds, tests, formatting checks, and package smoke tests pass locally.
4. Open a pull request against `main` describing what changed, why, and how it was verified.
