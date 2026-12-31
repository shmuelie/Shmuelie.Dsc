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
        Assert.Equal(20, list.Resources.Count);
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
        Assert.Equal(20, bothList.Resources.Count);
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
        CopilotPluginResource plugin = new() { Name = "p", Properties = new CopilotPluginProperties { Source = "shmuelie/demo", Name = "demo", Installed = true } };
        CopilotMarketplaceResource market = new() { Name = "m", Properties = new CopilotMarketplaceProperties { Name = "skills", Repository = "shmuelie/skills", Installed = true } };
        UvToolResource uv = new() { Name = "u", Properties = new UvToolProperties { Name = "ruff", Installed = true } };
        NuGetSourceResource nuget = new() { Name = "n", Properties = new NuGetSourceProperties { Name = "nuget.org", Source = "https://api.nuget.org/v3/index.json", Enabled = true } };
        PythonRuntimeResource py = new() { Name = "py", Properties = new PythonRuntimeProperties { Version = "3.14", Executable = "/usr/bin/python3.14" } };
        ClaudeMcpServersResource claude = new() { Name = "cl", Properties = new ClaudeMcpServersProperties { SourceFile = "/tmp/mcp.json", ClaudeConfigPath = "/tmp/.claude.json", InSync = true } };
        VsCodeUserProfileResource vsc = new() { Name = "vs", Properties = new VsCodeUserProfileProperties { Name = "Work", SourceDir = "/tmp/vsc", UserDataDir = "/tmp/user", Location = "work0001", Configured = true } };
        EdgeLocalStateFlagsResource edge = new() { Name = "ed", Properties = new EdgeLocalStateFlagsProperties { LocalStatePath = "/tmp/Local State", FlagsFile = "/tmp/flags.json", InSync = true } };
        NpmUserConfigResource npm = new() { Name = "np", Properties = new NpmUserConfigProperties { Path = "/tmp/.npmrc", Registry = "https://registry.npmjs.org/", AuthLines = ["@scope:registry=https://example.org/"], InSync = true } };
        GitHubCliConfigResource ghConfig = new() { Name = "ghc", Properties = new GitHubCliConfigProperties { Key = "git_protocol", Value = "ssh", Host = "github.com", Exist = true } };
        GitHubCliExtensionResource ghExt = new() { Name = "ghe", Properties = new GitHubCliExtensionProperties { Repository = "github/gh-copilot", Name = "copilot", Pin = "v1.1.1", Exist = true, Version = "v1.1.1" } };
        GitHubCliAliasResource ghAlias = new() { Name = "gha", Properties = new GitHubCliAliasProperties { Name = "co", Expansion = "pr checkout", Shell = false, Exist = true } };
        GitHubCliGitCredentialResource ghCred = new() { Name = "ghg", Properties = new GitHubCliGitCredentialProperties { Hostname = "github.com", Force = false, Exist = true } };
        NpmPackageResource npmPkg = new() { Name = "npmp", Properties = new NpmPackageProperties { Name = "@scope/tool", Version = "1.2.3", Registry = "https://registry.npmjs.org/", Exist = true, InstalledVersion = "1.2.3" } };
        PipPackageResource pipPkg = new() { Name = "pipp", Properties = new PipPackageProperties { Name = "requests", Version = "2.32.0", IndexUrl = "https://pypi.org/simple", PythonExecutable = "/usr/bin/python3", Exist = true, InstalledVersion = "2.32.0" } };
        CopilotConfigResource copilotCfg = new() { Name = "ccfg", Properties = new CopilotConfigProperties { Key = "dynamicRetrieval.skills", Value = "on", Exist = true } };
        GitHubReleaseAssetResource ghRel = new() { Name = "ghr", Properties = new GitHubReleaseAssetProperties { Repository = "example/tool", AssetPattern = "tool-*.zip", Destination = "/tmp/tool", Tag = "v1.0.0", Extract = true, InstalledVersion = "v1.0.0" } };
        PipPackageListResource pipList = new() { Name = "pipl", Properties = new PipPackageListProperties { Packages = [new PipPackageListEntry { Name = "requests", Version = "2.32.0" }], InSync = true, MissingPackages = [] } };
        UvToolListResource uvList = new() { Name = "uvl", Properties = new UvToolListProperties { Tools = [new UvToolListEntry { Name = "ruff", Version = "0.8.4" }], InSync = true, MissingTools = [] } };
        NpmPackageListResource npmList = new() { Name = "npml", Properties = new NpmPackageListProperties { Packages = [new NpmPackageListEntry { Name = "@scope/tool", Version = "1.2.3" }], InSync = true, MissingPackages = [] } };

        Assert.Equal(plugin, JsonSerializer.Deserialize(JsonSerializer.Serialize(plugin, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotPluginResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotPluginResource));
        Assert.Equal(market, JsonSerializer.Deserialize(JsonSerializer.Serialize(market, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotMarketplaceResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotMarketplaceResource));
        Assert.Equal(uv, JsonSerializer.Deserialize(JsonSerializer.Serialize(uv, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolResource));
        Assert.Equal(nuget, JsonSerializer.Deserialize(JsonSerializer.Serialize(nuget, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceResource));
        Assert.Equal(py, JsonSerializer.Deserialize(JsonSerializer.Serialize(py, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PythonRuntimeResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.PythonRuntimeResource));
        Assert.Equal(claude, JsonSerializer.Deserialize(JsonSerializer.Serialize(claude, ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersResource));
        Assert.Equal(vsc, JsonSerializer.Deserialize(JsonSerializer.Serialize(vsc, ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileResource));
        Assert.Equal(edge, JsonSerializer.Deserialize(JsonSerializer.Serialize(edge, ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsResource));
        Assert.Equal(npm, JsonSerializer.Deserialize(JsonSerializer.Serialize(npm, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigResource));
        Assert.Equal(ghConfig, JsonSerializer.Deserialize(JsonSerializer.Serialize(ghConfig, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigResource));
        Assert.Equal(ghExt, JsonSerializer.Deserialize(JsonSerializer.Serialize(ghExt, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliExtensionResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliExtensionResource));
        Assert.Equal(ghAlias, JsonSerializer.Deserialize(JsonSerializer.Serialize(ghAlias, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasResource));
        Assert.Equal(ghCred, JsonSerializer.Deserialize(JsonSerializer.Serialize(ghCred, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliGitCredentialResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliGitCredentialResource));
        Assert.Equal(npmPkg, JsonSerializer.Deserialize(JsonSerializer.Serialize(npmPkg, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageResource));
        Assert.Equal(pipPkg, JsonSerializer.Deserialize(JsonSerializer.Serialize(pipPkg, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageResource));
        Assert.Equal(copilotCfg, JsonSerializer.Deserialize(JsonSerializer.Serialize(copilotCfg, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotConfigResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotConfigResource));
        Assert.Equal(ghRel, JsonSerializer.Deserialize(JsonSerializer.Serialize(ghRel, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubReleaseAssetResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubReleaseAssetResource));
        Assert.Equal(pipList, JsonSerializer.Deserialize(JsonSerializer.Serialize(pipList, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListResource));
        Assert.Equal(uvList, JsonSerializer.Deserialize(JsonSerializer.Serialize(uvList, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolListResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolListResource));
        Assert.Equal(npmList, JsonSerializer.Deserialize(JsonSerializer.Serialize(npmList, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListResource), ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListResource));

        DscConfigurationResource untyped = DscConfigurationResource.FromResource(
            nuget,
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceResource);
        Assert.Equal(NuGetSourceResource.ResourceType, untyped.Type);
    }

    [Fact]
    public async Task CliAndJsonRpc_AgreeOnGitHubCliExportAndDelete()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            // CLI export
            .EnqueueResult(0, "co: pr checkout\n")
            // CLI delete
            .EnqueueResult(0, "co: pr checkout\n")
            .EnqueueResult(0, "")
            // JSON-RPC export
            .EnqueueResult(0, "co: pr checkout\n")
            // JSON-RPC delete
            .EnqueueResult(0, "co: pr checkout\n")
            .EnqueueResult(0, "");

        DscResourceHost host = DevToolsHostFactory.Create(runner);

        StringWriter exportOut = new();
        int exportExit = await host.RunAsync(["github-cli-alias", "export"], TextReader.Null, exportOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exportExit);
        using JsonDocument cliExported = JsonDocument.Parse(exportOut.ToString().Trim());
        Assert.Equal("co", cliExported.RootElement.GetProperty("name").GetString());

        int deleteExit = await host.RunAsync(
            ["github-cli-alias", "delete"],
            new StringReader("""{"name":"co"}"""),
            new StringWriter(),
            new StringWriter(),
            TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, deleteExit);

        using AnonymousPipeServerStream clientToServerOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream clientToServerIn = new(PipeDirection.In, clientToServerOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream serverToClientOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream serverToClientIn = new(PipeDirection.In, serverToClientOut.ClientSafePipeHandle);

        DscJsonRpcServer server = host.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(clientToServerIn, serverToClientOut, TestContext.Current.CancellationToken);

        await using (DscJsonRpcClient client = new(serverToClientIn, clientToServerOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            DscConfigurationDocument rpcExport = await client.ResourceExportAsync(
                GitHubCliAliasResource.ResourceType,
                properties: null,
                TestContext.Current.CancellationToken);
            Assert.Single(rpcExport.Resources);
            Assert.Equal("co", rpcExport.Resources[0].Properties!.Value.GetProperty("name").GetString());

            await client.ResourceDeleteAsync(
                GitHubCliAliasResource.ResourceType,
                JsonSerializer.SerializeToElement(
                    new GitHubCliAliasProperties { Name = "co" },
                    ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasProperties),
                TestContext.Current.CancellationToken);

            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }
}