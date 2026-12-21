using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.JsonRpc.Server;

/// <summary>
/// Persistent DSC v3 JSON-RPC 2.0 server dispatching newline-delimited JSON-RPC requests over streams or stdio
/// to registered <see cref="IDscResourceRpcHandler"/> instances.
/// </summary>
public sealed class DscJsonRpcServer
{
    /// <summary>
    /// The JSON-RPC protocol version supported by this server (<c>1</c>).
    /// </summary>
    public const int SupportedProtocolVersion = 1;

    private static readonly JsonElement NullElement = JsonDocument.Parse("null").RootElement.Clone();
    private static readonly JsonElement EmptyObjectElement = JsonDocument.Parse("{}").RootElement.Clone();
    private readonly Dictionary<string, IDscResourceRpcHandler> _handlers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new <see cref="DscJsonRpcServer"/> with the specified resource handlers.
    /// </summary>
    public DscJsonRpcServer(IEnumerable<IDscResourceRpcHandler> handlers)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        foreach (IDscResourceRpcHandler handler in handlers)
        {
            RegisterHandler(handler);
        }
    }

    /// <summary>
    /// Initializes an empty <see cref="DscJsonRpcServer"/>.
    /// </summary>
    public DscJsonRpcServer()
    {
    }

    /// <summary>
    /// Registers an <see cref="IDscResourceRpcHandler"/> for its <see cref="IDscResourceRpcHandler.ResourceType"/>.
    /// </summary>
    public DscJsonRpcServer RegisterHandler(IDscResourceRpcHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentException.ThrowIfNullOrWhiteSpace(handler.ResourceType);
        _handlers[handler.ResourceType] = handler;
        return this;
    }

    /// <summary>
    /// Runs the JSON-RPC server loop reading UTF-8 lines from <paramref name="input"/> and writing responses/notifications to <paramref name="output"/>.
    /// </summary>
    public Task ServeAsync(Stream input, Stream output)
    {
        return ServeAsync(input, output, CancellationToken.None);
    }

    /// <summary>
    /// Runs the JSON-RPC server loop reading UTF-8 lines from <paramref name="input"/> and writing responses/notifications to <paramref name="output"/>.
    /// </summary>
    public async Task ServeAsync(Stream input, Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        using StreamReader reader = new(input, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        await using StreamWriter writer = new(output, new UTF8Encoding(false), leaveOpen: true) { NewLine = "\n" };
        await ServeAsync(reader, writer, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs the JSON-RPC server loop reading lines from <paramref name="reader"/> and writing responses/notifications to <paramref name="writer"/>.
    /// </summary>
    public Task ServeAsync(TextReader reader, TextWriter writer)
    {
        return ServeAsync(reader, writer, CancellationToken.None);
    }

    /// <summary>
    /// Runs the JSON-RPC server loop reading lines from <paramref name="reader"/> and writing responses/notifications to <paramref name="writer"/>.
    /// </summary>
    public async Task ServeAsync(TextReader reader, TextWriter writer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(writer);

        using SemaphoreSlim writeLock = new(1, 1);
        ServerState state = ServerState.Uninitialized;

        async Task WriteLineAsync(string jsonLine, CancellationToken ct)
        {
            await writeLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await writer.WriteLineAsync(jsonLine.AsMemory(), ct).ConfigureAwait(false);
                await writer.FlushAsync(ct).ConfigureAwait(false);
            }
            finally
            {
                writeLock.Release();
            }
        }

        async Task EmitNotificationAsync(string method, JsonElement? parameters, CancellationToken ct)
        {
            string line = JsonSerializer.Serialize(
                new JsonRpcNotificationEnvelope { Method = method, Params = parameters },
                DscJsonRpcServerWireJsonContext.Default.JsonRpcNotificationEnvelope);
            await WriteLineAsync(line, ct).ConfigureAwait(false);
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(line);
            }
            catch (JsonException ex)
            {
                await WriteErrorAsync(WriteLineAsync, NullElement, DscJsonRpcErrorCodes.ParseError, $"Parse error: {ex.Message}", null, cancellationToken).ConfigureAwait(false);
                continue;
            }

            using (doc)
            {
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object
                    || !root.TryGetProperty("jsonrpc", out JsonElement verEl)
                    || verEl.ValueKind != JsonValueKind.String
                    || !string.Equals(verEl.GetString(), "2.0", StringComparison.Ordinal)
                    || !root.TryGetProperty("method", out JsonElement methodEl)
                    || methodEl.ValueKind != JsonValueKind.String)
                {
                    await WriteErrorAsync(WriteLineAsync, NullElement, DscJsonRpcErrorCodes.InvalidRequest, "Invalid JSON-RPC 2.0 request.", null, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                bool hasId = root.TryGetProperty("id", out JsonElement idEl);
                if (hasId && idEl.ValueKind is not (JsonValueKind.Number or JsonValueKind.String))
                {
                    await WriteErrorAsync(WriteLineAsync, NullElement, DscJsonRpcErrorCodes.InvalidRequest, "JSON-RPC 'id' must be a string or number.", null, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                string method = methodEl.GetString()!;
                JsonElement? paramsEl = root.TryGetProperty("params", out JsonElement p) ? p : null;

                // Notification (no id)
                if (!hasId)
                {
                    if (string.Equals(method, "exit", StringComparison.Ordinal))
                    {
                        return;
                    }

                    continue;
                }

                JsonElement requestId = idEl.Clone();
                try
                {
                    (JsonElement result, state) = await DispatchAsync(method, requestId, paramsEl, state, EmitNotificationAsync, cancellationToken).ConfigureAwait(false);
                    string responseJson = JsonSerializer.Serialize(
                        new JsonRpcSuccessResponse { Id = requestId, Result = result },
                        DscJsonRpcServerWireJsonContext.Default.JsonRpcSuccessResponse);
                    await WriteLineAsync(responseJson, cancellationToken).ConfigureAwait(false);
                }
                catch (DscJsonRpcHandlerException ex)
                {
                    await WriteErrorAsync(WriteLineAsync, requestId, ex.Code, ex.Message, ex.DataPayload, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    await WriteErrorAsync(WriteLineAsync, requestId, DscJsonRpcErrorCodes.InternalError, ex.Message, null, cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }

    private async Task<(JsonElement Result, ServerState NextState)> DispatchAsync(
        string method,
        JsonElement requestId,
        JsonElement? paramsElement,
        ServerState state,
        Func<string, JsonElement?, CancellationToken, Task> emitNotification,
        CancellationToken cancellationToken)
    {
        if (string.Equals(method, "initialize", StringComparison.Ordinal))
        {
            if (state != ServerState.Uninitialized)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidRequest, "Server has already been initialized.");
            }

            if (paramsElement is null || paramsElement.Value.ValueKind != JsonValueKind.Object)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, "Missing initialize params.");
            }

            DscInitializeParams? initParams;
            try
            {
                initParams = JsonSerializer.Deserialize(paramsElement.Value, DscJsonRpcServerJsonContext.Default.DscInitializeParams);
            }
            catch (JsonException ex)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Invalid initialize params: {ex.Message}", innerException: ex);
            }

            if (initParams is null || !initParams.ProtocolVersions.Contains(SupportedProtocolVersion))
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Unsupported protocol version; expected {SupportedProtocolVersion}.");
            }

            JsonElement result = JsonSerializer.SerializeToElement(
                new DscInitializeResult { ProtocolVersion = SupportedProtocolVersion },
                DscJsonRpcServerJsonContext.Default.DscInitializeResult);
            return (result, ServerState.Running);
        }

        if (string.Equals(method, "shutdown", StringComparison.Ordinal))
        {
            if (state != ServerState.Running)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidRequest, "Server must be running before shutdown.");
            }

            return (NullElement, ServerState.Shutdown);
        }

        if (string.Equals(method, "dsc_invoke", StringComparison.Ordinal))
        {
            if (state != ServerState.Running)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidRequest, "Server must be initialized before invoking resources.");
            }

            if (paramsElement is null || paramsElement.Value.ValueKind != JsonValueKind.Object)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, "Missing dsc_invoke params.");
            }

            DscInvokeParams? invokeParams;
            try
            {
                invokeParams = JsonSerializer.Deserialize(paramsElement.Value, DscJsonRpcServerJsonContext.Default.DscInvokeParams);
            }
            catch (JsonException ex)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Invalid dsc_invoke params: {ex.Message}", innerException: ex);
            }

            if (invokeParams is null)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, "Invalid dsc_invoke params.");
            }

            JsonElement result = await InvokeResourceAsync(invokeParams, requestId, emitNotification, cancellationToken).ConfigureAwait(false);
            return (result, state);
        }

        throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.MethodNotFound, $"Method '{method}' not found.");
    }

    private async Task<JsonElement> InvokeResourceAsync(
        DscInvokeParams invokeParams,
        JsonElement requestId,
        Func<string, JsonElement?, CancellationToken, Task> emitNotification,
        CancellationToken cancellationToken)
    {
        if (!_handlers.TryGetValue(invokeParams.ResourceType, out IDscResourceRpcHandler? handler))
        {
            throw new DscJsonRpcHandlerException(
                DscJsonRpcErrorCodes.InvalidParams,
                $"Resource type '{invokeParams.ResourceType}' is not registered on this server.");
        }

        string operation = invokeParams.Operation;
        DscExecutionKind executionType = string.Equals(operation, "whatIf", StringComparison.OrdinalIgnoreCase)
            ? DscExecutionKind.WhatIf
            : invokeParams.ExecutionType ?? DscExecutionKind.Actual;

        DscResourceRpcContext rpcContext = new(handler.ResourceType, executionType, requestId, emitNotification);

        switch (operation.ToLowerInvariant())
        {
            case "get":
                {
                    DscGetResponse response = await handler.GetAsync(invokeParams.Properties, rpcContext, cancellationToken).ConfigureAwait(false);
                    return response.ActualState;
                }

            case "test":
                {
                    DscTestResponse response = await handler.TestAsync(invokeParams.Properties, rpcContext, cancellationToken).ConfigureAwait(false);
                    return JsonSerializer.SerializeToElement(
                        new DscStateAndDiffWireResult
                        {
                            ActualState = response.ActualState,
                            Diff = response.DifferingProperties
                        },
                        DscJsonRpcServerWireJsonContext.Default.DscStateAndDiffWireResult);
                }

            case "set":
            case "whatif":
                {
                    DscSetResponse response = await handler.SetAsync(invokeParams.Properties, rpcContext, cancellationToken).ConfigureAwait(false);
                    return JsonSerializer.SerializeToElement(
                        new DscStateAndDiffWireResult
                        {
                            ActualState = response.AfterState,
                            Diff = response.ChangedProperties ?? []
                        },
                        DscJsonRpcServerWireJsonContext.Default.DscStateAndDiffWireResult);
                }

            case "delete":
                {
                    await handler.DeleteAsync(invokeParams.Properties, rpcContext, cancellationToken).ConfigureAwait(false);
                    return NullElement;
                }

            case "export":
                {
                    DscConfigurationDocument exported = await handler.ExportAsync(invokeParams.Properties, rpcContext, cancellationToken).ConfigureAwait(false);
                    List<JsonElement> instances = new(exported.Resources.Count);
                    foreach (DscConfigurationResource resource in exported.Resources)
                    {
                        instances.Add(resource.Properties is { ValueKind: JsonValueKind.Object } props ? props : EmptyObjectElement);
                    }

                    return JsonSerializer.SerializeToElement(instances, DscJsonRpcServerWireJsonContext.Default.ListJsonElement);
                }

            case "resolve":
                {
                    DscConfigurationDocument resolved = await handler.ResolveAsync(invokeParams.Properties, rpcContext, cancellationToken).ConfigureAwait(false);
                    return JsonSerializer.SerializeToElement(resolved, DscJsonSerializerContext.Default.DscConfigurationDocument);
                }

            case "validate":
                {
                    return await handler.ValidateAsync(invokeParams.Properties, rpcContext, cancellationToken).ConfigureAwait(false);
                }

            case "schema":
                {
                    return await handler.SchemaAsync(rpcContext, cancellationToken).ConfigureAwait(false);
                }

            default:
                throw new DscJsonRpcHandlerException(
                    DscJsonRpcErrorCodes.InvalidParams,
                    $"Unsupported DSC operation '{invokeParams.Operation}'.");
        }
    }

    private static Task WriteErrorAsync(
        Func<string, CancellationToken, Task> writeLineAsync,
        JsonElement id,
        int code,
        string message,
        JsonElement? data,
        CancellationToken cancellationToken)
    {
        string json = JsonSerializer.Serialize(
            new JsonRpcErrorResponse
            {
                Id = id,
                Error = new DscJsonRpcError { Code = code, Message = message, Data = data }
            },
            DscJsonRpcServerWireJsonContext.Default.JsonRpcErrorResponse);
        return writeLineAsync(json, cancellationToken);
    }

    private enum ServerState
    {
        Uninitialized,
        Running,
        Shutdown
    }
}