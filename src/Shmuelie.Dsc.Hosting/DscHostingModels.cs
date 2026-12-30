using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Hosting;

/// <summary>
/// Identifies the operations supported by an <see cref="IDscResourceHandler"/>.
/// </summary>
[Flags]
public enum DscResourceCapabilities
{
    /// <summary>No operations declared.</summary>
    None = 0,

    /// <summary>Supports the <c>get</c> operation.</summary>
    Get = 1 << 0,

    /// <summary>Supports the <c>test</c> operation.</summary>
    Test = 1 << 1,

    /// <summary>Supports the <c>set</c> operation.</summary>
    Set = 1 << 2,

    /// <summary>Supports <c>whatIf</c> dry-run execution.</summary>
    WhatIf = 1 << 3,

    /// <summary>Supports the <c>delete</c> operation.</summary>
    Delete = 1 << 4,

    /// <summary>Supports the <c>export</c> operation.</summary>
    Export = 1 << 5
}

/// <summary>
/// Standardized exit codes returned by <see cref="DscResourceHost"/> in CLI mode.
/// </summary>
public static class DscHostExitCodes
{
    /// <summary>Operation completed successfully.</summary>
    public const int Success = 0;

    /// <summary>General runtime or resource execution error.</summary>
    public const int Error = 1;

    /// <summary>Invalid CLI arguments or malformed JSON input.</summary>
    public const int InvalidInput = 2;

    /// <summary>Operation or resource is unsupported on the current platform.</summary>
    public const int Unsupported = 3;
}

/// <summary>
/// Exception thrown when resource input JSON or property values are invalid.
/// </summary>
public sealed class DscResourceInputException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DscResourceInputException"/> class.
    /// </summary>
    public DscResourceInputException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DscResourceInputException"/> class with an inner exception.
    /// </summary>
    public DscResourceInputException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Exception thrown when a resource or operation cannot execute on the current platform.
/// </summary>
public sealed class DscResourceUnsupportedException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DscResourceUnsupportedException"/> class.
    /// </summary>
    public DscResourceUnsupportedException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Transport-agnostic execution context supplied to <see cref="IDscResourceHandler"/> operations.
/// </summary>
public sealed class DscResourceContext
{
    private readonly Func<DscMessageLevel, string, CancellationToken, Task> _trace;
    private readonly Func<string, int?, CancellationToken, Task> _progress;

    /// <summary>
    /// Initializes a new instance of the <see cref="DscResourceContext"/> class.
    /// </summary>
    public DscResourceContext(
        string resourceType,
        DscExecutionKind executionType,
        Func<DscMessageLevel, string, CancellationToken, Task> trace,
        Func<string, int?, CancellationToken, Task> progress)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        ArgumentNullException.ThrowIfNull(trace);
        ArgumentNullException.ThrowIfNull(progress);

        ResourceType = resourceType;
        ExecutionType = executionType;
        _trace = trace;
        _progress = progress;
    }

    /// <summary>Gets the canonical DSC resource type being invoked.</summary>
    public string ResourceType { get; }

    /// <summary>Gets the execution mode (<see cref="DscExecutionKind.Actual"/> or <see cref="DscExecutionKind.WhatIf"/>).</summary>
    public DscExecutionKind ExecutionType { get; }

    /// <summary>Emits a trace diagnostic message over the active transport.</summary>
    public Task TraceAsync(DscMessageLevel level, string message)
    {
        return TraceAsync(level, message, CancellationToken.None);
    }

    /// <summary>Emits a trace diagnostic message over the active transport.</summary>
    public Task TraceAsync(DscMessageLevel level, string message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        return _trace(level, message, cancellationToken);
    }

    /// <summary>Emits a progress update over the active transport.</summary>
    public Task ProgressAsync(string activity, int? percentComplete)
    {
        return ProgressAsync(activity, percentComplete, CancellationToken.None);
    }

    /// <summary>Emits a progress update over the active transport.</summary>
    public Task ProgressAsync(string activity, int? percentComplete, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return _progress(activity, percentComplete, cancellationToken);
    }
}

/// <summary>
/// Represents the typed outcome of a <c>test</c> operation.
/// </summary>
/// <typeparam name="TProperties">The resource properties type.</typeparam>
public sealed record DscResourceTestResult<TProperties>(
    TProperties ActualState,
    bool InDesiredState,
    IReadOnlyList<string> DifferingProperties);

/// <summary>
/// Represents the typed outcome of a <c>set</c> (or <c>whatIf</c>) operation.
/// </summary>
/// <typeparam name="TProperties">The resource properties type.</typeparam>
public sealed record DscResourceSetResult<TProperties>(
    TProperties BeforeState,
    TProperties AfterState,
    IReadOnlyList<string> ChangedProperties);

/// <summary>
/// Internal JSON serializer context for hosting CLI trace lines and string arrays.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DscCliTraceLine))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(string[]))]
internal sealed partial class DscHostingInternalJsonContext : JsonSerializerContext;

internal sealed class DscCliTraceLine
{
    [JsonPropertyName("error")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Error { get; init; }

    [JsonPropertyName("warn")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Warn { get; init; }

    [JsonPropertyName("info")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Info { get; init; }

    [JsonPropertyName("debug")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Debug { get; init; }

    [JsonPropertyName("trace")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Trace { get; init; }

    public static DscCliTraceLine FromLevel(DscMessageLevel level, string message) =>
        level switch
        {
            DscMessageLevel.Error => new DscCliTraceLine { Error = message },
            DscMessageLevel.Warning => new DscCliTraceLine { Warn = message },
            DscMessageLevel.Information => new DscCliTraceLine { Info = message },
            _ => new DscCliTraceLine { Info = message },
        };
}