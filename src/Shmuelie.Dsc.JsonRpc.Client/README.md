# Shmuelie.Dsc.JsonRpc.Client

Portable, trim-safe, NativeAOT-compatible .NET 10 & .NET 11 JSON-RPC 2.0 client for communicating with DSC v3 JSON-RPC resource hosts and tooling endpoints over stdio or streams using [`Shmuelie.Dsc.Json`](../Shmuelie.Dsc.Json/README.md) models.

## Features

- Correlated async JSON-RPC 2.0 requests over newline-delimited UTF-8 JSON streams or spawned stdio host processes.
- Strongly-typed DSC v3 lifecycle (`InitializeAsync`, `ShutdownAsync`, `ExitAsync`) and `dsc_invoke` operations (`get`, `test`, `set`, `whatIf`, `delete`, `export`, `resolve`, `validate`, `schema`), plus generic `SendRequestAsync` for arbitrary RPC endpoints.
- Streaming notification/trace/progress callbacks, cancellation support, and typed `DscJsonRpcClientException` error reporting.
- Zero external dependencies and full `PublishAot=true` compatibility (`JsonSerializerIsReflectionEnabledByDefault=false`).
