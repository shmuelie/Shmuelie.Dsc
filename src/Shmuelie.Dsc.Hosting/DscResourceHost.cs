using System.Text.Json;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Server;

namespace Shmuelie.Dsc.Hosting;

/// <summary>
/// Controls which DSC v3 transport declarations are emitted by <see cref="DscResourceHost.CreateManifest(IDscResourceHandler, DscManifestTransport)"/>.
/// </summary>
public enum DscManifestTransport
{
    /// <summary>
    /// Emits both CLI command methods and the persistent JSON-RPC 2.0 transport declaration (requires DSC 3.4+).
    /// </summary>
    Both = 0,

    /// <summary>
    /// Emits only CLI command methods (omitting <c>jsonrpc</c> and <c>supportsWhatIf</c>; default, compatible with DSC 3.3+).
    /// </summary>
    Cli = 1,

    /// <summary>
    /// Emits the persistent JSON-RPC 2.0 transport declaration with capability metadata (omitting CLI command lines; requires DSC 3.4+).
    /// </summary>
    JsonRpc = 2
}

/// <summary>
/// Builds a dual-transport (CLI and JSON-RPC 2.0) <see cref="DscResourceHost"/>.
/// </summary>
public sealed class DscResourceHostBuilder
{
    private readonly List<IDscResourceHandler> _handlers = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="DscResourceHostBuilder"/> class.
    /// </summary>
    public DscResourceHostBuilder(string executableName, string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executableName);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ExecutableName = executableName;
        Version = version;
    }

    /// <summary>Gets the executable / tool command name embedded in generated manifests.</summary>
    public string ExecutableName { get; }

    /// <summary>Gets the semantic version embedded in generated manifests and <c>--version</c> output.</summary>
    public string Version { get; }

    /// <summary>Gets or sets an optional summary displayed by <c>--help</c>.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Registers an <see cref="IDscResourceHandler"/> with the host.
    /// </summary>
    public DscResourceHostBuilder AddResource(IDscResourceHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentException.ThrowIfNullOrWhiteSpace(handler.ResourceType);
        ArgumentException.ThrowIfNullOrWhiteSpace(handler.CommandName);

        foreach (IDscResourceHandler existing in _handlers)
        {
            if (string.Equals(existing.ResourceType, handler.ResourceType, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Duplicate resource type '{handler.ResourceType}'.");
            }

            if (string.Equals(existing.CommandName, handler.CommandName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Duplicate resource command name '{handler.CommandName}'.");
            }
        }

        _handlers.Add(handler);
        return this;
    }

    /// <summary>
    /// Builds the configured <see cref="DscResourceHost"/>.
    /// </summary>
    public DscResourceHost Build()
    {
        if (_handlers.Count == 0)
        {
            throw new InvalidOperationException("At least one IDscResourceHandler must be registered.");
        }

        return new DscResourceHost(ExecutableName, Version, Description, [.. _handlers]);
    }
}

/// <summary>
/// Hosts one or more <see cref="IDscResourceHandler"/> instances over both the DSC v3 CLI
/// (<c>&lt;resource&gt; get|test|set|schema</c>) and persistent newline-delimited JSON-RPC 2.0 (<c>rpc</c>).
/// </summary>
public sealed class DscResourceHost
{
    /// <summary>
    /// Canonical JSON Schema URI for single DSC v3 resource manifests.
    /// </summary>
    public const string ResourceManifestSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/resource/manifest.json";

    private static readonly IReadOnlyDictionary<string, string> StandardExitCodes =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["0"] = "Success",
            ["1"] = "Resource execution error",
            ["2"] = "Invalid arguments or JSON input",
            ["3"] = "Unsupported operation or platform"
        };

    private readonly IReadOnlyList<IDscResourceHandler> _handlers;
    private readonly Dictionary<string, IDscResourceHandler> _byCommand;
    private readonly Dictionary<string, IDscResourceHandler> _byType;

    internal DscResourceHost(
        string executableName,
        string version,
        string? description,
        IReadOnlyList<IDscResourceHandler> handlers)
    {
        ExecutableName = executableName;
        Version = version;
        Description = description;
        _handlers = handlers;
        _byCommand = new Dictionary<string, IDscResourceHandler>(StringComparer.OrdinalIgnoreCase);
        _byType = new Dictionary<string, IDscResourceHandler>(StringComparer.OrdinalIgnoreCase);
        foreach (IDscResourceHandler h in handlers)
        {
            _byCommand[h.CommandName] = h;
            _byType[h.ResourceType] = h;
        }
    }

    /// <summary>Gets the executable / tool command name.</summary>
    public string ExecutableName { get; }

    /// <summary>Gets the semantic version of the host.</summary>
    public string Version { get; }

    /// <summary>Gets the optional host description.</summary>
    public string? Description { get; }

    /// <summary>Gets all registered resource handlers.</summary>
    public IReadOnlyList<IDscResourceHandler> Resources => _handlers;

    /// <summary>
    /// Generates a DSC v3 <see cref="DscResourceManifest"/> for <paramref name="handler"/> using the default CLI transport (<see cref="DscManifestTransport.Cli"/>, compatible with DSC 3.3+).
    /// Pass <see cref="DscManifestTransport.Both"/> or <see cref="DscManifestTransport.JsonRpc"/> to opt into DSC 3.4+ JSON-RPC transport declarations.
    /// </summary>
    public DscResourceManifest CreateManifest(IDscResourceHandler handler)
    {
        return CreateManifest(handler, DscManifestTransport.Cli);
    }

    /// <summary>
    /// Generates a DSC v3 <see cref="DscResourceManifest"/> for <paramref name="handler"/> using the specified <paramref name="transport"/> mode.
    /// </summary>
    public DscResourceManifest CreateManifest(IDscResourceHandler handler, DscManifestTransport transport)
    {
        ArgumentNullException.ThrowIfNull(handler);
        string cmd = handler.CommandName;
        DscResourceCapabilities caps = handler.Capabilities;
        bool includeCli = transport is DscManifestTransport.Both or DscManifestTransport.Cli;
        bool includeJsonRpc = transport is DscManifestTransport.Both or DscManifestTransport.JsonRpc;
        bool supportsWhatIf = caps.HasFlag(DscResourceCapabilities.WhatIf);

        List<DscCommandArgument>? setArgs = null;
        if (includeCli)
        {
            setArgs = [new DscStringCommandArgument(cmd), new DscStringCommandArgument("set")];
            if (supportsWhatIf)
            {
                setArgs.Add(new DscWhatIfCommandArgument("--what-if"));
            }
        }

        return new DscResourceManifest
        {
            Schema = ResourceManifestSchemaUri,
            Type = handler.ResourceType,
            Version = Version,
            Description = handler.Description,
            Kind = DscResourceKind.Resource,
            Tags = handler.Tags.Count > 0 ? handler.Tags : null,
            JsonRpc = includeJsonRpc
                ? new DscResourceJsonRpc
                {
                    Executable = ExecutableName,
                    Args = ["rpc"],
                    InitializeTimeoutMs = 5000,
                    ShutdownTimeoutMs = 2000
                }
                : null,
            Get = caps.HasFlag(DscResourceCapabilities.Get)
                ? new DscResourceGetMethod
                {
                    Executable = includeCli ? ExecutableName : null,
                    Args = includeCli ? [new DscStringCommandArgument(cmd), new DscStringCommandArgument("get")] : null,
                    Input = includeCli ? DscInputKind.Stdin : null
                }
                : null,
            Test = caps.HasFlag(DscResourceCapabilities.Test)
                ? new DscResourceTestMethod
                {
                    Executable = includeCli ? ExecutableName : null,
                    Args = includeCli ? [new DscStringCommandArgument(cmd), new DscStringCommandArgument("test")] : null,
                    Input = includeCli ? DscInputKind.Stdin : null,
                    Return = DscReturnKind.StateAndDiff
                }
                : null,
            Set = caps.HasFlag(DscResourceCapabilities.Set)
                ? new DscResourceSetMethod
                {
                    Executable = includeCli ? ExecutableName : null,
                    Args = setArgs,
                    Input = includeCli ? DscInputKind.Stdin : null,
                    ImplementsPretest = handler.ImplementsPretest,
                    HandlesExist = handler.HandlesExist ? true : null,
                    Return = DscReturnKind.StateAndDiff,
                    WhatIfReturns = supportsWhatIf ? DscReturnKind.StateAndDiff : null,
                    SupportsWhatIf = includeJsonRpc && supportsWhatIf ? true : null
                }
                : null,
            Delete = caps.HasFlag(DscResourceCapabilities.Delete)
                ? new DscResourceDeleteMethod
                {
                    Executable = includeCli ? ExecutableName : null,
                    Args = includeCli ? [new DscStringCommandArgument(cmd), new DscStringCommandArgument("delete")] : null,
                    Input = includeCli ? DscInputKind.Stdin : null
                }
                : null,
            Export = caps.HasFlag(DscResourceCapabilities.Export)
                ? new DscResourceExportMethod
                {
                    Executable = includeCli ? ExecutableName : null,
                    Args = includeCli ? [new DscStringCommandArgument(cmd), new DscStringCommandArgument("export")] : null,
                    Input = includeCli ? DscInputKind.Stdin : null
                }
                : null,
            ResourceSchema = new DscResourceSchema
            {
                Command = new DscResourceSchemaCommand
                {
                    Executable = ExecutableName,
                    Args = [new DscStringCommandArgument(cmd), new DscStringCommandArgument("schema")]
                }
            },
            ExitCodes = StandardExitCodes
        };
    }

    /// <summary>
    /// Generates a <see cref="DscResourceManifestList"/> containing manifests for all registered resources using the default CLI transport (<see cref="DscManifestTransport.Cli"/>, compatible with DSC 3.3+).
    /// </summary>
    public DscResourceManifestList CreateManifestList()
    {
        return CreateManifestList(DscManifestTransport.Cli);
    }

    /// <summary>
    /// Generates a <see cref="DscResourceManifestList"/> containing manifests for all registered resources using the specified <paramref name="transport"/> mode.
    /// </summary>
    public DscResourceManifestList CreateManifestList(DscManifestTransport transport)
    {
        List<DscResourceManifest> manifests = new(_handlers.Count);
        foreach (IDscResourceHandler handler in _handlers)
        {
            manifests.Add(CreateManifest(handler, transport));
        }

        return new DscResourceManifestList { Resources = manifests };
    }

    /// <summary>
    /// Creates a <see cref="DscJsonRpcServer"/> wired with all registered resource handlers.
    /// </summary>
    public DscJsonRpcServer CreateJsonRpcServer()
    {
        List<IDscResourceRpcHandler> rpcHandlers = new(_handlers.Count);
        foreach (IDscResourceHandler handler in _handlers)
        {
            rpcHandlers.Add(new ResourceRpcAdapter(handler));
        }

        return new DscJsonRpcServer(rpcHandlers);
    }

    /// <summary>
    /// Runs the host against standard console streams (<see cref="Console.In"/>, <see cref="Console.Out"/>, <see cref="Console.Error"/>).
    /// </summary>
    public Task<int> RunAsync(string[] args)
    {
        return RunAsync(args, Console.In, Console.Out, Console.Error, CancellationToken.None);
    }

    /// <summary>
    /// Runs the host against standard console streams with cancellation support.
    /// </summary>
    public Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        return RunAsync(args, Console.In, Console.Out, Console.Error, cancellationToken);
    }

    /// <summary>
    /// Runs the host against explicit <paramref name="stdin"/>, <paramref name="stdout"/>, and <paramref name="stderr"/> streams.
    /// </summary>
    public async Task<int> RunAsync(
        string[] args,
        TextReader stdin,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdin);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        if (args.Length == 0 || IsHelpArg(args[0]))
        {
            await WriteHelpAsync(stdout).ConfigureAwait(false);
            return DscHostExitCodes.Success;
        }

        if (string.Equals(args[0], "--version", StringComparison.OrdinalIgnoreCase))
        {
            await stdout.WriteLineAsync(Version).ConfigureAwait(false);
            return DscHostExitCodes.Success;
        }

        if (string.Equals(args[0], "rpc", StringComparison.OrdinalIgnoreCase)
            || string.Equals(args[0], "--jsonrpc", StringComparison.OrdinalIgnoreCase))
        {
            DscJsonRpcServer server = CreateJsonRpcServer();
            await server.ServeAsync(stdin, stdout, cancellationToken).ConfigureAwait(false);
            return DscHostExitCodes.Success;
        }

        if (string.Equals(args[0], "manifest", StringComparison.OrdinalIgnoreCase))
        {
            return await RunManifestCommandAsync(args, stdout, stderr).ConfigureAwait(false);
        }

        if (!_byCommand.TryGetValue(args[0], out IDscResourceHandler? handler)
            && !_byType.TryGetValue(args[0], out handler))
        {
            await stderr.WriteLineAsync($"Unknown command or resource '{args[0]}'. Run '{ExecutableName} --help' for usage.").ConfigureAwait(false);
            return DscHostExitCodes.InvalidInput;
        }

        if (args.Length < 2 || IsHelpArg(args[1]))
        {
            await stdout.WriteLineAsync($"Usage: {ExecutableName} {handler.CommandName} <get|test|set [--what-if]|delete|export|schema>").ConfigureAwait(false);
            return DscHostExitCodes.Success;
        }

        string operation = args[1];
        if (string.Equals(operation, "schema", StringComparison.OrdinalIgnoreCase))
        {
            await stdout.WriteLineAsync(handler.JsonSchemaText).ConfigureAwait(false);
            return DscHostExitCodes.Success;
        }

        bool whatIf = false;
        for (int i = 2; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--what-if", StringComparison.OrdinalIgnoreCase))
            {
                whatIf = true;
            }
            else
            {
                await WriteCliTraceLineAsync(stderr, DscMessageLevel.Error, FormatResourceMessage(handler.ResourceType, $"Unknown option '{args[i]}'.")).ConfigureAwait(false);
                return DscHostExitCodes.InvalidInput;
            }
        }

        try
        {
            DscExecutionKind executionKind = whatIf ? DscExecutionKind.WhatIf : DscExecutionKind.Actual;
            DscResourceContext context = CreateCliContext(handler.ResourceType, executionKind, stderr);

            if (string.Equals(operation, "get", StringComparison.OrdinalIgnoreCase))
            {
                JsonElement? input = await ReadInputJsonAsync(stdin, cancellationToken).ConfigureAwait(false);
                DscGetResponse response = await handler.GetAsync(input, context, cancellationToken).ConfigureAwait(false);
                await stdout.WriteLineAsync(response.ActualState.GetRawText()).ConfigureAwait(false);
                return DscHostExitCodes.Success;
            }

            if (string.Equals(operation, "test", StringComparison.OrdinalIgnoreCase))
            {
                JsonElement? input = await ReadInputJsonAsync(stdin, cancellationToken).ConfigureAwait(false);
                DscTestResponse response = await handler.TestAsync(input, context, cancellationToken).ConfigureAwait(false);
                await stdout.WriteLineAsync(response.ActualState.GetRawText()).ConfigureAwait(false);
                await stdout.WriteLineAsync(JsonSerializer.Serialize(response.DifferingProperties, DscHostingInternalJsonContext.Default.IReadOnlyListString)).ConfigureAwait(false);
                return DscHostExitCodes.Success;
            }

            if (string.Equals(operation, "set", StringComparison.OrdinalIgnoreCase))
            {
                JsonElement? input = await ReadInputJsonAsync(stdin, cancellationToken).ConfigureAwait(false);
                DscSetResponse response = await handler.SetAsync(input, context, cancellationToken).ConfigureAwait(false);
                await stdout.WriteLineAsync(response.AfterState.GetRawText()).ConfigureAwait(false);
                await stdout.WriteLineAsync(JsonSerializer.Serialize(response.ChangedProperties ?? [], DscHostingInternalJsonContext.Default.IReadOnlyListString)).ConfigureAwait(false);
                return DscHostExitCodes.Success;
            }

            if (string.Equals(operation, "delete", StringComparison.OrdinalIgnoreCase))
            {
                JsonElement? input = await ReadInputJsonAsync(stdin, cancellationToken).ConfigureAwait(false);
                await handler.DeleteAsync(input, context, cancellationToken).ConfigureAwait(false);
                return DscHostExitCodes.Success;
            }

            if (string.Equals(operation, "export", StringComparison.OrdinalIgnoreCase))
            {
                JsonElement? input = await ReadOptionalInputJsonAsync(stdin, cancellationToken).ConfigureAwait(false);
                DscConfigurationDocument doc = await handler.ExportAsync(input, context, cancellationToken).ConfigureAwait(false);
                foreach (DscConfigurationResource resource in doc.Resources)
                {
                    if (resource.Properties is { } props)
                    {
                        await stdout.WriteLineAsync(props.GetRawText()).ConfigureAwait(false);
                    }
                }

                return DscHostExitCodes.Success;
            }

            await WriteCliTraceLineAsync(stderr, DscMessageLevel.Error, FormatResourceMessage(handler.ResourceType, $"Unknown operation '{operation}' for resource '{handler.ResourceType}'.")).ConfigureAwait(false);
            return DscHostExitCodes.InvalidInput;
        }
        catch (DscResourceInputException ex)
        {
            await WriteCliTraceLineAsync(stderr, DscMessageLevel.Error, FormatResourceMessage(handler.ResourceType, ex.Message)).ConfigureAwait(false);
            return DscHostExitCodes.InvalidInput;
        }
        catch (DscResourceUnsupportedException ex)
        {
            await WriteCliTraceLineAsync(stderr, DscMessageLevel.Error, FormatResourceMessage(handler.ResourceType, ex.Message)).ConfigureAwait(false);
            return DscHostExitCodes.Unsupported;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await WriteCliTraceLineAsync(stderr, DscMessageLevel.Error, FormatResourceMessage(handler.ResourceType, ex.Message)).ConfigureAwait(false);
            return DscHostExitCodes.Error;
        }
    }

    private async Task<int> RunManifestCommandAsync(string[] args, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length < 2 || IsHelpArg(args[1]))
        {
            await stdout.WriteLineAsync($"Usage: {ExecutableName} manifest <list|print [--resource <name>] [--transport <cli|both|jsonrpc>|--cli-only]|export --dir <path> [--bundle] [--transport <cli|both|jsonrpc>|--cli-only]>").ConfigureAwait(false);
            return DscHostExitCodes.Success;
        }

        string sub = args[1];
        if (string.Equals(sub, "list", StringComparison.OrdinalIgnoreCase))
        {
            foreach (IDscResourceHandler handler in _handlers)
            {
                await stdout.WriteLineAsync($"{handler.ResourceType}\t{handler.CommandName}").ConfigureAwait(false);
            }

            return DscHostExitCodes.Success;
        }

        if (string.Equals(sub, "print", StringComparison.OrdinalIgnoreCase))
        {
            string? resourceFilter = null;
            DscManifestTransport transport = DscManifestTransport.Cli;
            for (int i = 2; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--resource", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    resourceFilter = args[++i];
                }
                else if (string.Equals(args[i], "--cli-only", StringComparison.OrdinalIgnoreCase))
                {
                    transport = DscManifestTransport.Cli;
                }
                else if (string.Equals(args[i], "--transport", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (!TryParseManifestTransport(args[++i], out transport))
                    {
                        await stderr.WriteLineAsync($"Invalid transport '{args[i]}'. Expected 'cli', 'both', or 'jsonrpc'.").ConfigureAwait(false);
                        return DscHostExitCodes.InvalidInput;
                    }
                }
                else
                {
                    await stderr.WriteLineAsync($"Unknown option '{args[i]}'.").ConfigureAwait(false);
                    return DscHostExitCodes.InvalidInput;
                }
            }

            if (resourceFilter is not null)
            {
                if (!_byCommand.TryGetValue(resourceFilter, out IDscResourceHandler? h)
                    && !_byType.TryGetValue(resourceFilter, out h))
                {
                    await stderr.WriteLineAsync($"Unknown resource '{resourceFilter}'.").ConfigureAwait(false);
                    return DscHostExitCodes.InvalidInput;
                }

                string singleJson = JsonSerializer.Serialize(CreateManifest(h, transport), DscJsonSerializerContext.Default.DscResourceManifest);
                await stdout.WriteLineAsync(singleJson).ConfigureAwait(false);
                return DscHostExitCodes.Success;
            }

            string bundleJson = JsonSerializer.Serialize(CreateManifestList(transport), DscJsonSerializerContext.Default.DscResourceManifestList);
            await stdout.WriteLineAsync(bundleJson).ConfigureAwait(false);
            return DscHostExitCodes.Success;
        }

        if (string.Equals(sub, "export", StringComparison.OrdinalIgnoreCase))
        {
            string? dir = null;
            bool bundle = false;
            DscManifestTransport transport = DscManifestTransport.Cli;
            for (int i = 2; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    dir = args[++i];
                }
                else if (string.Equals(args[i], "--bundle", StringComparison.OrdinalIgnoreCase))
                {
                    bundle = true;
                }
                else if (string.Equals(args[i], "--cli-only", StringComparison.OrdinalIgnoreCase))
                {
                    transport = DscManifestTransport.Cli;
                }
                else if (string.Equals(args[i], "--transport", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (!TryParseManifestTransport(args[++i], out transport))
                    {
                        await stderr.WriteLineAsync($"Invalid transport '{args[i]}'. Expected 'cli', 'both', or 'jsonrpc'.").ConfigureAwait(false);
                        return DscHostExitCodes.InvalidInput;
                    }
                }
                else
                {
                    await stderr.WriteLineAsync($"Unknown option '{args[i]}'.").ConfigureAwait(false);
                    return DscHostExitCodes.InvalidInput;
                }
            }

            if (string.IsNullOrWhiteSpace(dir))
            {
                await stderr.WriteLineAsync("Option '--dir <path>' is required for 'manifest export'.").ConfigureAwait(false);
                return DscHostExitCodes.InvalidInput;
            }

            Directory.CreateDirectory(dir);
            if (bundle)
            {
                string bundlePath = Path.Combine(dir, $"{ExecutableName}.dsc.manifests.json");
                string json = JsonSerializer.Serialize(CreateManifestList(transport), DscJsonSerializerContext.Default.DscResourceManifestList);
                DscFileUtilities.WriteAllTextUtf8NoBomAtomic(bundlePath, json + "\n");
                await stdout.WriteLineAsync(bundlePath).ConfigureAwait(false);
            }
            else
            {
                foreach (IDscResourceHandler handler in _handlers)
                {
                    string filePath = Path.Combine(dir, $"{ExecutableName}.{handler.CommandName}.dsc.resource.json");
                    string json = JsonSerializer.Serialize(CreateManifest(handler, transport), DscJsonSerializerContext.Default.DscResourceManifest);
                    DscFileUtilities.WriteAllTextUtf8NoBomAtomic(filePath, json + "\n");
                    await stdout.WriteLineAsync(filePath).ConfigureAwait(false);
                }
            }

            return DscHostExitCodes.Success;
        }

        await stderr.WriteLineAsync($"Unknown manifest subcommand '{sub}'.").ConfigureAwait(false);
        return DscHostExitCodes.InvalidInput;
    }

    private static bool TryParseManifestTransport(string value, out DscManifestTransport transport)
    {
        if (string.Equals(value, "both", StringComparison.OrdinalIgnoreCase))
        {
            transport = DscManifestTransport.Both;
            return true;
        }

        if (string.Equals(value, "cli", StringComparison.OrdinalIgnoreCase))
        {
            transport = DscManifestTransport.Cli;
            return true;
        }

        if (string.Equals(value, "jsonrpc", StringComparison.OrdinalIgnoreCase))
        {
            transport = DscManifestTransport.JsonRpc;
            return true;
        }

        transport = DscManifestTransport.Cli;
        return false;
    }

    private async Task WriteHelpAsync(TextWriter stdout)
    {
        await stdout.WriteLineAsync($"{ExecutableName} {Version}").ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(Description))
        {
            await stdout.WriteLineAsync(Description).ConfigureAwait(false);
        }

        await stdout.WriteLineAsync().ConfigureAwait(false);
        await stdout.WriteLineAsync("Usage:").ConfigureAwait(false);
        await stdout.WriteLineAsync($"  {ExecutableName} <resource> <get|test|set [--what-if]|delete|export|schema>").ConfigureAwait(false);
        await stdout.WriteLineAsync($"  {ExecutableName} rpc").ConfigureAwait(false);
        await stdout.WriteLineAsync($"  {ExecutableName} manifest <list|print [--resource <name>] [--transport <cli|both|jsonrpc>|--cli-only]|export --dir <path> [--bundle] [--transport <cli|both|jsonrpc>|--cli-only]>").ConfigureAwait(false);
        await stdout.WriteLineAsync().ConfigureAwait(false);
        await stdout.WriteLineAsync("Resources:").ConfigureAwait(false);
        foreach (IDscResourceHandler h in _handlers)
        {
            await stdout.WriteLineAsync($"  {h.CommandName,-22} {h.ResourceType} - {h.Description}").ConfigureAwait(false);
        }
    }

    private static DscResourceContext CreateCliContext(string resourceType, DscExecutionKind executionKind, TextWriter stderr)
    {
        return new DscResourceContext(
            resourceType,
            executionKind,
            (level, message, _) => WriteCliTraceLineAsync(stderr, level, FormatResourceMessage(resourceType, message)),
            (activity, percent, _) =>
            {
                string msg = percent.HasValue ? $"{activity} ({percent.Value}%)" : activity;
                return WriteCliTraceLineAsync(stderr, DscMessageLevel.Information, FormatResourceMessage(resourceType, msg));
            });
    }

    private static string FormatResourceMessage(string resourceType, string message) =>
        $"[{resourceType}] {message}";

    private static Task WriteCliTraceLineAsync(TextWriter stderr, DscMessageLevel level, string message)
    {
        string line = JsonSerializer.Serialize(
            DscCliTraceLine.FromLevel(level, message),
            DscHostingInternalJsonContext.Default.DscCliTraceLine);
        return stderr.WriteLineAsync(line);
    }

    private static async Task<JsonElement?> ReadInputJsonAsync(TextReader stdin, CancellationToken cancellationToken)
    {
        string raw = await stdin.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new DscResourceInputException("Expected JSON object input on stdin.");
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(raw);
            return doc.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            throw new DscResourceInputException($"Failed to parse JSON input from stdin: {ex.Message}", ex);
        }
    }

    private static async Task<JsonElement?> ReadOptionalInputJsonAsync(TextReader stdin, CancellationToken cancellationToken)
    {
        string raw = await stdin.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(raw);
            return doc.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            throw new DscResourceInputException($"Failed to parse JSON input from stdin: {ex.Message}", ex);
        }
    }

    private static bool IsHelpArg(string arg)
    {
        return string.Equals(arg, "--help", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arg, "-h", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arg, "help", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ResourceRpcAdapter(IDscResourceHandler inner) : IDscResourceRpcHandler
    {
        public string ResourceType => inner.ResourceType;

        public Task<DscGetResponse> GetAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            return InvokeAsync(() => inner.GetAsync(properties, WrapContext(context), cancellationToken));
        }

        public Task<DscTestResponse> TestAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            return InvokeAsync(() => inner.TestAsync(properties, WrapContext(context), cancellationToken));
        }

        public Task<DscSetResponse> SetAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            return InvokeAsync(() => inner.SetAsync(properties, WrapContext(context), cancellationToken));
        }

        public async Task DeleteAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            try
            {
                await inner.DeleteAsync(properties, WrapContext(context), cancellationToken).ConfigureAwait(false);
            }
            catch (DscResourceInputException ex)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, ex.Message);
            }
            catch (DscResourceUnsupportedException ex)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.MethodNotFound, ex.Message);
            }
        }

        public Task<DscConfigurationDocument> ExportAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            return InvokeAsync(() => inner.ExportAsync(properties, WrapContext(context), cancellationToken));
        }

        public Task<JsonElement> SchemaAsync(DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            using JsonDocument doc = JsonDocument.Parse(inner.JsonSchemaText);
            return Task.FromResult(doc.RootElement.Clone());
        }

        private static DscResourceContext WrapContext(DscResourceRpcContext rpc)
        {
            return new DscResourceContext(
                rpc.ResourceType,
                rpc.ExecutionType,
                (level, message, ct) => rpc.EmitTraceAsync(level, message, ct),
                (activity, percent, ct) => rpc.EmitProgressAsync(activity, percent, ct));
        }

        private static async Task<T> InvokeAsync<T>(Func<Task<T>> action)
        {
            try
            {
                return await action().ConfigureAwait(false);
            }
            catch (DscResourceInputException ex)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.InvalidParams, ex.Message);
            }
            catch (DscResourceUnsupportedException ex)
            {
                throw new DscJsonRpcHandlerException(DscJsonRpcErrorCodes.MethodNotFound, ex.Message);
            }
        }
    }
}