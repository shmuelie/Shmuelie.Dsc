# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- `Shmuelie.Dsc.Json`: DSC v3 configuration document and operation-result schema models with source-generated `System.Text.Json` serialization and structural equality.
- `Shmuelie.Dsc.ExportMatcher`: In-memory export similarity matcher and ranking engine.
- `Shmuelie.Dsc.Resources`: Strongly-typed models for the 14 concrete-schema DSC 3.0 built-in resources.
- Per-provider resource packages: `Shmuelie.Dsc.Resources.WinGet`, `Shmuelie.Dsc.Resources.PSResourceGet`, `Shmuelie.Dsc.Resources.VisualStudio`, `Shmuelie.Dsc.Resources.Appx`, and `Shmuelie.Dsc.Resources.Git`.
- `Shmuelie.Dsc.ResourceGen`: `.NET` tool (`dsc-resourcegen`) generating NativeAOT-compatible C# resource models from DSC v3 JSON Schemas.
- CI validation, NuGet packaging verification harness, and OIDC Trusted Publishing release workflow (disabled by default until enabled).
