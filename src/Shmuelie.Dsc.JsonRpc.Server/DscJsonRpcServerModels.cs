using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.JsonRpc.Server;

/// <summary>
/// Standard JSON-RPC 2.0 error codes used by DSC v3 JSON-RPC servers.
/// </summary>
public static class DscJsonRpcErrorCodes
{
    /// <summary>Invalid JSON was received by the server (-32700).</summary>
    public const int ParseError = -32700;

    /// <summary>The JSON sent is not a valid Request object or violates lifecycle state (-32600).</summary>
    public const int InvalidRequest = -32600;

    /// <summary>The method does not exist or is not available (-32601).</summary>
    public const int MethodNotFound = -32601;

    /// <summary>Invalid method parameter(s) (-32602).</summary>
    public const int InvalidParams = -32602;

    /// <summary>Internal JSON-RPC error (-32603).</summary>
    public const int InternalError = -32603;

    /// <summary>Resource execution error (-32000).</summary>
    public const int ResourceError = -32000;
}

/// <summary>
/// Represents a JSON-RPC 2.0 error object returned on failure.
/// </summary>
public sealed record DscJsonRpcError
{
    /// <summary>Gets the numeric JSON-RPC error code.</summary>
    [JsonPropertyName("code")]
    public required int Code { get; init; }

    /// <summary>Gets the human-readable error message.</summary>
    [JsonPropertyName("message")]
    public required string Message { get; init; }

    /// <summary>Gets optional structured error data.</summary>
    [JsonPropertyName("data")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Data { get; init; }
}

/// <summary>
/// Exception thrown by resource handlers to report a specific JSON-RPC error code and message.
/// </summary>
public sealed class DscJsonRpcHandlerException : Exception
{
    /// <summary>
    /// Initializes a new <see cref="DscJsonRpcHandlerException"/>.
    /// </summary>
    public DscJsonRpcHandlerException(int code, string message, JsonElement? data = null, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
        DataPayload = data;
    }

    /// <summary>Gets the JSON-RPC error code.</summary>
    public int Code { get; }

    /// <summary>Gets the optional structured JSON error data.</summary>
    public JsonElement? DataPayload { get; }
}

/// <summary>
/// Represents the <c>params</c> object of a DSC v3 <c>initialize</c> request.
/// </summary>
public sealed record DscInitializeParams
{
    /// <summary>Gets the protocol versions supported by the caller.</summary>
    [JsonPropertyName("protocolVersions")]
    public required IReadOnlyList<int> ProtocolVersions { get; init; }
}

/// <summary>
/// Represents the <c>result</c> object of a DSC v3 <c>initialize</c> response.
/// </summary>
public sealed record DscInitializeResult
{
    /// <summary>Gets the negotiated JSON-RPC protocol version.</summary>
    [JsonPropertyName("protocolVersion")]
    public required int ProtocolVersion { get; init; }
}

/// <summary>
/// Represents the <c>params</c> object of a DSC v3 <c>dsc_invoke</c> request.
/// </summary>
public sealed record DscInvokeParams
{
    /// <summary>Gets the DSC resource operation name (e.g. <c>get</c>, <c>test</c>, <c>set</c>, <c>delete</c>, <c>export</c>, <c>resolve</c>, <c>validate</c>, <c>schema</c>, <c>whatIf</c>).</summary>
    [JsonPropertyName("operation")]
    public required string Operation { get; init; }

    /// <summary>Gets the execution mode (<c>actual</c> or <c>whatIf</c>).</summary>
    [JsonPropertyName("executionType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscExecutionKind? ExecutionType { get; init; }

    /// <summary>Gets the fully qualified DSC resource type name.</summary>
    [JsonPropertyName("resourceType")]
    public required string ResourceType { get; init; }

    /// <summary>Gets the optional resource input properties payload.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Properties { get; init; }
}

/// <summary>
/// Represents a structured trace notification payload emitted by a resource server.
/// </summary>
public sealed record DscTraceNotificationParams
{
    /// <summary>Gets the trace severity level.</summary>
    [JsonPropertyName("level")]
    public required DscMessageLevel Level { get; init; }

    /// <summary>Gets the trace message text.</summary>
    [JsonPropertyName("message")]
    public required string Message { get; init; }

    /// <summary>Gets the optional resource type emitting the trace.</summary>
    [JsonPropertyName("resourceType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ResourceType { get; init; }
}

/// <summary>
/// Represents a structured progress notification payload emitted by a resource server.
/// </summary>
public sealed record DscProgressNotificationParams
{
    /// <summary>Gets the current progress activity description.</summary>
    [JsonPropertyName("activity")]
    public required string Activity { get; init; }

    /// <summary>Gets the optional percent completion (0–100).</summary>
    [JsonPropertyName("percentComplete")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PercentComplete { get; init; }

    /// <summary>Gets the optional resource type reporting progress.</summary>
    [JsonPropertyName("resourceType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ResourceType { get; init; }
}

internal sealed record DscStateAndDiffWireResult
{
    [JsonPropertyName("actualState")]
    public JsonElement ActualState { get; init; }

    [JsonPropertyName("diff")]
    public required IReadOnlyList<string> Diff { get; init; }
}

internal sealed record DscWireTraceNotificationParams
{
    [JsonPropertyName("requestId")]
    public JsonElement RequestId { get; init; }

    [JsonPropertyName("level")]
    public required string Level { get; init; }

    [JsonPropertyName("message")]
    public required string Message { get; init; }
}

internal sealed record DscWireProgressNotificationParams
{
    [JsonPropertyName("requestId")]
    public JsonElement RequestId { get; init; }

    [JsonPropertyName("message")]
    public required string Message { get; init; }

    [JsonPropertyName("completed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Completed { get; init; }

    [JsonPropertyName("total")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Total { get; init; }
}

internal sealed record JsonRpcSuccessResponse
{
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; init; } = "2.0";

    [JsonPropertyName("id")]
    public JsonElement Id { get; init; }

    [JsonPropertyName("result")]
    public JsonElement Result { get; init; }
}

internal sealed record JsonRpcErrorResponse
{
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; init; } = "2.0";

    [JsonPropertyName("id")]
    public JsonElement Id { get; init; }

    [JsonPropertyName("error")]
    public required DscJsonRpcError Error { get; init; }
}

internal sealed record JsonRpcNotificationEnvelope
{
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; init; } = "2.0";

    [JsonPropertyName("method")]
    public required string Method { get; init; }

    [JsonPropertyName("params")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Params { get; init; }
}

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> for <c>Shmuelie.Dsc.JsonRpc.Server</c> public models.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DscJsonRpcError))]
[JsonSerializable(typeof(DscInitializeParams))]
[JsonSerializable(typeof(DscInitializeResult))]
[JsonSerializable(typeof(DscInvokeParams))]
[JsonSerializable(typeof(DscTraceNotificationParams))]
[JsonSerializable(typeof(DscProgressNotificationParams))]
public sealed partial class DscJsonRpcServerJsonContext : JsonSerializerContext;

[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DscStateAndDiffWireResult))]
[JsonSerializable(typeof(DscWireTraceNotificationParams))]
[JsonSerializable(typeof(DscWireProgressNotificationParams))]
[JsonSerializable(typeof(List<JsonElement>))]
[JsonSerializable(typeof(JsonRpcSuccessResponse))]
[JsonSerializable(typeof(JsonRpcErrorResponse))]
[JsonSerializable(typeof(JsonRpcNotificationEnvelope))]
internal sealed partial class DscJsonRpcServerWireJsonContext : JsonSerializerContext;