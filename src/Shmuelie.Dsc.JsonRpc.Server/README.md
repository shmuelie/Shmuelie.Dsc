# Shmuelie.Dsc.JsonRpc.Server

Portable, trim-safe, NativeAOT-compatible .NET 10 & .NET 11 library for implementing persistent DSC v3 JSON-RPC 2.0 resource hosts over stdio or arbitrary streams using [`Shmuelie.Dsc.Json`](../Shmuelie.Dsc.Json/README.md) models.

## Features

- Full DSC v3 JSON-RPC 2.0 lifecycle (`initialize`, `dsc_invoke`, `shutdown`, `exit`) over newline-delimited UTF-8 JSON.
- Dispatches `get`, `test`, `set`, `whatIf`, `delete`, `export`, `resolve`, `validate`, and `schema` operations to strongly-typed `IDscResourceRpcHandler` implementations.
- Emits structured JSON-RPC 2.0 trace and progress notifications alongside responses and maps invalid requests/params/errors to standard JSON-RPC error codes.
- Zero external dependencies and full `PublishAot=true` compatibility (`JsonSerializerIsReflectionEnabledByDefault=false`).
