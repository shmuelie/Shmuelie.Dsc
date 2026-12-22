using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Cli;

/// <summary>
/// Strongly-typed, NativeAOT-compatible async wrapper around the <c>dsc</c> CLI executable.
/// </summary>
public sealed class DscCliClient
{
    private readonly DscCliOptions _options;
    private readonly IDscProcessRunner _processRunner;

    /// <summary>
    /// Initializes a new <see cref="DscCliClient"/>.
    /// </summary>
    /// <param name="options">Optional CLI invocation options.</param>
    /// <param name="processRunner">Optional process runner abstraction. Defaults to <see cref="ProcessDscProcessRunner.Default"/>.</param>
    public DscCliClient(DscCliOptions? options = null, IDscProcessRunner? processRunner = null)
    {
        _options = options ?? new DscCliOptions();
        ArgumentException.ThrowIfNullOrWhiteSpace(_options.ExecutablePath);
        _processRunner = processRunner ?? ProcessDscProcessRunner.Default;
    }

    /// <summary>
    /// Executes <c>dsc config get</c> with <paramref name="document"/> piped via standard input.
    /// </summary>
    public Task<DscCliResult<DscConfigurationGetResult>> ConfigGetAsync(
        DscConfigurationDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        string input = JsonSerializer.Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument);
        return InvokeJsonAsync(
            ["config", "get", "--output-format", "json"],
            input,
            DscJsonSerializerContext.Default.DscConfigurationGetResult,
            cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc config test</c> with <paramref name="document"/> piped via standard input.
    /// </summary>
    public Task<DscCliResult<DscConfigurationTestResult>> ConfigTestAsync(
        DscConfigurationDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        string input = JsonSerializer.Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument);
        return InvokeJsonAsync(
            ["config", "test", "--output-format", "json"],
            input,
            DscJsonSerializerContext.Default.DscConfigurationTestResult,
            cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc config set</c> (optionally with <c>--what-if</c>) with <paramref name="document"/> piped via standard input.
    /// </summary>
    public Task<DscCliResult<DscConfigurationSetResult>> ConfigSetAsync(
        DscConfigurationDocument document,
        bool whatIf = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        string input = JsonSerializer.Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument);
        List<string> args = ["config", "set"];
        if (whatIf)
        {
            args.Add("--what-if");
        }

        args.Add("--output-format");
        args.Add("json");
        return InvokeJsonAsync(args, input, DscJsonSerializerContext.Default.DscConfigurationSetResult, cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc config export</c> with <paramref name="document"/> piped via standard input.
    /// </summary>
    public Task<DscCliResult<DscConfigurationDocument>> ConfigExportAsync(
        DscConfigurationDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        string input = JsonSerializer.Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument);
        return InvokeJsonAsync(
            ["config", "export", "--output-format", "json"],
            input,
            DscJsonSerializerContext.Default.DscConfigurationDocument,
            cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc config resolve</c> with <paramref name="document"/> piped via standard input.
    /// </summary>
    public Task<DscCliResult<DscResolveResult>> ConfigResolveAsync(
        DscConfigurationDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        string input = JsonSerializer.Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument);
        return InvokeJsonAsync(
            ["config", "resolve", "--output-format", "json"],
            input,
            DscCliJsonSerializerContext.Default.DscResolveResult,
            cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource list</c> and parses the returned NDJSON resource entries.
    /// </summary>
    public async Task<DscCliResult<IReadOnlyList<DscResourceListEntry>>> ResourceListAsync(
        string? filter = null,
        string? adapter = null,
        CancellationToken cancellationToken = default)
    {
        List<string> args = ["resource", "list"];
        if (!string.IsNullOrWhiteSpace(adapter))
        {
            args.Add("--adapter");
            args.Add(adapter);
        }

        args.Add("--output-format");
        args.Add("json");

        if (!string.IsNullOrWhiteSpace(filter))
        {
            args.Add(filter);
        }

        (DscProcessResult processResult, string commandLine, IReadOnlyList<string> traceLines) =
            await InvokeRawAsync(args, standardInput: null, cancellationToken).ConfigureAwait(false);

        List<DscResourceListEntry> entries = [];
        using StringReader reader = new(processResult.StandardOutput);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            try
            {
                DscResourceListEntry entry = JsonSerializer.Deserialize(line, DscCliJsonSerializerContext.Default.DscResourceListEntry)
                    ?? throw new JsonException("Deserialized null DscResourceListEntry.");
                entries.Add(entry);
            }
            catch (JsonException ex)
            {
                throw new DscCliException(
                    $"Failed to parse JSON line from '{commandLine}': {ex.Message}",
                    processResult.ExitCode,
                    commandLine,
                    processResult.StandardOutput,
                    processResult.StandardError,
                    traceLines,
                    ex);
            }
        }

        return new DscCliResult<IReadOnlyList<DscResourceListEntry>>(
            entries,
            processResult.ExitCode,
            processResult.StandardError,
            traceLines);
    }

    /// <summary>
    /// Executes <c>dsc resource schema</c> for <paramref name="resourceType"/> and returns the parsed JSON Schema.
    /// </summary>
    /// <param name="resourceType">The fully qualified DSC resource type name.</param>
    /// <param name="version">Optional version requirement passed to <c>--required-version</c> (for example, <c>1.0.0</c> or <c>^1.2</c>).</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    public async Task<DscCliResult<JsonElement>> ResourceSchemaAsync(
        string resourceType,
        string? version = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        List<string> args = ["resource", "schema", "--resource", resourceType];
        if (!string.IsNullOrWhiteSpace(version))
        {
            args.Add("--required-version");
            args.Add(version);
        }

        args.Add("--output-format");
        args.Add("json");

        (DscProcessResult processResult, string commandLine, IReadOnlyList<string> traceLines) =
            await InvokeRawAsync(args, standardInput: null, cancellationToken).ConfigureAwait(false);

        try
        {
            using JsonDocument doc = JsonDocument.Parse(processResult.StandardOutput);
            return new DscCliResult<JsonElement>(
                doc.RootElement.Clone(),
                processResult.ExitCode,
                processResult.StandardError,
                traceLines);
        }
        catch (JsonException ex)
        {
            throw new DscCliException(
                $"Failed to parse JSON schema output from '{commandLine}': {ex.Message}",
                processResult.ExitCode,
                commandLine,
                processResult.StandardOutput,
                processResult.StandardError,
                traceLines,
                ex);
        }
    }

    /// <summary>
    /// Executes <c>dsc resource get</c> for <paramref name="resourceType"/>.
    /// </summary>
    public Task<DscCliResult<DscGetResponse>> ResourceGetAsync(string resourceType)
    {
        return ResourceGetAsync(resourceType, input: null, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource get</c> for <paramref name="resourceType"/>.
    /// </summary>
    public Task<DscCliResult<DscGetResponse>> ResourceGetAsync(string resourceType, CancellationToken cancellationToken)
    {
        return ResourceGetAsync(resourceType, input: null, cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource get</c> for <paramref name="resourceType"/> with optional JSON input piped via stdin.
    /// </summary>
    public Task<DscCliResult<DscGetResponse>> ResourceGetAsync(string resourceType, JsonElement? input)
    {
        return ResourceGetAsync(resourceType, input, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource get</c> for <paramref name="resourceType"/> with optional JSON input piped via stdin.
    /// </summary>
    public Task<DscCliResult<DscGetResponse>> ResourceGetAsync(
        string resourceType,
        JsonElement? input,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        string? stdin = input is { } element ? element.GetRawText() : null;
        return InvokeJsonAsync(
            ["resource", "get", "--resource", resourceType, "--output-format", "json"],
            stdin,
            DscJsonSerializerContext.Default.DscGetResponse,
            cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource get</c> with strongly-typed <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult<DscGetResponse>> ResourceGetAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo)
    {
        return ResourceGetAsync(resourceType, input, inputTypeInfo, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource get</c> with strongly-typed <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult<DscGetResponse>> ResourceGetAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        ArgumentNullException.ThrowIfNull(inputTypeInfo);
        string stdin = JsonSerializer.Serialize(input, inputTypeInfo);
        return InvokeJsonAsync(
            ["resource", "get", "--resource", resourceType, "--output-format", "json"],
            stdin,
            DscJsonSerializerContext.Default.DscGetResponse,
            cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource test</c> for <paramref name="resourceType"/>.
    /// </summary>
    public Task<DscCliResult<DscTestResponse>> ResourceTestAsync(string resourceType)
    {
        return ResourceTestAsync(resourceType, input: null, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource test</c> for <paramref name="resourceType"/>.
    /// </summary>
    public Task<DscCliResult<DscTestResponse>> ResourceTestAsync(string resourceType, CancellationToken cancellationToken)
    {
        return ResourceTestAsync(resourceType, input: null, cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource test</c> for <paramref name="resourceType"/> with optional JSON input piped via stdin.
    /// </summary>
    public Task<DscCliResult<DscTestResponse>> ResourceTestAsync(string resourceType, JsonElement? input)
    {
        return ResourceTestAsync(resourceType, input, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource test</c> for <paramref name="resourceType"/> with optional JSON input piped via stdin.
    /// </summary>
    public Task<DscCliResult<DscTestResponse>> ResourceTestAsync(
        string resourceType,
        JsonElement? input,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        string? stdin = input is { } element ? element.GetRawText() : null;
        return InvokeJsonAsync(
            ["resource", "test", "--resource", resourceType, "--output-format", "json"],
            stdin,
            DscJsonSerializerContext.Default.DscTestResponse,
            cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource test</c> with strongly-typed <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult<DscTestResponse>> ResourceTestAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo)
    {
        return ResourceTestAsync(resourceType, input, inputTypeInfo, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource test</c> with strongly-typed <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult<DscTestResponse>> ResourceTestAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        ArgumentNullException.ThrowIfNull(inputTypeInfo);
        string stdin = JsonSerializer.Serialize(input, inputTypeInfo);
        return InvokeJsonAsync(
            ["resource", "test", "--resource", resourceType, "--output-format", "json"],
            stdin,
            DscJsonSerializerContext.Default.DscTestResponse,
            cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource set</c> for <paramref name="resourceType"/>.
    /// </summary>
    public Task<DscCliResult<DscSetResponse>> ResourceSetAsync(string resourceType, JsonElement? input)
    {
        return ResourceSetAsync(resourceType, input, whatIf: false, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource set</c> (optionally with <c>--what-if</c>) for <paramref name="resourceType"/>.
    /// </summary>
    public Task<DscCliResult<DscSetResponse>> ResourceSetAsync(string resourceType, JsonElement? input, bool whatIf)
    {
        return ResourceSetAsync(resourceType, input, whatIf, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource set</c> (optionally with <c>--what-if</c>) for <paramref name="resourceType"/>.
    /// </summary>
    public Task<DscCliResult<DscSetResponse>> ResourceSetAsync(
        string resourceType,
        JsonElement? input,
        bool whatIf,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        string? stdin = input is { } element ? element.GetRawText() : null;
        List<string> args = ["resource", "set", "--resource", resourceType];
        if (whatIf)
        {
            args.Add("--what-if");
        }

        args.Add("--output-format");
        args.Add("json");
        return InvokeJsonAsync(args, stdin, DscJsonSerializerContext.Default.DscSetResponse, cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource set</c> with strongly-typed <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult<DscSetResponse>> ResourceSetAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo)
    {
        return ResourceSetAsync(resourceType, input, inputTypeInfo, whatIf: false, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource set</c> (optionally with <c>--what-if</c>) with strongly-typed <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult<DscSetResponse>> ResourceSetAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo,
        bool whatIf)
    {
        return ResourceSetAsync(resourceType, input, inputTypeInfo, whatIf, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource set</c> with strongly-typed <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult<DscSetResponse>> ResourceSetAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo,
        bool whatIf,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        ArgumentNullException.ThrowIfNull(inputTypeInfo);
        string stdin = JsonSerializer.Serialize(input, inputTypeInfo);
        List<string> args = ["resource", "set", "--resource", resourceType];
        if (whatIf)
        {
            args.Add("--what-if");
        }

        args.Add("--output-format");
        args.Add("json");
        return InvokeJsonAsync(args, stdin, DscJsonSerializerContext.Default.DscSetResponse, cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource delete</c> for <paramref name="resourceType"/>.
    /// </summary>
    public Task<DscCliResult> ResourceDeleteAsync(string resourceType)
    {
        return ResourceDeleteAsync(resourceType, input: null, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource delete</c> for <paramref name="resourceType"/>.
    /// </summary>
    public Task<DscCliResult> ResourceDeleteAsync(string resourceType, CancellationToken cancellationToken)
    {
        return ResourceDeleteAsync(resourceType, input: null, cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource delete</c> for <paramref name="resourceType"/> with optional JSON input piped via stdin.
    /// </summary>
    public Task<DscCliResult> ResourceDeleteAsync(string resourceType, JsonElement? input)
    {
        return ResourceDeleteAsync(resourceType, input, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource delete</c> for <paramref name="resourceType"/> with optional JSON input piped via stdin.
    /// </summary>
    public async Task<DscCliResult> ResourceDeleteAsync(
        string resourceType,
        JsonElement? input,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        string? stdin = input is { } element ? element.GetRawText() : null;
        (DscProcessResult processResult, _, IReadOnlyList<string> traceLines) =
            await InvokeRawAsync(["resource", "delete", "--resource", resourceType], stdin, cancellationToken).ConfigureAwait(false);
        return new DscCliResult(processResult.ExitCode, processResult.StandardError, traceLines);
    }

    /// <summary>
    /// Executes <c>dsc resource delete</c> with strongly-typed <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult> ResourceDeleteAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo)
    {
        return ResourceDeleteAsync(resourceType, input, inputTypeInfo, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource delete</c> with strongly-typed <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public async Task<DscCliResult> ResourceDeleteAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        ArgumentNullException.ThrowIfNull(inputTypeInfo);
        string stdin = JsonSerializer.Serialize(input, inputTypeInfo);
        (DscProcessResult processResult, _, IReadOnlyList<string> traceLines) =
            await InvokeRawAsync(["resource", "delete", "--resource", resourceType], stdin, cancellationToken).ConfigureAwait(false);
        return new DscCliResult(processResult.ExitCode, processResult.StandardError, traceLines);
    }

    /// <summary>
    /// Executes <c>dsc resource export</c> for <paramref name="resourceType"/> and returns the exported configuration document.
    /// </summary>
    public Task<DscCliResult<DscConfigurationDocument>> ResourceExportAsync(string resourceType)
    {
        return ResourceExportAsync(resourceType, input: null, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource export</c> for <paramref name="resourceType"/> and returns the exported configuration document.
    /// </summary>
    public Task<DscCliResult<DscConfigurationDocument>> ResourceExportAsync(string resourceType, CancellationToken cancellationToken)
    {
        return ResourceExportAsync(resourceType, input: null, cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource export</c> for <paramref name="resourceType"/> and returns the exported configuration document.
    /// </summary>
    public Task<DscCliResult<DscConfigurationDocument>> ResourceExportAsync(string resourceType, JsonElement? input)
    {
        return ResourceExportAsync(resourceType, input, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource export</c> for <paramref name="resourceType"/> and returns the exported configuration document.
    /// </summary>
    public Task<DscCliResult<DscConfigurationDocument>> ResourceExportAsync(
        string resourceType,
        JsonElement? input,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        string? stdin = input is { } element ? element.GetRawText() : null;
        return InvokeJsonAsync(
            ["resource", "export", "--resource", resourceType, "--output-format", "json"],
            stdin,
            DscJsonSerializerContext.Default.DscConfigurationDocument,
            cancellationToken);
    }

    /// <summary>
    /// Executes <c>dsc resource export</c> with strongly-typed filter <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult<DscConfigurationDocument>> ResourceExportAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo)
    {
        return ResourceExportAsync(resourceType, input, inputTypeInfo, CancellationToken.None);
    }

    /// <summary>
    /// Executes <c>dsc resource export</c> with strongly-typed filter <paramref name="input"/> serialized via <paramref name="inputTypeInfo"/>.
    /// </summary>
    public Task<DscCliResult<DscConfigurationDocument>> ResourceExportAsync<TInput>(
        string resourceType,
        TInput input,
        JsonTypeInfo<TInput> inputTypeInfo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        ArgumentNullException.ThrowIfNull(inputTypeInfo);
        string stdin = JsonSerializer.Serialize(input, inputTypeInfo);
        return InvokeJsonAsync(
            ["resource", "export", "--resource", resourceType, "--output-format", "json"],
            stdin,
            DscJsonSerializerContext.Default.DscConfigurationDocument,
            cancellationToken);
    }

    private async Task<DscCliResult<T>> InvokeJsonAsync<T>(
        IReadOnlyList<string> subcommandArgs,
        string? standardInput,
        JsonTypeInfo<T> resultTypeInfo,
        CancellationToken cancellationToken)
    {
        (DscProcessResult processResult, string commandLine, IReadOnlyList<string> traceLines) =
            await InvokeRawAsync(subcommandArgs, standardInput, cancellationToken).ConfigureAwait(false);

        try
        {
            T value = JsonSerializer.Deserialize(processResult.StandardOutput, resultTypeInfo)
                ?? throw new JsonException($"Command '{commandLine}' returned JSON null for '{typeof(T).Name}'.");

            return new DscCliResult<T>(value, processResult.ExitCode, processResult.StandardError, traceLines);
        }
        catch (JsonException ex)
        {
            throw new DscCliException(
                $"Failed to deserialize JSON output from '{commandLine}' as {typeof(T).Name}: {ex.Message}",
                processResult.ExitCode,
                commandLine,
                processResult.StandardOutput,
                processResult.StandardError,
                traceLines,
                ex);
        }
    }

    private async Task<(DscProcessResult Result, string CommandLine, IReadOnlyList<string> TraceLines)> InvokeRawAsync(
        IReadOnlyList<string> subcommandArgs,
        string? standardInput,
        CancellationToken cancellationToken)
    {
        List<string> fullArgs = [];
        if (_options.TraceLevel is { } level)
        {
            fullArgs.Add("--trace-level");
            fullArgs.Add(FormatTraceLevel(level));
        }

        foreach (string arg in subcommandArgs)
        {
            fullArgs.Add(arg);
        }

        if (standardInput is not null)
        {
            fullArgs.Add("--file");
            fullArgs.Add("-");
        }

        DscProcessRequest request = new()
        {
            ExecutablePath = _options.ExecutablePath,
            Arguments = fullArgs,
            StandardInput = standardInput,
            WorkingDirectory = _options.WorkingDirectory,
            EnvironmentVariables = _options.EnvironmentVariables
        };

        string commandLine = $"{_options.ExecutablePath} {string.Join(' ', fullArgs)}";
        DscProcessResult result = await _processRunner.RunAsync(request, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<string> traceLines = SplitTraceLines(result.StandardError);

        if (result.ExitCode != 0)
        {
            string summary = traceLines.Count > 0 ? traceLines[^1] : $"Exited with code {result.ExitCode}.";
            throw new DscCliException(
                $"Command '{commandLine}' failed with exit code {result.ExitCode}: {summary}",
                result.ExitCode,
                commandLine,
                result.StandardOutput,
                result.StandardError,
                traceLines);
        }

        return (result, commandLine, traceLines);
    }

    private static string FormatTraceLevel(DscTraceLevel level)
    {
        return level switch
        {
            DscTraceLevel.Error => "error",
            DscTraceLevel.Warn => "warn",
            DscTraceLevel.Info => "info",
            DscTraceLevel.Debug => "debug",
            DscTraceLevel.Trace => "trace",
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, null)
        };
    }

    private static IReadOnlyList<string> SplitTraceLines(string stderr)
    {
        if (string.IsNullOrEmpty(stderr))
        {
            return [];
        }

        List<string> lines = [];
        using StringReader reader = new(stderr);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                lines.Add(line);
            }
        }

        return lines;
    }
}