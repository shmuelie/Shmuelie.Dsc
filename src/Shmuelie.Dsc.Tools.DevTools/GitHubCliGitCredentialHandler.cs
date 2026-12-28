using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed partial class GitHubCliGitCredentialHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<GitHubCliGitCredentialProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliGitCredentialProperties)
{
    public const string DefaultHostname = "github.com";
    private const string GistHostname = "gist.github.com";

    public override string ResourceType => GitHubCliGitCredentialResource.ResourceType;

    public override string CommandName => "github-cli-git-credential";

    public override string Description => "Ensure Git is configured to use GitHub CLI (gh auth git-credential) as a credential helper for a host.";

    public override IReadOnlyList<string> Tags => ["DevTools", "GitHub", "GitHubCli", "Git", "Credential"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static bool IsGhCredentialHelper(string helperValue)
    {
        if (string.IsNullOrWhiteSpace(helperValue))
        {
            return false;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(helperValue).Trim();
        return GhCredentialHelperRegex().IsMatch(clean);
    }

    internal static IReadOnlyList<string> ParseExportedHostnames(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(output);
        string[] lines = clean.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        List<string> ordered = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (string line in lines)
        {
            int firstSpace = line.IndexOf(' ');
            if (firstSpace <= 0)
            {
                continue;
            }

            string key = line[..firstSpace];
            string value = line[(firstSpace + 1)..];
            if (!IsGhCredentialHelper(value))
            {
                continue;
            }

            Match match = CredentialKeyHostRegex().Match(key);
            if (!match.Success)
            {
                continue;
            }

            string host = match.Groups[1].Value;
            if (seen.Add(host))
            {
                ordered.Add(host);
            }
        }

        if (seen.Contains(DefaultHostname))
        {
            ordered.RemoveAll(static h => StringComparer.OrdinalIgnoreCase.Equals(h, GistHostname));
        }

        return ordered;
    }

    protected override async Task<GitHubCliGitCredentialProperties> GetCoreAsync(
        GitHubCliGitCredentialProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string hostname = ResolveAndValidateHostname(desired.Hostname);

        string? git = GitHubCliUtilities.ResolveGit(processRunner);
        if (git is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "git CLI was not found on PATH; reporting _exist=false.", cancellationToken).ConfigureAwait(false);
            return new GitHubCliGitCredentialProperties
            {
                Hostname = hostname,
                Force = desired.Force,
                Exist = false,
            };
        }

        IReadOnlyList<string> primaryHelpers = await GetGlobalCredentialHelpersAsync(git, hostname, cancellationToken).ConfigureAwait(false);
        bool primaryConfigured = HasGhHelper(primaryHelpers);

        bool configured = primaryConfigured;
        if (configured && StringComparer.OrdinalIgnoreCase.Equals(hostname, DefaultHostname))
        {
            IReadOnlyList<string> gistHelpers = await GetGlobalCredentialHelpersAsync(git, GistHostname, cancellationToken).ConfigureAwait(false);
            configured = HasGhHelper(gistHelpers);
        }

        return new GitHubCliGitCredentialProperties
        {
            Hostname = hostname,
            Force = desired.Force,
            Exist = configured,
        };
    }

    protected override async Task<DscResourceTestResult<GitHubCliGitCredentialProperties>> TestCoreAsync(
        GitHubCliGitCredentialProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        GitHubCliGitCredentialProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;
        bool inDesiredState = (actual.Exist ?? false) == desiredExist;
        return new DscResourceTestResult<GitHubCliGitCredentialProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["_exist"]);
    }

    protected override async Task<DscResourceSetResult<GitHubCliGitCredentialProperties>> SetCoreAsync(
        GitHubCliGitCredentialProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string hostname = ResolveAndValidateHostname(desired.Hostname);
        DscResourceTestResult<GitHubCliGitCredentialProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<GitHubCliGitCredentialProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            GitHubCliGitCredentialProperties simulated = new()
            {
                Hostname = hostname,
                Force = desired.Force,
                Exist = desiredExist,
            };
            return new DscResourceSetResult<GitHubCliGitCredentialProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        if (desiredExist)
        {
            string gh = GitHubCliUtilities.ResolveGh(processRunner)
                ?? throw new InvalidOperationException("gh CLI was not found on PATH.");

            List<string> args = ["auth", "setup-git", "--hostname", hostname];
            if (desired.Force == true)
            {
                args.Add("--force");
            }

            DscToolProcessResult result = await processRunner.RunAsync(gh, args, timeout: null, cancellationToken).ConfigureAwait(false);
            string combined = DevToolsHostFactory.CombineOutput(result);
            if (!result.Found || result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"gh auth setup-git for '{hostname}' failed (exit {result.ExitCode}): {combined.Trim()}");
            }
        }
        else
        {
            await RemoveGhHelpersForHostAsync(hostname, cancellationToken).ConfigureAwait(false);
        }

        GitHubCliGitCredentialProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<GitHubCliGitCredentialProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override async Task DeleteCoreAsync(
        GitHubCliGitCredentialProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string hostname = ResolveAndValidateHostname(desired.Hostname);
        await RemoveGhHelpersForHostAsync(hostname, cancellationToken).ConfigureAwait(false);
    }

    protected override async Task<DscConfigurationDocument> ExportCoreAsync(
        GitHubCliGitCredentialProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? git = GitHubCliUtilities.ResolveGit(processRunner);
        if (git is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "git CLI was not found on PATH; exporting 0 credential helpers.", cancellationToken).ConfigureAwait(false);
            return GitHubCliUtilities.EmptyExportDocument();
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            git,
            ["config", "--global", "--get-regexp", @"^credential\.https://.+\.helper$"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!result.Found)
        {
            throw new InvalidOperationException("Failed to invoke git CLI.");
        }

        if (result.ExitCode == 1 && string.IsNullOrWhiteSpace(result.StandardError))
        {
            return GitHubCliUtilities.EmptyExportDocument();
        }

        if (result.ExitCode != 0)
        {
            string combined = DevToolsHostFactory.CombineOutput(result);
            throw new InvalidOperationException($"git config --get-regexp failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        IReadOnlyList<string> hosts = ParseExportedHostnames(result.StandardOutput);
        List<GitHubCliGitCredentialResource> resources = new(hosts.Count);
        foreach (string host in hosts)
        {
            resources.Add(new GitHubCliGitCredentialResource
            {
                Name = $"gh-git-credential-{host}",
                Properties = new GitHubCliGitCredentialProperties
                {
                    Hostname = host,
                    Exist = true,
                },
            });
        }

        return GitHubCliUtilities.CreateExportDocument(
            resources,
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliGitCredentialResource);
    }

    private async Task<IReadOnlyList<string>> GetGlobalCredentialHelpersAsync(string git, string hostname, CancellationToken cancellationToken)
    {
        string key = GetCredentialHelperKey(hostname);
        DscToolProcessResult result = await processRunner.RunAsync(
            git,
            ["config", "--global", "--get-all", key],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!result.Found)
        {
            throw new InvalidOperationException("Failed to invoke git CLI.");
        }

        if (result.ExitCode == 1 && string.IsNullOrWhiteSpace(result.StandardError))
        {
            return [];
        }

        if (result.ExitCode != 0)
        {
            string combined = DevToolsHostFactory.CombineOutput(result);
            throw new InvalidOperationException($"git config --get-all '{key}' failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(result.StandardOutput);
        if (string.IsNullOrEmpty(clean))
        {
            return [];
        }

        // Preserve empty lines because `gh auth setup-git` writes an explicit empty helper reset entry.
        string[] raw = clean.Split(["\r\n", "\n"], StringSplitOptions.None);
        int count = raw.Length;
        if (count > 0 && raw[count - 1].Length == 0)
        {
            count--;
        }

        List<string> values = new(count);
        for (int i = 0; i < count; i++)
        {
            values.Add(raw[i]);
        }

        return values;
    }

    private async Task RemoveGhHelpersForHostAsync(string hostname, CancellationToken cancellationToken)
    {
        string git = GitHubCliUtilities.ResolveGit(processRunner)
            ?? throw new InvalidOperationException("git CLI was not found on PATH.");

        await RemoveGhHelpersFromKeyAsync(git, hostname, cancellationToken).ConfigureAwait(false);
        if (StringComparer.OrdinalIgnoreCase.Equals(hostname, DefaultHostname))
        {
            await RemoveGhHelpersFromKeyAsync(git, GistHostname, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task RemoveGhHelpersFromKeyAsync(string git, string hostname, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> existing = await GetGlobalCredentialHelpersAsync(git, hostname, cancellationToken).ConfigureAwait(false);
        if (!HasGhHelper(existing))
        {
            return;
        }

        string key = GetCredentialHelperKey(hostname);
        bool hasNonGhHelper = false;
        bool hasEmptyReset = false;
        foreach (string entry in existing)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                hasEmptyReset = true;
            }
            else if (!IsGhCredentialHelper(entry))
            {
                hasNonGhHelper = true;
            }
        }

        DscToolProcessResult unsetGh = await processRunner.RunAsync(
            git,
            ["config", "--global", "--unset-all", key, @"auth[[:space:]]+git-credential"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);
        if (!unsetGh.Found || (unsetGh.ExitCode != 0 && unsetGh.ExitCode != 5))
        {
            string combined = DevToolsHostFactory.CombineOutput(unsetGh);
            throw new InvalidOperationException($"git config --unset-all '{key}' failed (exit {unsetGh.ExitCode}): {combined.Trim()}");
        }

        // Remove the companion empty reset helper entry only when no unrelated credential helpers remain.
        if (hasEmptyReset && !hasNonGhHelper)
        {
            DscToolProcessResult unsetEmpty = await processRunner.RunAsync(
                git,
                ["config", "--global", "--unset-all", key, "^$"],
                timeout: null,
                cancellationToken).ConfigureAwait(false);
            if (!unsetEmpty.Found || (unsetEmpty.ExitCode != 0 && unsetEmpty.ExitCode != 5))
            {
                string combined = DevToolsHostFactory.CombineOutput(unsetEmpty);
                throw new InvalidOperationException($"git config --unset-all '{key}' empty reset entry failed (exit {unsetEmpty.ExitCode}): {combined.Trim()}");
            }
        }
    }

    private static bool HasGhHelper(IReadOnlyList<string> helpers)
    {
        foreach (string helper in helpers)
        {
            if (IsGhCredentialHelper(helper))
            {
                return true;
            }
        }

        return false;
    }

    private static string GetCredentialHelperKey(string hostname)
    {
        return $"credential.https://{hostname}.helper";
    }

    private static string ResolveAndValidateHostname(string? hostname)
    {
        if (hostname is null)
        {
            return DefaultHostname;
        }

        GitHubCliUtilities.ValidateIdentifier(hostname, "hostname");
        return hostname.Trim();
    }

    [GeneratedRegex(@"^!.*(?<![A-Za-z0-9_.-])gh(?:\.exe)?['""\s]+auth\s+git-credential(?:\s|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GhCredentialHelperRegex();

    [GeneratedRegex(@"^credential\.https://([^/]+)\.helper$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CredentialKeyHostRegex();
}
