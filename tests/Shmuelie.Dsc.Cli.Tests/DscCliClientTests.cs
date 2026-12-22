using System.Text.Json;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources;
using Shmuelie.Dsc.Resources.Debug;

namespace Shmuelie.Dsc.Cli.Tests;

public sealed class DscCliClientTests
{
    private const string DocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    private static DscConfigurationDocument SampleDocument => new()
    {
        Schema = DocumentSchemaUri,
        Resources =
        [
            new DscConfigurationResource
            {
                Name = "echo",
                Type = "Microsoft.DSC.Debug/Echo",
                Properties = JsonDocument.Parse("""{"output":"hello"}""").RootElement.Clone()
            }
        ]
    };

    [Fact]
    public async Task ConfigOperationsPipeDocumentAndDeserializeTypedResults()
    {
        RecordingProcessRunner runner = new();
        DscCliClient client = new(
            new DscCliOptions
            {
                ExecutablePath = "/opt/dsc/dsc",
                TraceLevel = DscTraceLevel.Debug,
                WorkingDirectory = "/tmp"
            },
            runner);

        runner.Enqueue(new DscProcessResult(
            0,
            """{"metadata":{},"results":[],"messages":[],"hadErrors":false}""",
            "DEBUG line 1\nDEBUG line 2\n"));
        DscCliResult<DscConfigurationGetResult> getResult = await client.ConfigGetAsync(SampleDocument, TestContext.Current.CancellationToken);
        Assert.False(getResult.Value.HadErrors);
        Assert.Equal(["DEBUG line 1", "DEBUG line 2"], getResult.TraceLines);
        Assert.Equal("/opt/dsc/dsc", runner.Requests[^1].ExecutablePath);
        Assert.Equal(["--trace-level", "debug", "config", "get", "--output-format", "json", "--file", "-"], runner.Requests[^1].Arguments);
        Assert.Contains("\"Microsoft.DSC.Debug/Echo\"", runner.Requests[^1].StandardInput, StringComparison.Ordinal);

        runner.Enqueue(new DscProcessResult(
            0,
            """{"metadata":{},"results":[],"messages":[],"hadErrors":false}""",
            string.Empty));
        DscCliResult<DscConfigurationTestResult> testResult = await client.ConfigTestAsync(SampleDocument, TestContext.Current.CancellationToken);
        Assert.False(testResult.Value.HadErrors);
        Assert.Equal(["--trace-level", "debug", "config", "test", "--output-format", "json", "--file", "-"], runner.Requests[^1].Arguments);

        runner.Enqueue(new DscProcessResult(
            0,
            """{"metadata":{},"results":[],"messages":[],"hadErrors":false}""",
            string.Empty));
        DscCliResult<DscConfigurationSetResult> setResult = await client.ConfigSetAsync(SampleDocument, whatIf: true, TestContext.Current.CancellationToken);
        Assert.False(setResult.Value.HadErrors);
        Assert.Equal(["--trace-level", "debug", "config", "set", "--what-if", "--output-format", "json", "--file", "-"], runner.Requests[^1].Arguments);

        runner.Enqueue(new DscProcessResult(
            0,
            JsonSerializer.Serialize(SampleDocument, DscJsonSerializerContext.Default.DscConfigurationDocument),
            string.Empty));
        DscCliResult<DscConfigurationDocument> exportResult = await client.ConfigExportAsync(SampleDocument, TestContext.Current.CancellationToken);
        Assert.Equal(SampleDocument, exportResult.Value);
        Assert.Equal(["--trace-level", "debug", "config", "export", "--output-format", "json", "--file", "-"], runner.Requests[^1].Arguments);

        string sampleDocJson = JsonSerializer.Serialize(SampleDocument, DscJsonSerializerContext.Default.DscConfigurationDocument);
        runner.Enqueue(new DscProcessResult(
            0,
            $$$"""{"configuration":{{{sampleDocJson}}},"parameters":{"env":"prod"}}""",
            string.Empty));
        DscCliResult<DscResolveResult> resolveResult = await client.ConfigResolveAsync(SampleDocument, TestContext.Current.CancellationToken);
        Assert.Equal(SampleDocument, resolveResult.Value.Configuration);
        Assert.Equal("prod", resolveResult.Value.Parameters!["env"].GetString());
        Assert.Equal(["--trace-level", "debug", "config", "resolve", "--output-format", "json", "--file", "-"], runner.Requests[^1].Arguments);
    }

    [Fact]
    public async Task ResourceOperationsInvokeExpectedSubcommandsAndDeserializeModels()
    {
        RecordingProcessRunner runner = new();
        DscCliClient client = new(new DscCliOptions(), runner);

        string ndjson =
            """{"type":"Microsoft.DSC.Debug/Echo","kind":"resource","version":"1.0.0","capabilities":["get","set","test"]}""" + "\n" +
            """{"type":"Microsoft/OSInfo","kind":"resource","version":"0.1.0","capabilities":["get","test"]}""";
        runner.Enqueue(new DscProcessResult(0, ndjson, string.Empty));
        DscCliResult<IReadOnlyList<DscResourceListEntry>> listResult = await client.ResourceListAsync("Microsoft*", "MyAdapter", TestContext.Current.CancellationToken);
        Assert.Equal(2, listResult.Value.Count);
        Assert.Equal("Microsoft.DSC.Debug/Echo", listResult.Value[0].Type);
        Assert.Equal(DscResourceKind.Resource, listResult.Value[0].Kind);
        Assert.Equal(["resource", "list", "--adapter", "MyAdapter", "--output-format", "json", "Microsoft*"], runner.Requests[^1].Arguments);

        runner.Enqueue(new DscProcessResult(0, """{"type":"object","properties":{"output":{"type":"string"}}}""", string.Empty));
        DscCliResult<JsonElement> schemaResult = await client.ResourceSchemaAsync("Microsoft.DSC.Debug/Echo", "1.0.0", TestContext.Current.CancellationToken);
        Assert.Equal("object", schemaResult.Value.GetProperty("type").GetString());
        Assert.Equal(["resource", "schema", "--resource", "Microsoft.DSC.Debug/Echo", "--required-version", "1.0.0", "--output-format", "json"], runner.Requests[^1].Arguments);

        runner.Enqueue(new DscProcessResult(0, """{"type":"object"}""", string.Empty));
        await client.ResourceSchemaAsync("Microsoft.DSC.Debug/Echo", "^1.0", TestContext.Current.CancellationToken);
        Assert.Equal(["resource", "schema", "--resource", "Microsoft.DSC.Debug/Echo", "--required-version", "^1.0", "--output-format", "json"], runner.Requests[^1].Arguments);

        runner.Enqueue(new DscProcessResult(0, """{"type":"object"}""", string.Empty));
        await client.ResourceSchemaAsync("Microsoft.DSC.Debug/Echo", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(["resource", "schema", "--resource", "Microsoft.DSC.Debug/Echo", "--output-format", "json"], runner.Requests[^1].Arguments);

        DscEchoProperties echoProps = new() { Output = JsonDocument.Parse("\"hi\"").RootElement.Clone() };

        runner.Enqueue(new DscProcessResult(0, """{"actualState":{"output":"hi"}}""", string.Empty));
        DscCliResult<DscGetResponse> getResult = await client.ResourceGetAsync(
            DscEchoResource.ResourceType,
            echoProps,
            DscBuiltinResourcesJsonSerializerContext.Default.DscEchoProperties,
            TestContext.Current.CancellationToken);
        Assert.Equal("hi", getResult.Value.ActualState.GetProperty("output").GetString());
        Assert.Equal(["resource", "get", "--resource", "Microsoft.DSC.Debug/Echo", "--output-format", "json", "--file", "-"], runner.Requests[^1].Arguments);
        Assert.Equal("""{"output":"hi"}""", runner.Requests[^1].StandardInput);

        runner.Enqueue(new DscProcessResult(0, """{"desiredState":{"output":"hi"},"actualState":{"output":"hi"},"inDesiredState":true,"differingProperties":[]}""", string.Empty));
        DscCliResult<DscTestResponse> testResult = await client.ResourceTestAsync(
            DscEchoResource.ResourceType,
            echoProps,
            DscBuiltinResourcesJsonSerializerContext.Default.DscEchoProperties,
            TestContext.Current.CancellationToken);
        Assert.True(testResult.Value.InDesiredState);
        Assert.Equal(["resource", "test", "--resource", "Microsoft.DSC.Debug/Echo", "--output-format", "json", "--file", "-"], runner.Requests[^1].Arguments);
        Assert.Equal("""{"output":"hi"}""", runner.Requests[^1].StandardInput);

        runner.Enqueue(new DscProcessResult(0, """{"beforeState":{"output":"old"},"afterState":{"output":"hi"},"changedProperties":["output"]}""", string.Empty));
        DscCliResult<DscSetResponse> setResult = await client.ResourceSetAsync(
            DscEchoResource.ResourceType,
            echoProps,
            DscBuiltinResourcesJsonSerializerContext.Default.DscEchoProperties,
            whatIf: true,
            TestContext.Current.CancellationToken);
        Assert.Equal(["output"], setResult.Value.ChangedProperties);
        Assert.Equal(["resource", "set", "--resource", "Microsoft.DSC.Debug/Echo", "--what-if", "--output-format", "json", "--file", "-"], runner.Requests[^1].Arguments);

        runner.Enqueue(new DscProcessResult(0, string.Empty, "WARN deleting"));
        DscCliResult deleteResult = await client.ResourceDeleteAsync(
            DscEchoResource.ResourceType,
            echoProps,
            DscBuiltinResourcesJsonSerializerContext.Default.DscEchoProperties,
            TestContext.Current.CancellationToken);
        Assert.Equal(0, deleteResult.ExitCode);
        Assert.Equal(["WARN deleting"], deleteResult.TraceLines);
        Assert.Equal(["resource", "delete", "--resource", "Microsoft.DSC.Debug/Echo", "--file", "-"], runner.Requests[^1].Arguments);

        string exportedJson = JsonSerializer.Serialize(SampleDocument, DscJsonSerializerContext.Default.DscConfigurationDocument);
        runner.Enqueue(new DscProcessResult(0, exportedJson, string.Empty));
        DscCliResult<DscConfigurationDocument> exportResult = await client.ResourceExportAsync(
            DscEchoResource.ResourceType,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(SampleDocument, exportResult.Value);
        Assert.Equal(["resource", "export", "--resource", "Microsoft.DSC.Debug/Echo", "--output-format", "json"], runner.Requests[^1].Arguments);
        Assert.Null(runner.Requests[^1].StandardInput);

        runner.Enqueue(new DscProcessResult(0, exportedJson, string.Empty));
        DscCliResult<DscConfigurationDocument> filteredExportResult = await client.ResourceExportAsync(
            DscEchoResource.ResourceType,
            echoProps,
            DscBuiltinResourcesJsonSerializerContext.Default.DscEchoProperties,
            TestContext.Current.CancellationToken);
        Assert.Equal(SampleDocument, filteredExportResult.Value);
        Assert.Equal(["resource", "export", "--resource", "Microsoft.DSC.Debug/Echo", "--output-format", "json", "--file", "-"], runner.Requests[^1].Arguments);
        Assert.Equal("""{"output":"hi"}""", runner.Requests[^1].StandardInput);
    }

    [Fact]
    public async Task ResourceOperationsWithoutInputOmitFileFlag()
    {
        RecordingProcessRunner runner = new();
        DscCliClient client = new(new DscCliOptions(), runner);

        runner.Enqueue(new DscProcessResult(0, """{"actualState":{}}""", string.Empty));
        await client.ResourceGetAsync("Microsoft/OSInfo", TestContext.Current.CancellationToken);
        Assert.Equal(["resource", "get", "--resource", "Microsoft/OSInfo", "--output-format", "json"], runner.Requests[^1].Arguments);
        Assert.Null(runner.Requests[^1].StandardInput);

        runner.Enqueue(new DscProcessResult(0, """{"desiredState":{},"actualState":{},"inDesiredState":true,"differingProperties":[]}""", string.Empty));
        await client.ResourceTestAsync("Microsoft/OSInfo", TestContext.Current.CancellationToken);
        Assert.Equal(["resource", "test", "--resource", "Microsoft/OSInfo", "--output-format", "json"], runner.Requests[^1].Arguments);
        Assert.Null(runner.Requests[^1].StandardInput);

        runner.Enqueue(new DscProcessResult(0, """{"beforeState":{},"afterState":{},"changedProperties":[]}""", string.Empty));
        await client.ResourceSetAsync("Microsoft/OSInfo", input: null, whatIf: false, TestContext.Current.CancellationToken);
        Assert.Equal(["resource", "set", "--resource", "Microsoft/OSInfo", "--output-format", "json"], runner.Requests[^1].Arguments);
        Assert.Null(runner.Requests[^1].StandardInput);

        runner.Enqueue(new DscProcessResult(0, string.Empty, string.Empty));
        await client.ResourceDeleteAsync("Microsoft/OSInfo", TestContext.Current.CancellationToken);
        Assert.Equal(["resource", "delete", "--resource", "Microsoft/OSInfo"], runner.Requests[^1].Arguments);
        Assert.Null(runner.Requests[^1].StandardInput);
    }

    [Fact]
    public async Task NonZeroExitCodeThrowsStructuredDscCliException()
    {
        RecordingProcessRunner runner = new();
        runner.Enqueue(new DscProcessResult(2, string.Empty, "INFO starting\nERROR resource failed\n"));

        DscCliClient client = new(new DscCliOptions { TraceLevel = DscTraceLevel.Error }, runner);
        DscCliException ex = await Assert.ThrowsAsync<DscCliException>(() =>
            client.ResourceGetAsync("Microsoft.DSC.Debug/Echo", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(2, ex.ExitCode);
        Assert.Contains("resource failed", ex.Message, StringComparison.Ordinal);
        Assert.Equal(["INFO starting", "ERROR resource failed"], ex.TraceLines);
        Assert.Contains("--trace-level error resource get", ex.CommandLine, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MalformedJsonOutputThrowsStructuredDscCliException()
    {
        RecordingProcessRunner runner = new();
        runner.Enqueue(new DscProcessResult(0, "{not-valid-json", string.Empty));

        DscCliClient client = new(new DscCliOptions(), runner);
        DscCliException ex = await Assert.ThrowsAsync<DscCliException>(() =>
            client.ResourceGetAsync("Microsoft.DSC.Debug/Echo", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(0, ex.ExitCode);
        Assert.Equal("{not-valid-json", ex.StandardOutput);
        Assert.IsType<JsonException>(ex.InnerException);
    }

    [Fact]
    public async Task CancellationTokenPropagatesToProcessRunner()
    {
        using CancellationTokenSource cts = new();
        cts.Cancel();

        CancellingProcessRunner runner = new();
        DscCliClient client = new(new DscCliOptions(), runner);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.ResourceListAsync(cancellationToken: cts.Token));
    }

    private sealed class RecordingProcessRunner : IDscProcessRunner
    {
        private readonly Queue<DscProcessResult> _responses = new();
        public List<DscProcessRequest> Requests { get; } = [];

        public void Enqueue(DscProcessResult result) => _responses.Enqueue(result);

        public Task<DscProcessResult> RunAsync(DscProcessRequest request, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(_responses.Dequeue());
        }
    }

    private sealed class CancellingProcessRunner : IDscProcessRunner
    {
        public Task<DscProcessResult> RunAsync(DscProcessRequest request, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new DscProcessResult(0, string.Empty, string.Empty));
        }
    }
}