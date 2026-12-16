using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Cli;

/// <summary>
/// Controls the <c>--trace-level</c> passed to the <c>dsc</c> CLI.
/// </summary>
public enum DscTraceLevel
{
    /// <summary>
    /// Error trace level (<c>error</c>).
    /// </summary>
    Error,

    /// <summary>
    /// Warning trace level (<c>warn</c>).
    /// </summary>
    Warn,

    /// <summary>
    /// Informational trace level (<c>info</c>).
    /// </summary>
    Info,

    /// <summary>
    /// Debug trace level (<c>debug</c>).
    /// </summary>
    Debug,

    /// <summary>
    /// Verbose trace level (<c>trace</c>).
    /// </summary>
    Trace
}

/// <summary>
/// Configures how <see cref="DscCliClient"/> invokes the <c>dsc</c> CLI executable.
/// </summary>
public sealed record DscCliOptions
{
    /// <summary>
    /// Gets the path or command name of the <c>dsc</c> executable. Defaults to <c>"dsc"</c>.
    /// </summary>
    public string ExecutablePath { get; init; } = "dsc";

    /// <summary>
    /// Gets the optional <c>--trace-level</c> argument to pass to <c>dsc</c>.
    /// </summary>
    public DscTraceLevel? TraceLevel { get; init; }

    /// <summary>
    /// Gets the optional working directory used when invoking <c>dsc</c>.
    /// </summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// Gets optional environment variables applied when invoking <c>dsc</c>.
    /// </summary>
    public IReadOnlyDictionary<string, string>? EnvironmentVariables { get; init; }
}

/// <summary>
/// Represents the result of a <c>dsc</c> CLI command that produces no structured payload (such as <c>dsc resource delete</c>).
/// </summary>
/// <param name="ExitCode">The process exit code (typically <c>0</c>).</param>
/// <param name="StandardError">Captured stderr text.</param>
/// <param name="TraceLines">Non-empty diagnostic trace lines parsed from stderr.</param>
public record DscCliResult(int ExitCode, string StandardError, IReadOnlyList<string> TraceLines);

/// <summary>
/// Represents the typed result of a <c>dsc</c> CLI command together with captured exit code and stderr trace diagnostics.
/// </summary>
/// <typeparam name="T">The strongly-typed payload type.</typeparam>
/// <param name="Value">The deserialized typed output.</param>
/// <param name="ExitCode">The process exit code.</param>
/// <param name="StandardError">Captured stderr text.</param>
/// <param name="TraceLines">Non-empty diagnostic trace lines parsed from stderr.</param>
public sealed record DscCliResult<T>(T Value, int ExitCode, string StandardError, IReadOnlyList<string> TraceLines)
    : DscCliResult(ExitCode, StandardError, TraceLines);

/// <summary>
/// Exception thrown when a <c>dsc</c> CLI invocation exits with a non-zero exit code or emits unparseable output.
/// </summary>
public sealed class DscCliException : Exception
{
    /// <summary>
    /// Initializes a new <see cref="DscCliException"/> with structured process diagnostic details.
    /// </summary>
    public DscCliException(
        string message,
        int exitCode,
        string commandLine,
        string standardOutput,
        string standardError,
        IReadOnlyList<string> traceLines,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ExitCode = exitCode;
        CommandLine = commandLine;
        StandardOutput = standardOutput;
        StandardError = standardError;
        TraceLines = traceLines;
    }

    /// <summary>
    /// Gets the process exit code reported by <c>dsc</c>.
    /// </summary>
    public int ExitCode { get; }

    /// <summary>
    /// Gets a display representation of the invoked command and arguments.
    /// </summary>
    public string CommandLine { get; }

    /// <summary>
    /// Gets the captured standard output text.
    /// </summary>
    public string StandardOutput { get; }

    /// <summary>
    /// Gets the captured standard error text.
    /// </summary>
    public string StandardError { get; }

    /// <summary>
    /// Gets the non-empty diagnostic trace lines captured from stderr.
    /// </summary>
    public IReadOnlyList<string> TraceLines { get; }
}

/// <summary>
/// Represents a single discovered resource record emitted by <c>dsc resource list -o json</c>.
/// </summary>
public sealed record DscResourceListEntry
{
    /// <summary>
    /// Gets the fully qualified DSC resource type name.
    /// </summary>
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    /// <summary>
    /// Gets the resource kind, if reported.
    /// </summary>
    [JsonPropertyName("kind")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceKind? Kind { get; init; }

    /// <summary>
    /// Gets the semantic version of the resource, if reported.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets the list of declared resource capabilities (such as <c>get</c>, <c>set</c>, <c>test</c>).
    /// </summary>
    [JsonPropertyName("capabilities")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Capabilities { get; init; }

    /// <summary>
    /// Gets the path to the resource manifest or executable, if reported.
    /// </summary>
    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Path { get; init; }

    /// <summary>
    /// Gets the human-readable description of the resource, if reported.
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    /// <summary>
    /// Gets the directory containing the resource, if reported.
    /// </summary>
    [JsonPropertyName("directory")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Directory { get; init; }

    /// <summary>
    /// Gets how the resource is implemented, if reported.
    /// </summary>
    [JsonPropertyName("implementedAs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ImplementedAs { get; init; }

    /// <summary>
    /// Gets the author of the resource, if reported.
    /// </summary>
    [JsonPropertyName("author")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Author { get; init; }

    /// <summary>
    /// Gets the list of known property names, if reported.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Properties { get; init; }

    /// <summary>
    /// Gets the adapter required by this resource, if adapted.
    /// </summary>
    [JsonPropertyName("requireAdapter")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RequireAdapter { get; init; }

    /// <summary>
    /// Gets the embedded resource manifest payload, if present.
    /// </summary>
    [JsonPropertyName("manifest")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Manifest { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceListEntry? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Type, other.Type, StringComparison.Ordinal)
            && Kind == other.Kind
            && string.Equals(Version, other.Version, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Capabilities, other.Capabilities)
            && string.Equals(Path, other.Path, StringComparison.Ordinal)
            && string.Equals(Description, other.Description, StringComparison.Ordinal)
            && string.Equals(Directory, other.Directory, StringComparison.Ordinal)
            && string.Equals(ImplementedAs, other.ImplementedAs, StringComparison.Ordinal)
            && string.Equals(Author, other.Author, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Properties, other.Properties)
            && string.Equals(RequireAdapter, other.RequireAdapter, StringComparison.Ordinal)
            && DscEquality.NullableJsonElementEquals(Manifest, other.Manifest)
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Type, StringComparer.Ordinal);
        hash.Add(Kind);
        hash.Add(Version, StringComparer.Ordinal);
        hash.Add(DscEquality.GetSequenceHashCode(Capabilities));
        hash.Add(Path, StringComparer.Ordinal);
        hash.Add(Description, StringComparer.Ordinal);
        hash.Add(Directory, StringComparer.Ordinal);
        hash.Add(ImplementedAs, StringComparer.Ordinal);
        hash.Add(Author, StringComparer.Ordinal);
        hash.Add(DscEquality.GetSequenceHashCode(Properties));
        hash.Add(RequireAdapter, StringComparer.Ordinal);
        hash.Add(DscEquality.GetNullableJsonElementHashCode(Manifest));
        hash.Add(DscEquality.GetJsonDictionaryHashCode(ExtensionData));
        return hash.ToHashCode();
    }
}

/// <summary>
/// Represents the output returned by <c>dsc config resolve -o json</c>.
/// </summary>
public sealed record DscResolveResult
{
    /// <summary>
    /// Gets the resolved DSC configuration document.
    /// </summary>
    [JsonPropertyName("configuration")]
    public required DscConfigurationDocument Configuration { get; init; }

    /// <summary>
    /// Gets optional resolved parameters returned alongside the configuration.
    /// </summary>
    [JsonPropertyName("parameters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, JsonElement>? Parameters { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResolveResult? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && EqualityComparer<DscConfigurationDocument>.Default.Equals(Configuration, other.Configuration)
            && DscEquality.JsonDictionaryEquals(Parameters, other.Parameters)
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Configuration,
            DscEquality.GetJsonDictionaryHashCode(Parameters),
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> for <c>Shmuelie.Dsc.Cli</c> models.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DscResourceListEntry))]
[JsonSerializable(typeof(DscResolveResult))]
public sealed partial class DscCliJsonSerializerContext : JsonSerializerContext;