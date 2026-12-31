using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class DevToolsHostTransportTests
{
    [Fact]
    public async Task ManifestPrint_DefaultsToCliAndSupportsDualTransportForAllSeventeenDevToolsResources()
    {
        DscResourceHost host = DevToolsHostFactory.Create(new FakeProcessRunner());
        StringWriter stdout = new();
        StringWriter stderr = new();

        int exitCode = await host.RunAsync(["manifest", "print"], TextReader.Null, stdout, stderr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exitCode);

        DscResourceManifestList? list = JsonSerializer.Deserialize(
            stdout.ToString(),
            DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Equal(12, list.Resources.Count);
        Assert.All(list.Resources, manifest =>
        {
            Assert.Null(manifest.JsonRpc);
            Assert.NotNull(manifest.Get);
            Assert.NotNull(manifest.Test);
            Assert.NotNull(manifest.Set);
            Assert.Contains(manifest.Set.Args!, static a => a is DscWhatIfCommandArgument { WhatIfArg: "--what-if" });
            Assert.Equal(DscReturnKind.StateAndDiff, manifest.Set.WhatIfReturns);
            Assert.Null(manifest.Set.SupportsWhatIf);
            Assert.Null(manifest.WhatIf);
        });

        StringWriter bothOut = new();
        int bothExit = await host.RunAsync(["manifest", "print", "--transport", "both"], TextReader.Null, bothOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, bothExit);

        DscResourceManifestList? bothList = JsonSerializer.Deserialize(
            bothOut.ToString(),
            DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(bothList);
        Assert.Equal(12, bothList.Resources.Count);
        Assert.All(bothList.Resources, manifest =>
        {
            Assert.NotNull(manifest.JsonRpc);
            Assert.Equal("shmuelie-dsc-devtools", manifest.JsonRpc.Executable);
            Assert.Equal(5000UL, manifest.JsonRpc.InitializeTimeoutMs);
            Assert.Equal(2000UL, manifest.JsonRpc.ShutdownTimeoutMs);
            Assert.True(manifest.Set?.SupportsWhatIf);
        });
    }

    [Fact]
    public async Task CliAndJsonRpc_AgreeOnUvToolTest()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("uv", "/usr/bin/uv")
            .EnqueueResult(0, "ruff v0.9.0\n")
            .EnqueueResult(0, "ruff v0.9.0\n");

        DscResourceHost host = DevToolsHostFactory.Create(runner);

        // CLI path (StateAndDiff: line 0 = actualState, line 1 = differing properties)
        StringWriter cliOut = new();
        StringWriter cliErr = new();
        int cliExit = await host.RunAsync(
            ["uv-tool", "test"],
            new StringReader("""{"name":"ruff"}"""),
            cliOut,
            cliErr,
            TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, cliExit);
        string[] cliLines = cliOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(2, cliLines.Length);
        using JsonDocument cliDoc = JsonDocument.Parse(cliLines[0]);
        Assert.True(cliDoc.RootElement.GetProperty("installed").GetBoolean());
        Assert.Equal("[]", cliLines[1]);

        // JSON-RPC path via DscJsonRpcClient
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
                ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolProperties,
                TestContext.Current.CancellationToken);
            Assert.True(rpcTest.InDesiredState);
            Assert.Empty(rpcTest.DifferingProperties);
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }

    [Fact]
    public void ProviderModels_RoundTripAndConvertToUntyped()
    {
        UvToolResource uv = new() { Name = "u", Properties = new UvToolProperties { Name = "ruff", Installed = true } };
        NuGetSourceResource nuget = new() { Name = "n", Properties = new NuGetSourceProperties { Name = "nuget.org", Source = "https://api.nuget.org/v3/index.json", Enabled = true } };
        PythonRuntimeResource py = new() { Name = "py", Properties = new PythonRuntimeProperties { Version = "3.14", Executable = "/usr/bin/python3.14" } };
        ClaudeMcpServersResource claude = new() { Name = "cl", Properties = new ClaudeMcpServersProperties { SourceFile = "/tmp/mcp.json", ClaudeConfigPath = "/tmp/.claude.json", InSync = true } };
        VsCodeUserProfileResource vsc = new() { Name = "vs", Properties = new VsCodeUserProfileProperties { Name = "Work", SourceDir = "/tmp/vsc", UserDataDir = "/tmp/user", Location = "work0001", Configured = true } };
        EdgeLocalStateFlagsResource edge = new() { Name = "ed", Properties = new EdgeLocalStateFlagsProperties { LocalStatePath = "/tmp/Local State", FlagsFile = "/tmp/flags.json", InSync = true } };
        NpmUserConfigResource npm = new() { Name = "np", Properties = new NpmUserConfigProperties { Path = "/tmp/.npmrc", Registry = "https://registry.npmjs.org/", AuthLines = ["@scope:registry=https://example.org/"], InSync = true } };
        NpmPackageResource npmPkg = new() { Name = "npmp", Properties = new NpmPackageProperties { Name = "@scope/tool", Version = "1.2.3", Registry = "https://registry.npmjs.org/", Exist = true, InstalledVersion = "1.2.3" } };
        PipPackageResource pipPkg = new() { Name = "pipp", Properties = new PipPackageProperties { Name = "requests", Version = "2.32.0", IndexUrl = "https://pypi.org/simple", PythonExecutable = "/usr/bin/python3", Exist = true, InstalledVersion = "2.32.0" } };
        PipPackageListResource pipList = new() { Name = "pipl", Properties = new PipPackageListProperties { Packages = [new PipPackageListEntry { Name = "requests", Version = "2.32.0" }], InSync = true, MissingPackages = [] } };
        UvToolListResource uvList = new() { Name = "uvl", Properties = new UvToolListProperties { Tools = [new UvToolListEntry { Name = "ruff", Version = "0.8.4" }], InSync = true, MissingTools = [] } };
        NpmPackageListResource npmList = new() { Name = "npml", Properties = new NpmPackageListProperties { Packages = [new NpmPackageListEntry { Name = "@scope/tool", Version = "1.2.3" }], InSync = true, MissingPackages = [] } };

        Assert.Equal(uv, JsonSerializer.Deserialize(JsonSerializer.Serialize(uv, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolResource));
        Assert.Equal(nuget, JsonSerializer.Deserialize(JsonSerializer.Serialize(nuget, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceResource));
        Assert.Equal(py, JsonSerializer.Deserialize(JsonSerializer.Serialize(py, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PythonRuntimeResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.PythonRuntimeResource));
        Assert.Equal(claude, JsonSerializer.Deserialize(JsonSerializer.Serialize(claude, ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersResource));
        Assert.Equal(vsc, JsonSerializer.Deserialize(JsonSerializer.Serialize(vsc, ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileResource));
        Assert.Equal(edge, JsonSerializer.Deserialize(JsonSerializer.Serialize(edge, ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsResource));
        Assert.Equal(npm, JsonSerializer.Deserialize(JsonSerializer.Serialize(npm, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigResource));
        Assert.Equal(npmPkg, JsonSerializer.Deserialize(JsonSerializer.Serialize(npmPkg, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageResource));
        Assert.Equal(pipPkg, JsonSerializer.Deserialize(JsonSerializer.Serialize(pipPkg, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageResource));
        Assert.Equal(pipList, JsonSerializer.Deserialize(JsonSerializer.Serialize(pipList, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListResource));
        Assert.Equal(uvList, JsonSerializer.Deserialize(JsonSerializer.Serialize(uvList, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolListResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolListResource));
        Assert.Equal(npmList, JsonSerializer.Deserialize(JsonSerializer.Serialize(npmList, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListResource));

        DscConfigurationResource untyped = DscConfigurationResource.FromResource(
            nuget,
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceResource);
        Assert.Equal(NuGetSourceResource.ResourceType, untyped.Type);
    }
}