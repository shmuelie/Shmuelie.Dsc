using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;

namespace Shmuelie.Dsc.JsonRpc.Tests;

public sealed class DscJsonRpcRoundTripTests
{
    private const string DocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    [Fact]
    public async Task FullClientToServerLifecycleOperationsAndNotificationsRoundTrip()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using AnonymousPipeServerStream clientToServerOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream clientToServerIn = new(PipeDirection.In, clientToServerOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream serverToClientOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream serverToClientIn = new(PipeDirection.In, serverToClientOut.ClientSafePipeHandle);

        FakeWidgetHandler handler = new();
        DscJsonRpcServer server = new([handler]);
        Task serverTask = server.ServeAsync(clientToServerIn, serverToClientOut, ct);

        ConcurrentQueue<DscJsonRpcNotification> notifications = new();

        await using (DscJsonRpcClient client = new(serverToClientIn, clientToServerOut))
        {
            client.NotificationReceived += notifications.Enqueue;

            DscClientInitializeResult init = await client.InitializeAsync([1], ct);
            Assert.Equal(1, init.ProtocolVersion);

            JsonElement input = JsonDocument.Parse("""{"name":"alpha","enabled":true}""").RootElement.Clone();

            DscGetResponse getResponse = await client.ResourceGetAsync(handler.ResourceType, input, ct);
            Assert.Equal("alpha", getResponse.ActualState.GetProperty("name").GetString());

            DscTestResponse testResponse = await client.ResourceTestAsync(handler.ResourceType, input, ct);
            Assert.False(testResponse.InDesiredState);
            Assert.Equal(["enabled"], testResponse.DifferingProperties);

            DscSetResponse whatIfResponse = await client.ResourceSetAsync(handler.ResourceType, input, whatIf: true, ct);
            Assert.Equal(["enabled"], whatIfResponse.ChangedProperties);
            Assert.Equal(DscExecutionKind.WhatIf, handler.LastSetExecutionKind);

            DscSetResponse actualSetResponse = await client.ResourceSetAsync(handler.ResourceType, input, whatIf: false, ct);
            Assert.Equal(["enabled"], actualSetResponse.ChangedProperties);
            Assert.Equal(DscExecutionKind.Actual, handler.LastSetExecutionKind);

            await client.ResourceDeleteAsync(handler.ResourceType, input, ct);
            Assert.True(handler.Deleted);

            DscConfigurationDocument exported = await client.ResourceExportAsync(handler.ResourceType, null, ct);
            Assert.Single(exported.Resources);

            DscConfigurationDocument resolved = await client.ResourceResolveAsync(handler.ResourceType, input, ct);
            Assert.Single(resolved.Resources);

            JsonElement validated = await client.ResourceValidateAsync(handler.ResourceType, input, ct);
            Assert.True(validated.GetProperty("valid").GetBoolean());

            JsonElement schema = await client.ResourceSchemaAsync(handler.ResourceType, ct);
            Assert.Equal("object", schema.GetProperty("type").GetString());

            await client.ShutdownAsync(ct);
            await client.ExitAsync(ct);
        }

        await serverTask;

        DscJsonRpcNotification[] received = [.. notifications];
        Assert.Contains(received, static n => n.Method == "notifications/trace" && n.Params!.Value.GetProperty("message").GetString() == "get invoked");
        Assert.Contains(received, static n => n.Method == "notifications/progress" && n.Params!.Value.GetProperty("percentComplete").GetInt32() == 100);
    }

    [Fact]
    public async Task EnforcesLifecycleStateAndReturnsStandardJsonRpcErrorCodes()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using AnonymousPipeServerStream clientToServerOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream clientToServerIn = new(PipeDirection.In, clientToServerOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream serverToClientOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream serverToClientIn = new(PipeDirection.In, serverToClientOut.ClientSafePipeHandle);

        DscJsonRpcServer server = new([new FakeWidgetHandler()]);
        Task serverTask = server.ServeAsync(clientToServerIn, serverToClientOut, ct);

        await using (DscJsonRpcClient client = new(serverToClientIn, clientToServerOut))
        {
            // Calling dsc_invoke before initialize returns -32600 (InvalidRequest)
            DscJsonRpcClientException beforeInit = await Assert.ThrowsAsync<DscJsonRpcClientException>(() =>
                client.ResourceSchemaAsync("Contoso/Widget", ct));
            Assert.Equal(DscJsonRpcErrorCodes.InvalidRequest, beforeInit.Code);

            // Unsupported protocol version returns -32602 (InvalidParams)
            DscJsonRpcClientException badVersion = await Assert.ThrowsAsync<DscJsonRpcClientException>(() =>
                client.InitializeAsync([99], ct));
            Assert.Equal(DscJsonRpcErrorCodes.InvalidParams, badVersion.Code);

            // Valid initialize succeeds
            await client.InitializeAsync([1], ct);

            // Unknown method returns -32601 (MethodNotFound)
            DscJsonRpcClientException unknownMethod = await Assert.ThrowsAsync<DscJsonRpcClientException>(() =>
                client.SendRawRequestAsync("dsc_nonexistent", null, ct));
            Assert.Equal(DscJsonRpcErrorCodes.MethodNotFound, unknownMethod.Code);

            // Unknown resource type returns -32602 (InvalidParams)
            DscJsonRpcClientException unknownResource = await Assert.ThrowsAsync<DscJsonRpcClientException>(() =>
                client.ResourceGetAsync("Contoso/Missing", null, ct));
            Assert.Equal(DscJsonRpcErrorCodes.InvalidParams, unknownResource.Code);

            await client.ShutdownAsync(ct);
            await client.ExitAsync(ct);
        }

        await serverTask;
    }

    [Fact]
    public async Task ServerHandlesMalformedJsonWithParseErrorAndContinuesServing()
    {
        using StringReader reader = new(
            "{broken-json\n" +
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersions":[1]}}""" + "\n" +
            """{"jsonrpc":"2.0","id":2,"method":"shutdown"}""" + "\n" +
            """{"jsonrpc":"2.0","method":"exit"}""" + "\n");
        using StringWriter writer = new();

        DscJsonRpcServer server = new();
        await server.ServeAsync(reader, writer, TestContext.Current.CancellationToken);

        string[] lines = writer.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);

        using JsonDocument errDoc = JsonDocument.Parse(lines[0]);
        Assert.Equal(DscJsonRpcErrorCodes.ParseError, errDoc.RootElement.GetProperty("error").GetProperty("code").GetInt32());

        using JsonDocument initDoc = JsonDocument.Parse(lines[1]);
        Assert.Equal(1, initDoc.RootElement.GetProperty("result").GetProperty("protocolVersion").GetInt32());
    }

    private sealed class FakeWidgetHandler : IDscResourceRpcHandler
    {
        public string ResourceType => "Contoso/Widget";

        public DscExecutionKind? LastSetExecutionKind { get; private set; }

        public bool Deleted { get; private set; }

        public async Task<DscGetResponse> GetAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            await context.EmitTraceAsync(DscMessageLevel.Information, "get invoked", cancellationToken);
            return new DscGetResponse
            {
                ActualState = properties ?? JsonDocument.Parse("{}").RootElement.Clone()
            };
        }

        public Task<DscTestResponse> TestAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new DscTestResponse
            {
                DesiredState = properties ?? JsonDocument.Parse("{}").RootElement.Clone(),
                ActualState = JsonDocument.Parse("""{"name":"alpha","enabled":false}""").RootElement.Clone(),
                InDesiredState = false,
                DifferingProperties = ["enabled"]
            });
        }

        public async Task<DscSetResponse> SetAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            LastSetExecutionKind = context.ExecutionType;
            await context.EmitProgressAsync("applying widget", 100, cancellationToken);
            return new DscSetResponse
            {
                BeforeState = JsonDocument.Parse("""{"name":"alpha","enabled":false}""").RootElement.Clone(),
                AfterState = properties ?? JsonDocument.Parse("{}").RootElement.Clone(),
                ChangedProperties = ["enabled"]
            };
        }

        public Task DeleteAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            Deleted = true;
            return Task.CompletedTask;
        }

        public Task<DscConfigurationDocument> ExportAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new DscConfigurationDocument
            {
                Schema = DocumentSchemaUri,
                Resources = [new DscConfigurationResource { Name = "alpha", Type = ResourceType }]
            });
        }

        public Task<DscConfigurationDocument> ResolveAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            return ExportAsync(properties, context, cancellationToken);
        }

        public Task<JsonElement> ValidateAsync(JsonElement? properties, DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(JsonDocument.Parse("""{"valid":true}""").RootElement.Clone());
        }

        public Task<JsonElement> SchemaAsync(DscResourceRpcContext context, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(JsonDocument.Parse("""{"type":"object","properties":{"name":{"type":"string"}}}""").RootElement.Clone());
        }
    }
}