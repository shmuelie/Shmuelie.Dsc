using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.JsonRpc.Server;

/// <summary>
/// Context supplied to <see cref="IDscResourceRpcHandler"/> operations, providing execution metadata
/// and methods to emit JSON-RPC notifications (traces, progress, or custom events).
/// </summary>
public sealed class DscResourceRpcContext
{
    private readonly Func<string, JsonElement?, CancellationToken, Task> _emitNotification;
    private readonly JsonElement _requestId;

    internal DscResourceRpcContext(
        string resourceType,
        DscExecutionKind executionType,
        JsonElement requestId,
        Func<string, JsonElement?, CancellationToken, Task> emitNotification)
    {
        ResourceType = resourceType;
        ExecutionType = executionType;
        _requestId = requestId;
        _emitNotification = emitNotification;
    }

    /// <summary>Gets the canonical DSC resource type being invoked.</summary>
    public string ResourceType { get; }

    /// <summary>Gets the execution mode (<see cref="DscExecutionKind.Actual"/> or <see cref="DscExecutionKind.WhatIf"/>).</summary>
    public DscExecutionKind ExecutionType { get; }

    /// <summary>
    /// Emits a structured <c>dsc_trace</c> JSON-RPC notification correlated to the active <c>dsc_invoke</c> request.
    /// </summary>
    public Task EmitTraceAsync(DscMessageLevel level, string message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        string wireLevel = level switch
        {
            DscMessageLevel.Error => "error",
            DscMessageLevel.Warning => "warn",
            DscMessageLevel.Information => "info",
            _ => "info"
        };

        JsonElement payload = JsonSerializer.SerializeToElement(
            new DscWireTraceNotificationParams { RequestId = _requestId, Level = wireLevel, Message = message },
            DscJsonRpcServerWireJsonContext.Default.DscWireTraceNotificationParams);
        return _emitNotification("dsc_trace", payload, cancellationToken);
    }

    /// <summary>
    /// Emits a structured <c>dsc_progress</c> JSON-RPC notification correlated to the active <c>dsc_invoke</c> request.
    /// </summary>
    public Task EmitProgressAsync(string activity, int? percentComplete = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(activity);
        int? completed = percentComplete.HasValue ? Math.Clamp(percentComplete.Value, 0, 100) : null;
        int? total = completed.HasValue ? 100 : null;
        JsonElement payload = JsonSerializer.SerializeToElement(
            new DscWireProgressNotificationParams { RequestId = _requestId, Message = activity, Completed = completed, Total = total },
            DscJsonRpcServerWireJsonContext.Default.DscWireProgressNotificationParams);
        return _emitNotification("dsc_progress", payload, cancellationToken);
    }

    /// <summary>
    /// Emits a custom JSON-RPC notification with optional strongly-typed payload serialized via <paramref name="paramsTypeInfo"/>.
    /// </summary>
    public Task EmitNotificationAsync<TParams>(
        string method,
        TParams parameters,
        JsonTypeInfo<TParams> paramsTypeInfo,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentNullException.ThrowIfNull(paramsTypeInfo);
        JsonElement payload = JsonSerializer.SerializeToElement(parameters, paramsTypeInfo);
        return _emitNotification(method, payload, cancellationToken);
    }
}

/// <summary>
/// Implements strongly-typed DSC v3 resource operations dispatched by <see cref="DscJsonRpcServer"/>.
/// </summary>
public interface IDscResourceRpcHandler
{
    /// <summary>Gets the canonical DSC resource type name handled by this instance (for example <c>Contoso.App/Widget</c>).</summary>
    string ResourceType { get; }

    /// <summary>Handles the <c>get</c> operation.</summary>
    Task<DscGetResponse> GetAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        => throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Operation 'get' is not supported by '{ResourceType}'.");

    /// <summary>Handles the <c>test</c> operation.</summary>
    Task<DscTestResponse> TestAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        => throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Operation 'test' is not supported by '{ResourceType}'.");

    /// <summary>Handles the <c>set</c> (and <c>whatIf</c>) operation.</summary>
    Task<DscSetResponse> SetAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        => throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Operation 'set' is not supported by '{ResourceType}'.");

    /// <summary>Handles the <c>delete</c> operation.</summary>
    Task DeleteAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        => throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Operation 'delete' is not supported by '{ResourceType}'.");

    /// <summary>Handles the <c>export</c> operation.</summary>
    Task<DscConfigurationDocument> ExportAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        => throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Operation 'export' is not supported by '{ResourceType}'.");

    /// <summary>Handles the <c>resolve</c> operation.</summary>
    Task<DscConfigurationDocument> ResolveAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        => throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Operation 'resolve' is not supported by '{ResourceType}'.");

    /// <summary>Handles the <c>validate</c> operation, returning <see langword="true"/> when valid.</summary>
    Task<JsonElement> ValidateAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        => throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Operation 'validate' is not supported by '{ResourceType}'.");

    /// <summary>Handles the <c>schema</c> operation, returning the resource's JSON Schema document.</summary>
    Task<JsonElement> SchemaAsync(DscResourceRpcContext context, CancellationToken cancellationToken = default)
        => throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, $"Operation 'schema' is not supported by '{ResourceType}'.");
}