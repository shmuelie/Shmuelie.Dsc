using System.Globalization;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Git;

namespace Shmuelie.Dsc.Tools.Git;

internal sealed class GitRepositoryHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<GitRepositoryProperties>(
        ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties)
{
    public override string ResourceType => GitRepositoryResource.ResourceType;

    public override string CommandName => "git-repository";

    public override string Description => "Ensure a Git repository checkout exists at a target directory without discarding local changes.";

    public override IReadOnlyList<string> Tags => ["Git", "Repository", "Clone"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    internal static bool IsGitWorktree(string path)
    {
        if (!Directory.Exists(path))
        {
            return false;
        }

        string dotGit = System.IO.Path.Combine(path, ".git");
        return Directory.Exists(dotGit) || File.Exists(dotGit);
    }

    internal static string NormalizeRemoteUrl(string url)
    {
        string trimmed = url.Trim().TrimEnd('/');
        if (trimmed.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4];
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == "ssh"))
        {
            string portPart = uri.IsDefaultPort ? string.Empty : $":{uri.Port}";
            return $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}{portPart}{uri.AbsolutePath.TrimEnd('/')}";
        }

        return trimmed;
    }

    internal static string? TryExtractHost(string url)
    {
        if (Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri) && !string.IsNullOrWhiteSpace(uri.Host))
        {
            return uri.Host;
        }

        // SCP-like SSH syntax: git@github.com:owner/repo.git
        int at = url.IndexOf('@');
        int colon = url.IndexOf(':', at + 1);
        if (at >= 0 && colon > at + 1)
        {
            return url[(at + 1)..colon].Trim();
        }

        return null;
    }

    internal static string? ParseLsRemoteSha(string stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return null;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(stdout);
        foreach (string rawLine in clean.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            int tab = line.IndexOfAny(['\t', ' ']);
            string sha = tab > 0 ? line[..tab] : line;
            if (sha.Length >= 40)
            {
                return sha;
            }
        }

        return null;
    }

    protected override async Task<GitRepositoryProperties> GetCoreAsync(
        GitRepositoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string fullPath = System.IO.Path.GetFullPath(desired.Path);
        if (!IsGitWorktree(fullPath))
        {
            return CreateAbsentState(desired);
        }

        string? git = GitHostFactory.ResolveWithRefresh(processRunner, "git");
        if (git is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "git CLI was not found on PATH; reporting present=false.", cancellationToken).ConfigureAwait(false);
            return CreateAbsentState(desired);
        }

        string? actualUrl = await TryRunGitStdoutAsync(git, ["-C", fullPath, "remote", "get-url", "origin"], cancellationToken).ConfigureAwait(false);
        string? currentBranch = await TryRunGitStdoutAsync(git, ["-C", fullPath, "rev-parse", "--abbrev-ref", "HEAD"], cancellationToken).ConfigureAwait(false);
        string? headCommit = await TryRunGitStdoutAsync(git, ["-C", fullPath, "rev-parse", "HEAD"], cancellationToken).ConfigureAwait(false);

        return new GitRepositoryProperties
        {
            Path = desired.Path,
            Url = actualUrl ?? desired.Url,
            Branch = desired.Branch,
            StrictBranch = desired.StrictBranch,
            SyncToRemote = desired.SyncToRemote,
            Symlinks = desired.Symlinks,
            Depth = desired.Depth,
            SkipIfUnauthenticated = desired.SkipIfUnauthenticated,
            GitHubAuthUser = desired.GitHubAuthUser,
            CurrentBranch = currentBranch,
            HeadCommit = headCommit,
            Present = true,
        };
    }

    protected override async Task<DscResourceTestResult<GitRepositoryProperties>> TestCoreAsync(
        GitRepositoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        GitRepositoryProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);

        if (actual.Present != true)
        {
            if (desired.SkipIfUnauthenticated == true
                && !await IsAuthenticatedAsync(desired, context, cancellationToken).ConfigureAwait(false))
            {
                await context.TraceAsync(
                    DscMessageLevel.Warning,
                    $"Skipping absent repository '{desired.Url}' at '{desired.Path}' because authentication is unavailable.",
                    cancellationToken).ConfigureAwait(false);
                return new DscResourceTestResult<GitRepositoryProperties>(actual, true, []);
            }

            return new DscResourceTestResult<GitRepositoryProperties>(actual, false, ["present"]);
        }

        List<string> diff = [];
        if (!StringComparer.OrdinalIgnoreCase.Equals(NormalizeRemoteUrl(actual.Url), NormalizeRemoteUrl(desired.Url)))
        {
            diff.Add("url");
        }

        if (desired.StrictBranch == true
            && !string.IsNullOrWhiteSpace(desired.Branch)
            && !StringComparer.Ordinal.Equals(actual.CurrentBranch, desired.Branch))
        {
            diff.Add("branch");
        }

        if (desired.SyncToRemote == true && diff.Count == 0)
        {
            string? git = GitHostFactory.ResolveWithRefresh(processRunner, "git");
            if (git is not null)
            {
                string fullPath = System.IO.Path.GetFullPath(desired.Path);
                string? remoteSha = await GetRemoteBranchShaAsync(git, fullPath, desired.Branch ?? actual.CurrentBranch, cancellationToken).ConfigureAwait(false);
                if (remoteSha is not null && !StringComparer.OrdinalIgnoreCase.Equals(actual.HeadCommit, remoteSha))
                {
                    diff.Add("headCommit");
                }
            }
        }

        return new DscResourceTestResult<GitRepositoryProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<GitRepositoryProperties>> SetCoreAsync(
        GitRepositoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        DscResourceTestResult<GitRepositoryProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<GitRepositoryProperties>(test.ActualState, test.ActualState, []);
        }

        string fullPath = System.IO.Path.GetFullPath(desired.Path);

        // Existing repo drift checks (fail closed on destructive/ambiguous situations)
        if (test.ActualState.Present == true)
        {
            if (test.DifferingProperties.Contains("url", StringComparer.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Existing Git repository at '{desired.Path}' has origin '{test.ActualState.Url}', which does not match desired '{desired.Url}'. Refusing to overwrite.");
            }

            if (test.DifferingProperties.Contains("branch", StringComparer.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Existing Git repository at '{desired.Path}' is on branch '{test.ActualState.CurrentBranch}' instead of required branch '{desired.Branch}' (strictBranch=true). Refusing to switch branches.");
            }

            if (test.DifferingProperties.Contains("headCommit", StringComparer.Ordinal))
            {
                if (context.ExecutionType == DscExecutionKind.WhatIf)
                {
                    return new DscResourceSetResult<GitRepositoryProperties>(test.ActualState, test.ActualState, ["headCommit"]);
                }

                string git = GitHostFactory.ResolveWithRefresh(processRunner, "git")
                    ?? throw new InvalidOperationException("git CLI is not installed or not found on PATH.");

                await FastForwardCleanTreeAsync(git, fullPath, desired.Branch ?? test.ActualState.CurrentBranch, cancellationToken).ConfigureAwait(false);
                GitRepositoryProperties synced = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
                return new DscResourceSetResult<GitRepositoryProperties>(test.ActualState, synced, ["headCommit"]);
            }
        }

        // Absent repo: ensure target path is not a file or non-empty non-Git directory
        if (File.Exists(fullPath))
        {
            throw new InvalidOperationException($"Cannot clone into '{desired.Path}' because a regular file exists at that path.");
        }

        if (Directory.Exists(fullPath) && Directory.EnumerateFileSystemEntries(fullPath).Any())
        {
            throw new InvalidOperationException($"Cannot clone into '{desired.Path}' because it exists as a non-empty non-Git directory.");
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            GitRepositoryProperties simulated = test.ActualState with
            {
                Url = desired.Url,
                CurrentBranch = desired.Branch,
                Present = true,
            };
            return new DscResourceSetResult<GitRepositoryProperties>(test.ActualState, simulated, ["present"]);
        }

        string gitExe = GitHostFactory.ResolveWithRefresh(processRunner, "git")
            ?? throw new InvalidOperationException("git CLI is not installed or not found on PATH.");

        string? parentDir = System.IO.Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
        {
            Directory.CreateDirectory(parentDir);
        }

        List<string> cloneArgs = ["clone"];
        if (desired.Symlinks == true)
        {
            cloneArgs.Add("-c");
            cloneArgs.Add("core.symlinks=true");
        }

        if (!string.IsNullOrWhiteSpace(desired.Branch))
        {
            cloneArgs.Add("--branch");
            cloneArgs.Add(desired.Branch);
        }

        if (desired.Depth is { } depth)
        {
            cloneArgs.Add("--depth");
            cloneArgs.Add(depth.ToString(CultureInfo.InvariantCulture));
        }

        cloneArgs.Add("--");
        cloneArgs.Add(desired.Url);
        cloneArgs.Add(fullPath);

        DscToolProcessResult cloneResult = await processRunner.RunAsync(gitExe, cloneArgs, timeout: null, cancellationToken).ConfigureAwait(false);
        if (!cloneResult.Found || cloneResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"git clone '{desired.Url}' into '{desired.Path}' failed (exit {cloneResult.ExitCode}): {GitHostFactory.CombineOutput(cloneResult).Trim()}");
        }

        GitRepositoryProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<GitRepositoryProperties>(test.ActualState, after, ["present"]);
    }

    private async Task FastForwardCleanTreeAsync(
        string git,
        string fullPath,
        string? branch,
        CancellationToken cancellationToken)
    {
        // Only inspect stdout so stderr warnings (such as .gitattributes messages) never mark a clean tree dirty.
        DscToolProcessResult statusResult = await processRunner.RunAsync(
            git,
            ["-C", fullPath, "status", "--porcelain"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);
        if (!statusResult.Found || statusResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"git status failed for '{fullPath}' (exit {statusResult.ExitCode}): {GitHostFactory.CombineOutput(statusResult).Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(DscToolProcessRunner.StripAnsiSequences(statusResult.StandardOutput)))
        {
            throw new InvalidOperationException(
                $"Cannot fast-forward repository at '{fullPath}' (syncToRemote=true) because the working tree has uncommitted changes.");
        }

        List<string> fetchArgs = ["-C", fullPath, "fetch", "origin"];
        if (!string.IsNullOrWhiteSpace(branch))
        {
            fetchArgs.Add(branch);
        }

        DscToolProcessResult fetchResult = await processRunner.RunAsync(git, fetchArgs, timeout: null, cancellationToken).ConfigureAwait(false);
        if (!fetchResult.Found || fetchResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"git fetch failed for '{fullPath}' (exit {fetchResult.ExitCode}): {GitHostFactory.CombineOutput(fetchResult).Trim()}");
        }

        DscToolProcessResult mergeResult = await processRunner.RunAsync(
            git,
            ["-C", fullPath, "merge", "--ff-only", "FETCH_HEAD"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);
        if (!mergeResult.Found || mergeResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"git merge --ff-only failed for '{fullPath}' (exit {mergeResult.ExitCode}): {GitHostFactory.CombineOutput(mergeResult).Trim()}");
        }
    }

    private async Task<string?> GetRemoteBranchShaAsync(
        string git,
        string fullPath,
        string? branch,
        CancellationToken cancellationToken)
    {
        List<string> args = ["-C", fullPath, "ls-remote", "--heads", "origin"];
        if (!string.IsNullOrWhiteSpace(branch))
        {
            args.Add($"refs/heads/{branch}");
        }

        DscToolProcessResult result = await processRunner.RunAsync(git, args, timeout: null, cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            return null;
        }

        return ParseLsRemoteSha(result.StandardOutput);
    }

    private async Task<bool> IsAuthenticatedAsync(
        GitRepositoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(desired.GitHubAuthUser))
        {
            string? gh = GitHostFactory.ResolveWithRefresh(processRunner, "gh");
            if (gh is null)
            {
                await context.TraceAsync(DscMessageLevel.Information, "gh CLI not found; GitHub authentication check failed.", cancellationToken).ConfigureAwait(false);
                return false;
            }

            string host = TryExtractHost(desired.Url) ?? "github.com";
            DscToolProcessResult ghResult = await processRunner.RunAsync(
                gh,
                ["auth", "token", "--hostname", host, "--user", desired.GitHubAuthUser],
                timeout: TimeSpan.FromSeconds(15),
                cancellationToken).ConfigureAwait(false);
            return ghResult.Found
                && ghResult.ExitCode == 0
                && !string.IsNullOrWhiteSpace(ghResult.StandardOutput);
        }

        string? git = GitHostFactory.ResolveWithRefresh(processRunner, "git");
        if (git is null)
        {
            return false;
        }

        DscToolProcessResult probe = await processRunner.RunAsync(
            git,
            ["ls-remote", "--exit-code", "--", desired.Url, "HEAD"],
            timeout: TimeSpan.FromSeconds(20),
            cancellationToken).ConfigureAwait(false);
        return probe.Found && probe.ExitCode == 0;
    }

    private async Task<string?> TryRunGitStdoutAsync(
        string git,
        IReadOnlyList<string> args,
        CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(git, args, timeout: null, cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            return null;
        }

        string text = DscToolProcessRunner.StripAnsiSequences(result.StandardOutput).Trim();
        return text.Length > 0 ? text : null;
    }

    private static GitRepositoryProperties CreateAbsentState(GitRepositoryProperties desired) =>
        new()
        {
            Path = desired.Path,
            Url = desired.Url,
            Branch = desired.Branch,
            StrictBranch = desired.StrictBranch,
            SyncToRemote = desired.SyncToRemote,
            Symlinks = desired.Symlinks,
            Depth = desired.Depth,
            SkipIfUnauthenticated = desired.SkipIfUnauthenticated,
            GitHubAuthUser = desired.GitHubAuthUser,
            Present = false,
        };

    private static void ValidateInput(GitRepositoryProperties desired)
    {
        ValidateSingleLine(desired.Path, "path");
        ValidateNonOption(desired.Url, "url");

        if (desired.Branch is not null)
        {
            ValidateNonOption(desired.Branch, "branch");
        }

        if (desired.Depth is < 1)
        {
            throw new DscResourceInputException("Parameter 'depth' must be at least 1.");
        }

        if (desired.GitHubAuthUser is not null)
        {
            ValidateNonOption(desired.GitHubAuthUser, "gitHubAuthUser");
        }
    }

    private static void ValidateSingleLine(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DscResourceInputException($"Parameter '{name}' must be a non-empty string.");
        }

        foreach (char c in value)
        {
            if (char.IsControl(c))
            {
                throw new DscResourceInputException($"Parameter '{name}' contains disallowed control characters.");
            }
        }
    }

    private static void ValidateNonOption(string value, string name)
    {
        ValidateSingleLine(value, name);
        if (value.TrimStart().StartsWith('-'))
        {
            throw new DscResourceInputException($"Parameter '{name}' cannot start with '-'.");
        }
    }
}