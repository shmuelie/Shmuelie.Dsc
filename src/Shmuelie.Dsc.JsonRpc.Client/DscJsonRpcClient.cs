using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.JsonRpc.Client;

/// <summary>
/// NativeAOT-compatible JSON-RPC 2.0 client communicating with DSC v3 JSON-RPC resource hosts and tooling servers
/// over newline-delimited UTF-8 streams or spawned stdio processes.
/// </summary>
public sealed class DscJsonRpcClient : IAsyncDisposable
{
    private readonly TextReader _reader;
    private readonly TextWriter _writer;
    private readonly bool _ownsStreams;
    private readonly Process? _process;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> _pending = new();
    private readonly CancellationTokenSource _readerCts = new();
    private readonly Task _readerTask;
    private long _nextId;
    private int _disposed;

    /// <summary>
    /// Initializes a new <see cref="DscJsonRpcClient"/> over a pair of duplex streams.
    /// </summary>
    /// <param name="input">Stream from which JSON-RPC responses and notifications are read.</param>
    /// <param name="output">Stream to which JSON-RPC requests and notifications are written.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the underlying streams open on dispose.</param>
    public DscJsonRpcClient(Stream input, Stream output, bool leaveOpen = true)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        _reader = new StreamReader(input, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true, leaveOpen: leaveOpen);
        _writer = new StreamWriter(output, new UTF8Encoding(false), leaveOpen: leaveOpen) { NewLine = "\n" };
        _ownsStreams = true;
        _readerTask = Task.Run(ReadLoopAsync);
    }

    private DscJsonRpcClient(Process process)
    {
        _process = process;
        _reader = process.StandardOutput;
        _writer = process.StandardInput;
        _ownsStreams = false;
        _readerTask = Task.Run(ReadLoopAsync);
    }

    /// <summary>
    /// Raised whenever the remote server emits a JSON-RPC notification (for example <c>notifications/trace</c> or <c>notifications/progress</c>).
    /// </summary>
    public event Action<DscJsonRpcNotification>? NotificationReceived;

    /// <summary>
    /// Spawns a stdio JSON-RPC host process and returns a connected <see cref="DscJsonRpcClient"/>.
    /// </summary>
    public static DscJsonRpcClient StartProcess(
        string executablePath,
        IReadOnlyList<string>? arguments = null,
        string? workingDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        ProcessStartInfo startInfo = new()
        {
            FileName = executablePath,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = new UTF8Encoding(false),
            CreateNoWindow = true
        };

        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        if (arguments is not null)
        {
            foreach (string arg in arguments)
            {
                startInfo.ArgumentList.Add(arg);
            }
        }

        Process process = new() { StartInfo = startInfo };
        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException($"Failed to start JSON-RPC process '{executablePath}'.");
        }

        return new DscJsonRpcClient(process);
    }

    /// <summary>
    /// Performs the DSC JSON-RPC <c>initialize</c> handshake negotiating protocol version <c>1</c>.
    /// </summary>
    public Task<DscClientInitializeResult> InitializeAsync(
        IReadOnlyList<int>? protocolVersions = null,
        CancellationToken cancellationToken = default)
    {
        ClientInitializeParams parameters = new()
        {
            ProtocolVersions = protocolVersions ?? [1]
        };

        return SendRequestAsync(
            "initialize",
            parameters,
            DscJsonRpcClientWireJsonContext.Default.ClientInitializeParams,
            DscJsonRpcClientJsonContext.Default.DscClientInitializeResult,
            cancellationToken);
    }

    /// <summary>
    /// Sends the <c>shutdown</c> request to transition the server into the shutdown state.
    /// </summary>
    public async Task ShutdownAsync(CancellationToken cancellationToken = default)
    {
        _ = await SendRawRequestAsync("shutdown", null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends the <c>exit</c> notification instructing the server loop to terminate.
    /// </summary>
    public Task ExitAsync(CancellationToken cancellationToken = default)
    {
        return SendNotificationAsync("exit", null, cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>get</c>.
    /// </summary>
    public Task<DscGetResponse> ResourceGetAsync(string resourceType)
    {
        return ResourceGetAsync(resourceType, properties: null, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>get</c>.
    /// </summary>
    public Task<DscGetResponse> ResourceGetAsync(string resourceType, CancellationToken cancellationToken)
    {
        return ResourceGetAsync(resourceType, properties: null, cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>get</c>.
    /// </summary>
    public Task<DscGetResponse> ResourceGetAsync(string resourceType, JsonElement? properties)
    {
        return ResourceGetAsync(resourceType, properties, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>get</c>.
    /// </summary>
    public Task<DscGetResponse> ResourceGetAsync(
        string resourceType,
        JsonElement? properties,
        CancellationToken cancellationToken)
    {
        return InvokeResourceAsync(
            "get",
            resourceType,
            properties,
            DscExecutionKind.Actual,
            DscJsonSerializerContext.Default.DscGetResponse,
            cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>get</c> using strongly-typed properties.
    /// </summary>
    public Task<DscGetResponse> ResourceGetAsync<TProperties>(
        string resourceType,
        TProperties properties,
        JsonTypeInfo<TProperties> propertiesTypeInfo)
    {
        return ResourceGetAsync(resourceType, properties, propertiesTypeInfo, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>get</c> using strongly-typed properties.
    /// </summary>
    public Task<DscGetResponse> ResourceGetAsync<TProperties>(
        string resourceType,
        TProperties properties,
        JsonTypeInfo<TProperties> propertiesTypeInfo,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(propertiesTypeInfo);
        JsonElement element = JsonSerializer.SerializeToElement(properties, propertiesTypeInfo);
        return ResourceGetAsync(resourceType, element, cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>test</c>.
    /// </summary>
    public Task<DscTestResponse> ResourceTestAsync(string resourceType)
    {
        return ResourceTestAsync(resourceType, properties: null, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>test</c>.
    /// </summary>
    public Task<DscTestResponse> ResourceTestAsync(string resourceType, CancellationToken cancellationToken)
    {
        return ResourceTestAsync(resourceType, properties: null, cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>test</c>.
    /// </summary>
    public Task<DscTestResponse> ResourceTestAsync(string resourceType, JsonElement? properties)
    {
        return ResourceTestAsync(resourceType, properties, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>test</c>.
    /// </summary>
    public Task<DscTestResponse> ResourceTestAsync(
        string resourceType,
        JsonElement? properties,
        CancellationToken cancellationToken)
    {
        return InvokeResourceAsync(
            "test",
            resourceType,
            properties,
            DscExecutionKind.Actual,
            DscJsonSerializerContext.Default.DscTestResponse,
            cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>test</c> using strongly-typed properties.
    /// </summary>
    public Task<DscTestResponse> ResourceTestAsync<TProperties>(
        string resourceType,
        TProperties properties,
        JsonTypeInfo<TProperties> propertiesTypeInfo)
    {
        return ResourceTestAsync(resourceType, properties, propertiesTypeInfo, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>test</c> using strongly-typed properties.
    /// </summary>
    public Task<DscTestResponse> ResourceTestAsync<TProperties>(
        string resourceType,
        TProperties properties,
        JsonTypeInfo<TProperties> propertiesTypeInfo,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(propertiesTypeInfo);
        JsonElement element = JsonSerializer.SerializeToElement(properties, propertiesTypeInfo);
        return ResourceTestAsync(resourceType, element, cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>set</c>.
    /// </summary>
    public Task<DscSetResponse> ResourceSetAsync(string resourceType, JsonElement? properties)
    {
        return ResourceSetAsync(resourceType, properties, whatIf: false, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>set</c> (or <c>whatIf</c>).
    /// </summary>
    public Task<DscSetResponse> ResourceSetAsync(string resourceType, JsonElement? properties, bool whatIf)
    {
        return ResourceSetAsync(resourceType, properties, whatIf, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>set</c> (or <c>whatIf</c>).
    /// </summary>
    public Task<DscSetResponse> ResourceSetAsync(
        string resourceType,
        JsonElement? properties,
        bool whatIf,
        CancellationToken cancellationToken)
    {
        return InvokeResourceAsync(
            whatIf ? "whatIf" : "set",
            resourceType,
            properties,
            whatIf ? DscExecutionKind.WhatIf : DscExecutionKind.Actual,
            DscJsonSerializerContext.Default.DscSetResponse,
            cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>set</c> using strongly-typed properties.
    /// </summary>
    public Task<DscSetResponse> ResourceSetAsync<TProperties>(
        string resourceType,
        TProperties properties,
        JsonTypeInfo<TProperties> propertiesTypeInfo)
    {
        return ResourceSetAsync(resourceType, properties, propertiesTypeInfo, whatIf: false, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>set</c> (or <c>whatIf</c>) using strongly-typed properties.
    /// </summary>
    public Task<DscSetResponse> ResourceSetAsync<TProperties>(
        string resourceType,
        TProperties properties,
        JsonTypeInfo<TProperties> propertiesTypeInfo,
        bool whatIf)
    {
        return ResourceSetAsync(resourceType, properties, propertiesTypeInfo, whatIf, CancellationToken.None);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>set</c> using strongly-typed properties.
    /// </summary>
    public Task<DscSetResponse> ResourceSetAsync<TProperties>(
        string resourceType,
        TProperties properties,
        JsonTypeInfo<TProperties> propertiesTypeInfo,
        bool whatIf,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(propertiesTypeInfo);
        JsonElement element = JsonSerializer.SerializeToElement(properties, propertiesTypeInfo);
        return ResourceSetAsync(resourceType, element, whatIf, cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>delete</c>.
    /// </summary>
    public async Task ResourceDeleteAsync(
        string resourceType,
        JsonElement? properties = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        JsonElement payload = JsonSerializer.SerializeToElement(
            new ClientInvokeParams
            {
                Operation = "delete",
                ExecutionType = DscExecutionKind.Actual,
                ResourceType = resourceType,
                Properties = properties
            },
            DscJsonRpcClientWireJsonContext.Default.ClientInvokeParams);
        _ = await SendRawRequestAsync("dsc_invoke", payload, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>export</c>.
    /// </summary>
    public Task<DscConfigurationDocument> ResourceExportAsync(
        string resourceType,
        JsonElement? properties = null,
        CancellationToken cancellationToken = default)
    {
        return InvokeResourceAsync(
            "export",
            resourceType,
            properties,
            DscExecutionKind.Actual,
            DscJsonSerializerContext.Default.DscConfigurationDocument,
            cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>resolve</c>.
    /// </summary>
    public Task<DscConfigurationDocument> ResourceResolveAsync(
        string resourceType,
        JsonElement? properties = null,
        CancellationToken cancellationToken = default)
    {
        return InvokeResourceAsync(
            "resolve",
            resourceType,
            properties,
            DscExecutionKind.Actual,
            DscJsonSerializerContext.Default.DscConfigurationDocument,
            cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>validate</c>.
    /// </summary>
    public Task<JsonElement> ResourceValidateAsync(
        string resourceType,
        JsonElement? properties = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        JsonElement payload = JsonSerializer.SerializeToElement(
            new ClientInvokeParams
            {
                Operation = "validate",
                ExecutionType = DscExecutionKind.Actual,
                ResourceType = resourceType,
                Properties = properties
            },
            DscJsonRpcClientWireJsonContext.Default.ClientInvokeParams);
        return SendRawRequestAsync("dsc_invoke", payload, cancellationToken);
    }

    /// <summary>
    /// Invokes <c>dsc_invoke</c> for <paramref name="resourceType"/> with operation <c>schema</c>.
    /// </summary>
    public Task<JsonElement> ResourceSchemaAsync(
        string resourceType,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        JsonElement payload = JsonSerializer.SerializeToElement(
            new ClientInvokeParams
            {
                Operation = "schema",
                ExecutionType = DscExecutionKind.Actual,
                ResourceType = resourceType
            },
            DscJsonRpcClientWireJsonContext.Default.ClientInvokeParams);
        return SendRawRequestAsync("dsc_invoke", payload, cancellationToken);
    }

    /// <summary>
    /// Sends a typed JSON-RPC 2.0 request and deserializes the <c>result</c> payload via <paramref name="resultTypeInfo"/>.
    /// </summary>
    public async Task<TResult> SendRequestAsync<TParams, TResult>(
        string method,
        TParams parameters,
        JsonTypeInfo<TParams> paramsTypeInfo,
        JsonTypeInfo<TResult> resultTypeInfo,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentNullException.ThrowIfNull(paramsTypeInfo);
        ArgumentNullException.ThrowIfNull(resultTypeInfo);

        JsonElement paramsEl = JsonSerializer.SerializeToElement(parameters, paramsTypeInfo);
        JsonElement resultEl = await SendRawRequestAsync(method, paramsEl, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize(resultEl, resultTypeInfo)
            ?? throw new DscJsonRpcClientException(-32603, $"Method '{method}' returned null for '{typeof(TResult).Name}'.");
    }

    /// <summary>
    /// Sends a JSON-RPC 2.0 request with optional raw <see cref="JsonElement"/> parameters and returns the raw <c>result</c> element.
    /// </summary>
    public async Task<JsonElement> SendRawRequestAsync(
        string method,
        JsonElement? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);

        long id = Interlocked.Increment(ref _nextId);
        TaskCompletionSource<JsonElement> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;

        using CancellationTokenRegistration registration = cancellationToken.Register(() =>
        {
            if (_pending.TryRemove(id, out TaskCompletionSource<JsonElement>? removed))
            {
                removed.TrySetCanceled(cancellationToken);
            }
        });

        try
        {
            string line = JsonSerializer.Serialize(
                new ClientJsonRpcRequest { Id = id, Method = method, Params = parameters },
                DscJsonRpcClientWireJsonContext.Default.ClientJsonRpcRequest);

            await WriteLineAsync(line, cancellationToken).ConfigureAwait(false);
            return await tcs.Task.ConfigureAwait(false);
        }
        catch
        {
            _pending.TryRemove(id, out _);
            throw;
        }
    }

    /// <summary>
    /// Sends a JSON-RPC 2.0 notification (no response expected).
    /// </summary>
    public Task SendNotificationAsync(
        string method,
        JsonElement? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);

        string line = JsonSerializer.Serialize(
            new ClientJsonRpcNotification { Method = method, Params = parameters },
            DscJsonRpcClientWireJsonContext.Default.ClientJsonRpcNotification);

        return WriteLineAsync(line, cancellationToken);
    }

    private async Task<TResult> InvokeResourceAsync<TResult>(
        string operation,
        string resourceType,
        JsonElement? properties,
        DscExecutionKind executionType,
        JsonTypeInfo<TResult> resultTypeInfo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        ClientInvokeParams invokeParams = new()
        {
            Operation = operation,
            ExecutionType = executionType,
            ResourceType = resourceType,
            Properties = properties
        };

        return await SendRequestAsync(
            "dsc_invoke",
            invokeParams,
            DscJsonRpcClientWireJsonContext.Default.ClientInvokeParams,
            resultTypeInfo,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task WriteLineAsync(string line, CancellationToken cancellationToken)
    {
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _writer.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);
            await _writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task ReadLoopAsync()
    {
        try
        {
            while (!_readerCts.IsCancellationRequested)
            {
                string? line = await _reader.ReadLineAsync(_readerCts.Token).ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                using JsonDocument doc = JsonDocument.Parse(line);
                JsonElement root = doc.RootElement;

                if (root.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                // Incoming notification (has method, no id)
                if (root.TryGetProperty("method", out JsonElement methodEl)
                    && methodEl.ValueKind == JsonValueKind.String
                    && !root.TryGetProperty("id", out _))
                {
                    JsonElement? notificationParams = root.TryGetProperty("params", out JsonElement np) ? np.Clone() : null;
                    NotificationReceived?.Invoke(new DscJsonRpcNotification(methodEl.GetString()!, notificationParams));
                    continue;
                }

                if (!root.TryGetProperty("id", out JsonElement idEl)
                    || idEl.ValueKind != JsonValueKind.Number
                    || !idEl.TryGetInt64(out long id))
                {
                    continue;
                }

                if (!_pending.TryRemove(id, out TaskCompletionSource<JsonElement>? tcs))
                {
                    continue;
                }

                if (root.TryGetProperty("error", out JsonElement errorEl) && errorEl.ValueKind == JsonValueKind.Object)
                {
                    DscJsonRpcClientError? error = JsonSerializer.Deserialize(
                        errorEl,
                        DscJsonRpcClientJsonContext.Default.DscJsonRpcClientError);
                    int code = error?.Code ?? -32603;
                    string message = error?.Message ?? "Unknown JSON-RPC error.";
                    tcs.TrySetException(new DscJsonRpcClientException(code, message, error?.Data?.Clone()));
                }
                else if (root.TryGetProperty("result", out JsonElement resultEl))
                {
                    tcs.TrySetResult(resultEl.Clone());
                }
                else
                {
                    tcs.TrySetException(new DscJsonRpcClientException(-32603, "JSON-RPC response contained neither 'result' nor 'error'."));
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            FailAllPending(ex);
            return;
        }

        FailAllPending(new EndOfStreamException("The JSON-RPC transport stream closed before a response was received."));
    }

    private void FailAllPending(Exception ex)
    {
        foreach (KeyValuePair<long, TaskCompletionSource<JsonElement>> kvp in _pending)
        {
            if (_pending.TryRemove(kvp.Key, out TaskCompletionSource<JsonElement>? tcs))
            {
                tcs.TrySetException(ex);
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await _readerCts.CancelAsync().ConfigureAwait(false);

        if (_ownsStreams)
        {
            await _writer.DisposeAsync().ConfigureAwait(false);
            _reader.Dispose();
        }

        if (_process is not null)
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
            }

            _process.Dispose();
        }

        try
        {
            await _readerTask.ConfigureAwait(false);
        }
        catch
        {
        }

        _writeLock.Dispose();
        _readerCts.Dispose();
    }
}