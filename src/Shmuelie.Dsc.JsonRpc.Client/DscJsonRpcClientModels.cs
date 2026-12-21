using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.JsonRpc.Client;

/// <summary>
/// Represents a JSON-RPC 2.0 error returned by a remote DSC JSON-RPC server.
/// </summary>
public sealed record DscJsonRpcClientError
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
/// Exception thrown when a remote DSC JSON-RPC endpoint returns a JSON-RPC error object or invalid response.
/// </summary>
public sealed class DscJsonRpcClientException : Exception
{
    /// <summary>
    /// Initializes a new <see cref="DscJsonRpcClientException"/>.
    /// </summary>
    public DscJsonRpcClientException(int code, string message, JsonElement? data = null, Exception? innerException = null)
        : base($"JSON-RPC error {code}: {message}", innerException)
    {
        Code = code;
        ErrorMessage = message;
        ErrorData = data;
    }

    /// <summary>Gets the JSON-RPC error code.</summary>
    public int Code { get; }

    /// <summary>Gets the raw JSON-RPC error message.</summary>
    public string ErrorMessage { get; }

    /// <summary>Gets optional structured JSON error data.</summary>
    public JsonElement? ErrorData { get; }
}

/// <summary>
/// Represents an incoming JSON-RPC 2.0 notification emitted by a server (such as traces or progress).
/// </summary>
/// <param name="Method">The notification method name (for example <c>notifications/trace</c>).</param>
/// <param name="Params">The optional JSON parameters payload.</param>
public sealed record DscJsonRpcNotification(string Method, JsonElement? Params);

/// <summary>
/// Represents the negotiated result of a DSC JSON-RPC <c>initialize</c> handshake.
/// </summary>
public sealed record DscClientInitializeResult
{
    /// <summary>Gets the negotiated JSON-RPC protocol version.</summary>
    [JsonPropertyName("protocolVersion")]
    public required int ProtocolVersion { get; init; }
}

internal sealed record ClientInitializeParams
{
    [JsonPropertyName("protocolVersions")]
    public required IReadOnlyList<int> ProtocolVersions { get; init; }
}

internal sealed record ClientInvokeParams
{
    [JsonPropertyName("operation")]
    public required string Operation { get; init; }

    [JsonPropertyName("executionType")]
    public required DscExecutionKind ExecutionType { get; init; }

    [JsonPropertyName("resourceType")]
    public required string ResourceType { get; init; }

    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Properties { get; init; }
}

internal sealed record ClientJsonRpcRequest
{
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; init; } = "2.0";

    [JsonPropertyName("id")]
    public long Id { get; init; }

    [JsonPropertyName("method")]
    public required string Method { get; init; }

    [JsonPropertyName("params")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Params { get; init; }
}

internal sealed record ClientJsonRpcNotification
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
/// Source-generated <see cref="JsonSerializerContext"/> for <c>Shmuelie.Dsc.JsonRpc.Client</c> public models.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DscJsonRpcClientError))]
[JsonSerializable(typeof(DscClientInitializeResult))]
public sealed partial class DscJsonRpcClientJsonContext : JsonSerializerContext;

[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(ClientInitializeParams))]
[JsonSerializable(typeof(ClientInvokeParams))]
[JsonSerializable(typeof(ClientJsonRpcRequest))]
[JsonSerializable(typeof(ClientJsonRpcNotification))]
[JsonSerializable(typeof(string[]))]
internal sealed partial class DscJsonRpcClientWireJsonContext : JsonSerializerContext;