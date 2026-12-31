using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.Python;
using Shmuelie.Dsc.Tools.Python;

namespace Shmuelie.Dsc.Python.Tests;

public sealed class PythonRuntimeAndTransportTests
{
    private static DscResourceContext CreateContext(string resourceType, bool whatIf = false) =>
        new(
            resourceType,
            whatIf ? DscExecutionKind.WhatIf : DscExecutionKind.Actual,
            (_, _, _) => Task.CompletedTask,
            (_, _, _) => Task.CompletedTask);

    private static JsonElement ToElement<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.SerializeToElement(value, typeInfo);

    [Fact]
    public async Task ManifestPrint_EmitsAllFivePythonResources()
    {
        DscResourceHost host = PythonHostFactory.Create(new FakeProcessRunner());
        StringWriter stdout = new();

        int exitCode = await host.RunAsync(["manifest", "print"], TextReader.Null, stdout, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exitCode);

        DscResourceManifestList? list = JsonSerializer.Deserialize(stdout.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Equal(5, list.Resources.Count);
        Assert.All(list.Resources, manifest => Assert.StartsWith("Shmuelie.Dsc.Python/", manifest.Type, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CliAndJsonRpc_AgreeOnUvToolTest()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("uv", "/usr/bin/uv")
            .EnqueueResult(0, "ruff v0.9.0\n")
            .EnqueueResult(0, "ruff v0.9.0\n");

        DscResourceHost host = PythonHostFactory.Create(runner);

        StringWriter cliOut = new();
        int cliExit = await host.RunAsync(
            ["uv-tool", "test"],
            new StringReader("""{"name":"ruff"}"""),
            cliOut,
            new StringWriter(),
            TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, cliExit);
        string[] cliLines = cliOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(2, cliLines.Length);
        using JsonDocument cliDoc = JsonDocument.Parse(cliLines[0]);
        Assert.True(cliDoc.RootElement.GetProperty("installed").GetBoolean());
        Assert.Equal("[]", cliLines[1]);

        using AnonymousPipeServerStream clientToServerOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream clientToServerIn = new(PipeDirection.In, clientToServerOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream serverToClientOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream serverToClientIn = new(PipeDirection.In, serverToClientOut.ClientSafePipeHandle);

        DscJsonRpcServer server = host.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(clientToServerIn, serverToClientOut, TestContext.Current.CancellationToken);

        await using (DscJsonRpcClient client = new(serverToClientIn, clientToServerOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            DscTestResponse rpcTest = await client.ResourceTestAsync(
                UvToolResource.ResourceType,
                new UvToolProperties { Name = "ruff" },
                ShmueliePythonResourcesJsonSerializerContext.Default.UvToolProperties,
                TestContext.Current.CancellationToken);
            Assert.True(rpcTest.InDesiredState);
            Assert.Empty(rpcTest.DifferingProperties);
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }

    [Fact]
    public void PythonRuntime_ParseManagedExecutable_FiltersCompanyAndExactVersionPrefix()
    {
        string jsonl = """
            non-json warning line
            {"company":"OtherVendor","tag":"3.14","executable":"C:\\other\\python.exe"}
            {"company":"PythonCore","tag":"3.140","executable":"C:\\wrong\\python.exe"}
            {"company":"PythonCore","tag":"3.14-64","executable":"C:\\Python314\\python.exe"}
            """;

        string? executable = PythonRuntimeHandler.ParseManagedExecutable(jsonl, "3.14");
        Assert.Equal(@"C:\Python314\python.exe", executable);
    }

    [Fact]
    public async Task PythonRuntime_SetInstallsAndVerifies_AndRejectsInvalidVersion()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("pymanager", "/usr/bin/pymanager")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "Installed 3.14\n")
            .EnqueueResult(0, """{"company":"PythonCore","tag":"3.14.2","executable":"/opt/python3.14/bin/python3"}""");

        PythonRuntimeHandler handler = new(runner);

        await Assert.ThrowsAsync<DscResourceInputException>(
            () => handler.GetAsync(
                ToElement(new PythonRuntimeProperties { Version = "3.14.2" }, ShmueliePythonResourcesJsonSerializerContext.Default.PythonRuntimeProperties),
                CreateContext(handler.ResourceType),
                TestContext.Current.CancellationToken));

        DscSetResponse result = await handler.SetAsync(
            ToElement(new PythonRuntimeProperties { Version = "3.14" }, ShmueliePythonResourcesJsonSerializerContext.Default.PythonRuntimeProperties),
            CreateContext(handler.ResourceType),
            TestContext.Current.CancellationToken);

        Assert.Equal("/opt/python3.14/bin/python3", result.AfterState.GetProperty("executable").GetString());
        Assert.Equal(["executable"], result.ChangedProperties);
        Assert.Equal(["install", "-y", "3.14"], runner.Invocations[1].Arguments);
    }

    [Fact]
    public async Task PythonRuntime_PostInstallVerificationEmpty_Throws()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("pymanager", "/usr/bin/pymanager")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "ok")
            .EnqueueResult(0, "");

        PythonRuntimeHandler handler = new(runner);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.SetAsync(
                ToElement(new PythonRuntimeProperties { Version = "3.14" }, ShmueliePythonResourcesJsonSerializerContext.Default.PythonRuntimeProperties),
                CreateContext(handler.ResourceType),
                TestContext.Current.CancellationToken));
    }
}
