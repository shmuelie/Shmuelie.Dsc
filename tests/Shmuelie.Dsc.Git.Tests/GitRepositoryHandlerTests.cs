using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.Git;
using Shmuelie.Dsc.Tools.Git;

namespace Shmuelie.Dsc.Git.Tests;

public sealed class GitRepositoryHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-git-tests-" + Guid.NewGuid().ToString("N"));

    public GitRepositoryHandlerTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void UrlNormalizationAndHostExtraction_WorkCorrectly()
    {
        Assert.Equal(
            GitRepositoryHandler.NormalizeRemoteUrl("https://GitHub.com/shmuelie/Shmuelie.Dsc.git/"),
            GitRepositoryHandler.NormalizeRemoteUrl("https://github.com/shmuelie/Shmuelie.Dsc"));
        Assert.Equal("github.com", GitRepositoryHandler.TryExtractHost("https://github.com/shmuelie/repo.git"));
        Assert.Equal("github.com", GitRepositoryHandler.TryExtractHost("git@github.com:shmuelie/repo.git"));
    }

    [Fact]
    public async Task FreshClone_WithSymlinksBranchDepth_AndWhatIf()
    {
        string repoPath = Path.Combine(_root, "nested", "my-repo");
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("git", "/usr/bin/git")
            // actual clone (Get returns absent because .git doesn't exist yet)
            .EnqueueResult(0, "Cloning into ...\n");

        DscResourceHost host = GitHostFactory.Create(runner);
        GitRepositoryProperties desired = new()
        {
            Path = repoPath,
            Url = "https://github.com/shmuelie/demo.git",
            Branch = "main",
            Symlinks = true,
            Depth = 1,
        };
        string payload = JsonSerializer.Serialize(desired, ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties);

        // WhatIf should not invoke git or create directories
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["git-repository", "set", "--what-if"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Empty(runner.Invocations);
        Assert.False(Directory.Exists(repoPath));

        // Actual set invokes git clone with -c core.symlinks=true, --branch, --depth, and --
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["git-repository", "set"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Single(runner.Invocations);
        Assert.Equal(
            ["clone", "-c", "core.symlinks=true", "--branch", "main", "--depth", "1", "--", "https://github.com/shmuelie/demo.git", Path.GetFullPath(repoPath)],
            runner.Invocations[0].Arguments);
    }

    [Fact]
    public async Task ExistingCheckout_IdempotentAndStrictBranchMismatchFailsClosed()
    {
        string repoPath = Path.Combine(_root, "existing");
        Directory.CreateDirectory(Path.Combine(repoPath, ".git"));

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("git", "/usr/bin/git")
            // 1. Idempotent test (URL normalized without .git)
            .EnqueueResult(0, "https://github.com/shmuelie/demo\n")
            .EnqueueResult(0, "main\n")
            .EnqueueResult(0, "0123456789abcdef0123456789abcdef01234567\n")
            // 2. StrictBranch mismatch -> set fails closed
            .EnqueueResult(0, "https://github.com/shmuelie/demo.git\n")
            .EnqueueResult(0, "feature/wip\n")
            .EnqueueResult(0, "0123456789abcdef0123456789abcdef01234567\n");

        DscResourceHost host = GitHostFactory.Create(runner);
        GitRepositoryProperties desired = new()
        {
            Path = repoPath,
            Url = "https://github.com/shmuelie/demo.git",
            Branch = "main",
            StrictBranch = true,
        };
        string payload = JsonSerializer.Serialize(desired, ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties);

        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["git-repository", "test"], new StringReader(payload), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        StringWriter setErr = new();
        Assert.Equal(DscHostExitCodes.Error, await host.RunAsync(["git-repository", "set"], new StringReader(payload), new StringWriter(), setErr, TestContext.Current.CancellationToken));
        Assert.Contains("strictBranch", setErr.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SyncToRemote_CleanFastForwardIgnoresStderrWarnings_AndDirtyTreeRefuses()
    {
        string repoPath = Path.Combine(_root, "sync-repo");
        Directory.CreateDirectory(repoPath);
        await File.WriteAllTextAsync(Path.Combine(repoPath, ".git"), "gitdir: ../.git/worktrees/sync-repo", TestContext.Current.CancellationToken);

        const string oldSha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        const string newSha = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("git", "/usr/bin/git")
            // 1. Clean fast-forward with .gitattributes warning on stderr
            .EnqueueResult(0, "https://github.com/shmuelie/demo.git\n")
            .EnqueueResult(0, "main\n")
            .EnqueueResult(0, oldSha + "\n")
            .EnqueueResult(0, $"{newSha}\trefs/heads/main\n")
            .EnqueueResult(0, "", "warning: .gitattributes CRLF will be replaced\n")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "Updating aaaa..bbbb\n")
            .EnqueueResult(0, "https://github.com/shmuelie/demo.git\n")
            .EnqueueResult(0, "main\n")
            .EnqueueResult(0, newSha + "\n")
            // 2. Dirty working tree refuses fast-forward
            .EnqueueResult(0, "https://github.com/shmuelie/demo.git\n")
            .EnqueueResult(0, "main\n")
            .EnqueueResult(0, oldSha + "\n")
            .EnqueueResult(0, $"{newSha}\trefs/heads/main\n")
            .EnqueueResult(0, " M README.md\n");

        DscResourceHost host = GitHostFactory.Create(runner);
        string payload = JsonSerializer.Serialize(
            new GitRepositoryProperties
            {
                Path = repoPath,
                Url = "https://github.com/shmuelie/demo.git",
                Branch = "main",
                SyncToRemote = true,
            },
            ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties);

        StringWriter okOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["git-repository", "set"], new StringReader(payload), okOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(newSha, okOut.ToString(), StringComparison.Ordinal);

        StringWriter dirtyErr = new();
        Assert.Equal(DscHostExitCodes.Error, await host.RunAsync(["git-repository", "set"], new StringReader(payload), new StringWriter(), dirtyErr, TestContext.Current.CancellationToken));
        Assert.Contains("uncommitted changes", dirtyErr.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SkipIfUnauthenticated_NonGitDirectoryError_MissingGit_AndJsonRpc()
    {
        // 1. skipIfUnauthenticated with gh auth token failure reports compliant
        string privatePath = Path.Combine(_root, "private-repo");
        FakeProcessRunner unauthRunner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            .EnqueueResult(1, "", "not logged in");
        DscResourceHost unauthHost = GitHostFactory.Create(unauthRunner);
        string privatePayload = JsonSerializer.Serialize(
            new GitRepositoryProperties
            {
                Path = privatePath,
                Url = "https://github.com/shmuelie/private.git",
                SkipIfUnauthenticated = true,
                GitHubAuthUser = "shmuelie",
            },
            ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties);
        StringWriter skipOut = new();
        Assert.Equal(DscHostExitCodes.Success, await unauthHost.RunAsync(["git-repository", "test"], new StringReader(privatePayload), skipOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", skipOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 2. Non-empty non-Git existing directory fails closed
        string nonGitDir = Path.Combine(_root, "non-git");
        Directory.CreateDirectory(nonGitDir);
        await File.WriteAllTextAsync(Path.Combine(nonGitDir, "existing.txt"), "keep", TestContext.Current.CancellationToken);
        DscResourceHost gitHost = GitHostFactory.Create(new FakeProcessRunner().WithCommand("git", "/usr/bin/git"));
        string nonGitPayload = JsonSerializer.Serialize(
            new GitRepositoryProperties { Path = nonGitDir, Url = "https://github.com/shmuelie/demo.git" },
            ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties);
        StringWriter nonGitErr = new();
        Assert.Equal(DscHostExitCodes.Error, await gitHost.RunAsync(["git-repository", "set"], new StringReader(nonGitPayload), new StringWriter(), nonGitErr, TestContext.Current.CancellationToken));
        Assert.Contains("non-Git", nonGitErr.ToString(), StringComparison.OrdinalIgnoreCase);

        // 3. Missing git fails closed on set
        DscResourceHost missingGitHost = GitHostFactory.Create(new FakeProcessRunner());
        string missingPayload = JsonSerializer.Serialize(
            new GitRepositoryProperties { Path = Path.Combine(_root, "missing"), Url = "https://github.com/shmuelie/demo.git" },
            ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties);
        Assert.Equal(DscHostExitCodes.Error, await missingGitHost.RunAsync(["git-repository", "set"], new StringReader(missingPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        // 4. JSON-RPC transport + model round-trip
        GitRepositoryResource model = new() { Name = "repo", Properties = new GitRepositoryProperties { Path = "/tmp/repo", Url = "https://github.com/shmuelie/demo.git", Branch = "main", Present = true } };
        string modelJson = JsonSerializer.Serialize(model, ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryResource);
        Assert.Equal(model, JsonSerializer.Deserialize(modelJson, ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryResource));

        using AnonymousPipeServerStream c2sOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream c2sIn = new(PipeDirection.In, c2sOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream s2cOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream s2cIn = new(PipeDirection.In, s2cOut.ClientSafePipeHandle);

        DscJsonRpcServer server = missingGitHost.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(c2sIn, s2cOut, TestContext.Current.CancellationToken);
        await using (DscJsonRpcClient client = new(s2cIn, c2sOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            DscGetResponse getRes = await client.ResourceGetAsync(
                GitRepositoryResource.ResourceType,
                new GitRepositoryProperties { Path = Path.Combine(_root, "rpc-missing"), Url = "https://github.com/shmuelie/demo.git" },
                ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties,
                TestContext.Current.CancellationToken);
            Assert.False(getRes.ActualState.GetProperty("present").GetBoolean());
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }
}