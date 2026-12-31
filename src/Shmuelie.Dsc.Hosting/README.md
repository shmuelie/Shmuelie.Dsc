# Shmuelie.Dsc.Hosting

Portable, trim-safe, NativeAOT-compatible .NET 10 & .NET 11 hosting library for building DSC v3 resource `.NET` tools and native executables that expose every resource over **both** the DSC v3 CLI (`get` / `test` / `set` / `schema`) and persistent newline-delimited **JSON-RPC 2.0** (`rpc`) transports from a single handler implementation.

## Features

- Single `DscResourceHandlerBase<TProperties>` abstraction backed by source-generated `JsonTypeInfo<TProperties>` (`JsonSerializerIsReflectionEnabledByDefault=false`).
- Zero-dependency CLI dispatcher supporting `<resource> get|test|set|schema [--what-if]`, `rpc` (powered by `Shmuelie.Dsc.JsonRpc.Server`), and `manifest list|print|export --dir <path>`.
- Generates schema-conformant `*.dsc.resource.json` and `*.dsc.manifests.json` manifests defaulting to CLI transport (compatible with DSC 3.3+) and embedded JSON Schemas (`schema.embedded`, avoiding per-run `<cmd> schema` subprocesses), with `--transport both|jsonrpc` to opt into DSC 3.4+ `jsonrpc` transport declarations and `--schema command` to emit `schema.command`.
- Reusable `DscToolProcessRunner` (Windows Machine+User `PATH` refresh, ANSI stripping, whole-token matching, `.cmd`/`.bat` shell-safety validation) and `DscFileUtilities` (atomic UTF-8 no-BOM writes, SHA-256 hashing, canonical `JsonNode` equality).
