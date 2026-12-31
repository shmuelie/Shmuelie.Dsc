using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.GitHub;
using Shmuelie.Dsc.Tools.GitHub;

namespace Shmuelie.Dsc.GitHub.Tests;

public sealed class GitHubHostTransportTests
{
    [Fact]
    public async Task ManifestPrint_SupportsCliAndDualTransportForAllFiveGitHubResources()
    {
        DscResourceHost host = GitHubHostFactory.Create(new FakeProcessRunner());
        StringWriter stdout = new();

        int exitCode = await host.RunAsync(["manifest", "print"], TextReader.Null, stdout, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exitCode);

        DscResourceManifestList? list = JsonSerializer.Deserialize(stdout.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Equal(5, list.Resources.Count);
        Assert.All(list.Resources, manifest => Assert.StartsWith("Shmuelie.Dsc.GitHub/", manifest.Type, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CliAndJsonRpc_AgreeOnGitHubCliExportAndDelete()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            .EnqueueResult(0, "co: pr checkout\n")
            .EnqueueResult(0, "co: pr checkout\n")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "co: pr checkout\n")
            .EnqueueResult(0, "co: pr checkout\n")
            .EnqueueResult(0, "");

        DscResourceHost host = GitHubHostFactory.Create(runner);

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
                    ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliAliasProperties),
                TestContext.Current.CancellationToken);

            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }
}
