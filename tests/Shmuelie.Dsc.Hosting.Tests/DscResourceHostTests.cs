using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;

namespace Shmuelie.Dsc.Hosting.Tests;

public sealed class DscResourceHostTests
{
    [Fact]
    public async Task CliOperations_GetTestSetSchemaAndManifest_Succeed()
    {
        SampleWidgetHandler handler = new();
        DscResourceHost host = new DscResourceHostBuilder("shmuelie-dsc-test", "1.1.0")
            .AddResource(handler)
            .Build();

        // schema
        StringWriter schemaOut = new();
        int schemaExit = await host.RunAsync(["widget", "schema"], new StringReader(string.Empty), schemaOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, schemaExit);
        Assert.Contains("\"properties\"", schemaOut.ToString(), StringComparison.Ordinal);

        // get
        StringWriter getOut = new();
        int getExit = await host.RunAsync(["widget", "get"], new StringReader("""{"name":"alpha"}"""), getOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, getExit);
        Assert.Contains("\"exists\":false", getOut.ToString(), StringComparison.Ordinal);

        // test (non-compliant)
        StringWriter testOut = new();
        int testExit = await host.RunAsync(["widget", "test"], new StringReader("""{"name":"alpha","ensure":true}"""), testOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, testExit);
        string[] testLines = testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(2, testLines.Length);
        Assert.Equal("[\"ensure\"]", testLines[1]);

        // set + trace
        StringWriter setOut = new();
        StringWriter setErr = new();
        int setExit = await host.RunAsync(["widget", "set"], new StringReader("""{"name":"alpha","ensure":true}"""), setOut, setErr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, setExit);
        Assert.Contains("\"exists\":true", setOut.ToString(), StringComparison.Ordinal);
        using (JsonDocument traceDoc = JsonDocument.Parse(setErr.ToString().Trim()))
        {
            JsonProperty singleProp = Assert.Single(traceDoc.RootElement.EnumerateObject());
            Assert.Equal("info", singleProp.Name);
            Assert.Contains("Updating widget 'alpha'.", singleProp.Value.GetString(), StringComparison.Ordinal);
        }

        // manifest print (default CLI transport + embedded schema, compatible with DSC 3.3+)
        StringWriter manifestOut = new();
        int manifestExit = await host.RunAsync(["manifest", "print"], new StringReader(string.Empty), manifestOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, manifestExit);
        DscResourceManifestList? list = JsonSerializer.Deserialize(manifestOut.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Single(list.Resources);
        Assert.Equal("Shmuelie.Dsc.Test/Widget", list.Resources[0].Type);
        Assert.Null(list.Resources[0].JsonRpc);
        Assert.NotNull(list.Resources[0].Get?.Executable);
        Assert.Null(list.Resources[0].WhatIf);
        Assert.Contains(list.Resources[0].Set!.Args!, static a => a is DscWhatIfCommandArgument { WhatIfArg: "--what-if" });
        Assert.Equal(DscReturnKind.StateAndDiff, list.Resources[0].Set!.WhatIfReturns);
        Assert.Null(list.Resources[0].Set!.SupportsWhatIf);
        Assert.NotNull(list.Resources[0].ResourceSchema?.Embedded);
        Assert.Null(list.Resources[0].ResourceSchema?.Command);
        Assert.Equal("object", list.Resources[0].ResourceSchema!.Embedded!.Value.GetProperty("type").GetString());

        // C# CreateManifest / CreateManifestList defaults match CLI default (embedded schema)
        DscResourceManifest defaultManifest = host.CreateManifest(handler);
        Assert.Null(defaultManifest.JsonRpc);
        Assert.Null(defaultManifest.Set?.SupportsWhatIf);
        Assert.NotNull(defaultManifest.ResourceSchema?.Embedded);
        Assert.Null(defaultManifest.ResourceSchema?.Command);
        DscResourceManifestList defaultList = host.CreateManifestList();
        Assert.Null(defaultList.Resources[0].JsonRpc);
        Assert.NotNull(defaultList.Resources[0].ResourceSchema?.Embedded);
        Assert.Null(defaultList.Resources[0].ResourceSchema?.Command);

        // Explicit command schema mode via C# overload and CLI --schema command
        DscResourceManifest commandSchemaManifest = host.CreateManifest(handler, DscManifestTransport.Cli, DscManifestSchemaMode.Command);
        Assert.Null(commandSchemaManifest.ResourceSchema?.Embedded);
        Assert.NotNull(commandSchemaManifest.ResourceSchema?.Command);
        Assert.Equal("shmuelie-dsc-test", commandSchemaManifest.ResourceSchema!.Command!.Executable);

        StringWriter cmdSchemaOut = new();
        int cmdSchemaExit = await host.RunAsync(["manifest", "print", "--schema", "command"], new StringReader(string.Empty), cmdSchemaOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, cmdSchemaExit);
        DscResourceManifestList? cmdSchemaList = JsonSerializer.Deserialize(cmdSchemaOut.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(cmdSchemaList);
        Assert.Null(cmdSchemaList.Resources[0].ResourceSchema?.Embedded);
        Assert.NotNull(cmdSchemaList.Resources[0].ResourceSchema?.Command);

        // invalid --schema fails with InvalidInput
        int badSchemaExit = await host.RunAsync(["manifest", "print", "--schema", "invalid"], new StringReader(string.Empty), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.InvalidInput, badSchemaExit);

        // manifest print --cli-only remains a supported alias for --transport cli
        StringWriter cliOnlyOut = new();
        int cliOnlyExit = await host.RunAsync(["manifest", "print", "--cli-only"], new StringReader(string.Empty), cliOnlyOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, cliOnlyExit);
        DscResourceManifestList? cliOnlyList = JsonSerializer.Deserialize(cliOnlyOut.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(cliOnlyList);
        Assert.Null(cliOnlyList.Resources[0].JsonRpc);
        Assert.NotNull(cliOnlyList.Resources[0].Get?.Executable);
        Assert.Null(cliOnlyList.Resources[0].Set?.SupportsWhatIf);

        // manifest print --transport both emits CLI commands + jsonrpc and supportsWhatIf (DSC 3.4+)
        StringWriter bothOut = new();
        int bothExit = await host.RunAsync(["manifest", "print", "--transport", "both"], new StringReader(string.Empty), bothOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, bothExit);
        DscResourceManifestList? bothList = JsonSerializer.Deserialize(bothOut.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(bothList);
        Assert.Equal("shmuelie-dsc-test", bothList.Resources[0].JsonRpc?.Executable);
        Assert.Equal(["rpc"], bothList.Resources[0].JsonRpc?.Args);
        Assert.Equal(5000UL, bothList.Resources[0].JsonRpc?.InitializeTimeoutMs);
        Assert.Equal(2000UL, bothList.Resources[0].JsonRpc?.ShutdownTimeoutMs);
        Assert.NotNull(bothList.Resources[0].Get?.Executable);
        Assert.Contains(bothList.Resources[0].Set!.Args!, static a => a is DscWhatIfCommandArgument { WhatIfArg: "--what-if" });
        Assert.Equal(DscReturnKind.StateAndDiff, bothList.Resources[0].Set!.WhatIfReturns);
        Assert.True(bothList.Resources[0].Set!.SupportsWhatIf);

        // manifest print --transport jsonrpc keeps jsonrpc and supportsWhatIf, omits CLI executables/args
        StringWriter rpcOnlyOut = new();
        int rpcOnlyExit = await host.RunAsync(["manifest", "print", "--transport", "jsonrpc"], new StringReader(string.Empty), rpcOnlyOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, rpcOnlyExit);
        DscResourceManifestList? rpcOnlyList = JsonSerializer.Deserialize(rpcOnlyOut.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(rpcOnlyList);
        Assert.NotNull(rpcOnlyList.Resources[0].JsonRpc);
        Assert.Null(rpcOnlyList.Resources[0].Get?.Executable);
        Assert.Null(rpcOnlyList.Resources[0].Set?.Args);
        Assert.True(rpcOnlyList.Resources[0].Set?.SupportsWhatIf);
        Assert.Equal(DscReturnKind.StateAndDiff, rpcOnlyList.Resources[0].Set?.WhatIfReturns);

        // invalid --transport fails with InvalidInput
        int badTransportExit = await host.RunAsync(["manifest", "print", "--transport", "invalid"], new StringReader(string.Empty), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.InvalidInput, badTransportExit);

        string tempDir = Path.Combine(Path.GetTempPath(), "dsc-hosting-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            int exportExit = await host.RunAsync(["manifest", "export", "--dir", tempDir, "--bundle"], new StringReader(string.Empty), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
            Assert.Equal(DscHostExitCodes.Success, exportExit);
            string bundlePath = Path.Combine(tempDir, "shmuelie-dsc-test.dsc.manifests.json");
            Assert.True(File.Exists(bundlePath));
            DscResourceManifestList? exportedList = JsonSerializer.Deserialize(File.ReadAllText(bundlePath), DscJsonSerializerContext.Default.DscResourceManifestList);
            Assert.NotNull(exportedList);
            Assert.Null(exportedList.Resources[0].JsonRpc);
            Assert.Null(exportedList.Resources[0].Set?.SupportsWhatIf);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task JsonRpcMode_ServesSameHandlerOverDuplexPipes()
    {
        SampleWidgetHandler handler = new();
        DscResourceHost host = new DscResourceHostBuilder("shmuelie-dsc-test", "1.1.0")
            .AddResource(handler)
            .Build();

        using AnonymousPipeServerStream clientToServerOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream clientToServerIn = new(PipeDirection.In, clientToServerOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream serverToClientOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream serverToClientIn = new(PipeDirection.In, serverToClientOut.ClientSafePipeHandle);

        DscJsonRpcServer server = host.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(clientToServerIn, serverToClientOut, TestContext.Current.CancellationToken);

        await using (DscJsonRpcClient client = new(serverToClientIn, clientToServerOut))
        {
            DscClientInitializeResult init = await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(1, init.ProtocolVersion);

            DscTestResponse testBefore = await client.ResourceTestAsync(
                handler.ResourceType,
                new SampleWidgetProperties { Name = "beta", Ensure = true },
                SampleHostingJsonContext.Default.SampleWidgetProperties,
                TestContext.Current.CancellationToken);
            Assert.False(testBefore.InDesiredState);
            Assert.Equal(["ensure"], testBefore.DifferingProperties);

            DscSetResponse setResult = await client.ResourceSetAsync(
                handler.ResourceType,
                new SampleWidgetProperties { Name = "beta", Ensure = true },
                SampleHostingJsonContext.Default.SampleWidgetProperties,
                whatIf: false,
                TestContext.Current.CancellationToken);
            Assert.True(setResult.AfterState.GetProperty("exists").GetBoolean());
            Assert.Equal(["ensure"], setResult.ChangedProperties);

            DscGetResponse getAfter = await client.ResourceGetAsync(
                handler.ResourceType,
                new SampleWidgetProperties { Name = "beta" },
                SampleHostingJsonContext.Default.SampleWidgetProperties,
                TestContext.Current.CancellationToken);
            Assert.True(getAfter.ActualState.GetProperty("exists").GetBoolean());

            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }

    [Fact]
    public void Helpers_StripAnsiMatchWholeTokenValidateShellAndCompareJson()
    {
        Assert.Equal("hello world", DscToolProcessRunner.StripAnsiSequences("\u001b[32mhello\u001b[0m world"));
        Assert.True(DscToolProcessRunner.ContainsWholeToken("foo\n\u001b[1mmy-tool\u001b[0m v1.0\n", "my-tool", StringComparison.OrdinalIgnoreCase));
        Assert.False(DscToolProcessRunner.ContainsWholeToken("my-tool-extra v1.0", "my-tool", StringComparison.OrdinalIgnoreCase));

        Assert.Throws<DscResourceInputException>(() => DscToolProcessRunner.ValidateShellSafeArgument("bad&whoami", "name"));
        DscToolProcessRunner.ValidateShellSafeArgument("owner/repo@1.0.0", "source");

        JsonNode? left = JsonNode.Parse("""{"b":[1,2],"a":{"y":true,"x":"ok"}}""");
        JsonNode? right = JsonNode.Parse("""{"a":{"x":"ok","y":true},"b":[1,2]}""");
        JsonNode? different = JsonNode.Parse("""{"a":{"x":"no","y":true},"b":[1,2]}""");
        Assert.True(DscFileUtilities.JsonNodeDeepEquals(left, right));
        Assert.False(DscFileUtilities.JsonNodeDeepEquals(left, different));
    }

    [Fact]
    public async Task CliStderr_EmitsStandardDscJsonTraceLines_ForAllLevelsAndErrorPaths()
    {
        DiagnosticWidgetHandler handler = new();
        DscResourceHost host = new DscResourceHostBuilder("shmuelie-dsc-test", "1.1.0")
            .AddResource(handler)
            .Build();

        // 1. TraceAsync across Error, Warning, Information + ProgressAsync
        StringWriter traceErr = new();
        int okExit = await host.RunAsync(
            ["diag", "get"],
            new StringReader("""{"name":"trace-all"}"""),
            new StringWriter(),
            traceErr,
            TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, okExit);
        string[] traceLines = traceErr.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(4, traceLines.Length);
        AssertSinglePropertyJsonLine(traceLines[0], "error", "err-msg");
        AssertSinglePropertyJsonLine(traceLines[1], "warn", "warn-msg");
        AssertSinglePropertyJsonLine(traceLines[2], "info", "info-msg");
        AssertSinglePropertyJsonLine(traceLines[3], "info", "working (50%)");

        // 2. DscResourceInputException -> exit 2 with {"error":"..."}
        StringWriter inputErr = new();
        int inputExit = await host.RunAsync(
            ["diag", "get"],
            new StringReader("""{"name":"throw-input"}"""),
            new StringWriter(),
            inputErr,
            TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.InvalidInput, inputExit);
        AssertSinglePropertyJsonLine(inputErr.ToString().Trim(), "error", "bad input value");

        // 3. DscResourceUnsupportedException -> exit 3 with {"error":"..."}
        StringWriter unsupErr = new();
        int unsupExit = await host.RunAsync(
            ["diag", "get"],
            new StringReader("""{"name":"throw-unsupported"}"""),
            new StringWriter(),
            unsupErr,
            TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Unsupported, unsupExit);
        AssertSinglePropertyJsonLine(unsupErr.ToString().Trim(), "error", "unsupported on os");

        // 4. General Exception -> exit 1 with {"error":"..."}
        StringWriter genErr = new();
        int genExit = await host.RunAsync(
            ["diag", "get"],
            new StringReader("""{"name":"throw-error"}"""),
            new StringWriter(),
            genErr,
            TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Error, genExit);
        AssertSinglePropertyJsonLine(genErr.ToString().Trim(), "error", "subprocess boom");

        // 5. Unknown option & unknown operation -> exit 2 with {"error":"..."}
        StringWriter optErr = new();
        int optExit = await host.RunAsync(["diag", "get", "--bogus"], TextReader.Null, new StringWriter(), optErr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.InvalidInput, optExit);
        AssertSinglePropertyJsonLine(optErr.ToString().Trim(), "error", "Unknown option '--bogus'");

        StringWriter opErr = new();
        int opExit = await host.RunAsync(["diag", "bogus-op"], TextReader.Null, new StringWriter(), opErr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.InvalidInput, opExit);
        AssertSinglePropertyJsonLine(opErr.ToString().Trim(), "error", "Unknown operation 'bogus-op'");
    }

    private static void AssertSinglePropertyJsonLine(string line, string expectedKey, string expectedSubstring)
    {
        using JsonDocument doc = JsonDocument.Parse(line);
        Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
        JsonProperty[] props = [.. doc.RootElement.EnumerateObject()];
        Assert.Single(props);
        Assert.Equal(expectedKey, props[0].Name);
        Assert.Contains(expectedSubstring, props[0].Value.GetString(), StringComparison.Ordinal);
    }

    private sealed class DiagnosticWidgetHandler : DscResourceHandlerBase<SampleWidgetProperties>
    {
        public DiagnosticWidgetHandler()
            : base(SampleHostingJsonContext.Default.SampleWidgetProperties)
        {
        }

        public override string ResourceType => "Shmuelie.Dsc.Test/Diag";

        public override string CommandName => "diag";

        public override string Description => "Diagnostic test handler.";

        public override DscResourceCapabilities Capabilities => DscResourceCapabilities.Get;

        public override string JsonSchemaText => """{"type":"object","required":["name"],"properties":{"name":{"type":"string"}}}""";

        protected override async Task<SampleWidgetProperties> GetCoreAsync(SampleWidgetProperties desired, DscResourceContext context, CancellationToken cancellationToken)
        {
            switch (desired.Name)
            {
                case "trace-all":
                    await context.TraceAsync(DscMessageLevel.Error, "err-msg", cancellationToken).ConfigureAwait(false);
                    await context.TraceAsync(DscMessageLevel.Warning, "warn-msg", cancellationToken).ConfigureAwait(false);
                    await context.TraceAsync(DscMessageLevel.Information, "info-msg", cancellationToken).ConfigureAwait(false);
                    await context.ProgressAsync("working", 50, cancellationToken).ConfigureAwait(false);
                    return desired;
                case "throw-input":
                    throw new DscResourceInputException("bad input value");
                case "throw-unsupported":
                    throw new DscResourceUnsupportedException("unsupported on os");
                case "throw-error":
                    throw new InvalidOperationException("subprocess boom");
                default:
                    return desired;
            }
        }

        protected override Task<DscResourceTestResult<SampleWidgetProperties>> TestCoreAsync(SampleWidgetProperties desired, DscResourceContext context, CancellationToken cancellationToken) =>
            Task.FromResult(new DscResourceTestResult<SampleWidgetProperties>(desired, true, []));

        protected override Task<DscResourceSetResult<SampleWidgetProperties>> SetCoreAsync(SampleWidgetProperties desired, DscResourceContext context, CancellationToken cancellationToken) =>
            Task.FromResult(new DscResourceSetResult<SampleWidgetProperties>(desired, desired, []));
    }

    private sealed class SampleWidgetHandler : DscResourceHandlerBase<SampleWidgetProperties>
    {
        private readonly HashSet<string> _items = new(StringComparer.Ordinal);

        public SampleWidgetHandler()
            : base(SampleHostingJsonContext.Default.SampleWidgetProperties)
        {
        }

        public override string ResourceType => "Shmuelie.Dsc.Test/Widget";

        public override string CommandName => "widget";

        public override string Description => "Test widget resource.";

        public override DscResourceCapabilities Capabilities =>
            DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

        public override string JsonSchemaText => """{"$schema":"https://json-schema.org/draft/2020-12/schema","type":"object","required":["name"],"properties":{"name":{"type":"string"},"ensure":{"type":"boolean"},"exists":{"type":"boolean","readOnly":true}}}""";

        protected override Task<SampleWidgetProperties> GetCoreAsync(SampleWidgetProperties desired, DscResourceContext context, CancellationToken cancellationToken)
        {
            bool exists = _items.Contains(desired.Name);
            return Task.FromResult(new SampleWidgetProperties { Name = desired.Name, Ensure = desired.Ensure, Exists = exists });
        }

        protected override async Task<DscResourceTestResult<SampleWidgetProperties>> TestCoreAsync(SampleWidgetProperties desired, DscResourceContext context, CancellationToken cancellationToken)
        {
            SampleWidgetProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
            bool want = desired.Ensure ?? true;
            bool inDesired = actual.Exists == want;
            return new DscResourceTestResult<SampleWidgetProperties>(actual, inDesired, inDesired ? [] : ["ensure"]);
        }

        protected override async Task<DscResourceSetResult<SampleWidgetProperties>> SetCoreAsync(SampleWidgetProperties desired, DscResourceContext context, CancellationToken cancellationToken)
        {
            SampleWidgetProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
            bool want = desired.Ensure ?? true;
            if (before.Exists == want)
            {
                return new DscResourceSetResult<SampleWidgetProperties>(before, before, []);
            }

            await context.TraceAsync(DscMessageLevel.Information, $"Updating widget '{desired.Name}'.", cancellationToken).ConfigureAwait(false);
            if (context.ExecutionType == DscExecutionKind.Actual)
            {
                if (want)
                {
                    _items.Add(desired.Name);
                }
                else
                {
                    _items.Remove(desired.Name);
                }
            }

            SampleWidgetProperties after = before with { Exists = want };
            return new DscResourceSetResult<SampleWidgetProperties>(before, after, ["ensure"]);
        }
    }
}

internal sealed record SampleWidgetProperties
{
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("ensure")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Ensure { get; init; }

    [JsonPropertyName("exists")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exists { get; init; }
}

[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(SampleWidgetProperties))]
internal sealed partial class SampleHostingJsonContext : JsonSerializerContext;