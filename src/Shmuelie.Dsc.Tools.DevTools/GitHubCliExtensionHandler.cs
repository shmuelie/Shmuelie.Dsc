using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class GitHubCliExtensionHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<GitHubCliExtensionProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliExtensionProperties)
{
    internal sealed record InstalledExtension(string ShortName, string Repository, string? Version);

    public override string ResourceType => GitHubCliExtensionResource.ResourceType;

    public override string CommandName => "github-cli-extension";

    public override string Description => "Manage a GitHub CLI (gh) extension.";

    public override IReadOnlyList<string> Tags => ["DevTools", "GitHub", "GitHubCli", "Extension"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static string ResolveShortName(string repository, string? explicitName)
    {
        string candidate;
        if (!string.IsNullOrWhiteSpace(explicitName))
        {
            candidate = explicitName.Trim();
        }
        else
        {
            string normalized = NormalizeRepository(repository);
            int lastSlash = normalized.LastIndexOf('/');
            candidate = lastSlash >= 0 ? normalized[(lastSlash + 1)..] : normalized;
        }

        if (candidate.StartsWith("gh-", StringComparison.OrdinalIgnoreCase) && candidate.Length > 3)
        {
            candidate = candidate[3..];
        }

        return string.IsNullOrWhiteSpace(candidate) ? repository.Trim() : candidate;
    }

    internal static string NormalizeRepository(string repository)
    {
        string trimmed = repository.Trim().TrimEnd('/');
        if (trimmed.EndsWith(".git", StringComparison.OrdinalIgnoreCase) && trimmed.Length > 4)
        {
            trimmed = trimmed[..^4];
        }

        return trimmed;
    }

    internal static IReadOnlyList<InstalledExtension> ParseExtensionList(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(output);
        string[] lines = clean.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        List<InstalledExtension> results = [];

        foreach (string line in lines)
        {
            string[] parts = line.Split('\t');
            if (parts.Length < 2)
            {
                continue;
            }

            string rawName = parts[0].Trim();
            string repo = parts[1].Trim();
            string? version = parts.Length >= 3 ? parts[2].Trim() : null;
            if (string.IsNullOrEmpty(version))
            {
                version = null;
            }

            if (string.IsNullOrEmpty(rawName) || string.IsNullOrEmpty(repo))
            {
                continue;
            }

            string shortName = rawName.StartsWith("gh ", StringComparison.OrdinalIgnoreCase)
                ? rawName[3..].Trim()
                : rawName;
            if (shortName.StartsWith("gh-", StringComparison.OrdinalIgnoreCase) && shortName.Length > 3)
            {
                shortName = shortName[3..];
            }

            results.Add(new InstalledExtension(shortName, repo, version));
        }

        return results;
    }

    protected override async Task<GitHubCliExtensionProperties> GetCoreAsync(
        GitHubCliExtensionProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string shortName = ResolveShortName(desired.Repository, desired.Name);

        string? gh = GitHubCliUtilities.ResolveGh(processRunner);
        if (gh is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "gh CLI was not found on PATH; reporting _exist=false.", cancellationToken).ConfigureAwait(false);
            return new GitHubCliExtensionProperties
            {
                Repository = desired.Repository,
                Name = shortName,
                Pin = desired.Pin,
                Exist = false,
            };
        }

        IReadOnlyList<InstalledExtension> installed = await ListExtensionsAsync(gh, cancellationToken).ConfigureAwait(false);
        InstalledExtension? match = FindMatch(installed, desired.Repository, shortName);

        return new GitHubCliExtensionProperties
        {
            Repository = desired.Repository,
            Name = match?.ShortName ?? shortName,
            Pin = desired.Pin,
            Exist = match is not null,
            Version = match?.Version,
        };
    }

    protected override async Task<DscResourceTestResult<GitHubCliExtensionProperties>> TestCoreAsync(
        GitHubCliExtensionProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        GitHubCliExtensionProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;

        List<string> diff = [];
        if (desiredExist)
        {
            if (actual.Exist != true)
            {
                diff.Add("_exist");
            }
            else if (desired.Pin is not null && !StringComparer.OrdinalIgnoreCase.Equals(actual.Version, desired.Pin))
            {
                diff.Add("pin");
            }
        }
        else if (actual.Exist == true)
        {
            diff.Add("_exist");
        }

        return new DscResourceTestResult<GitHubCliExtensionProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<GitHubCliExtensionProperties>> SetCoreAsync(
        GitHubCliExtensionProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        DscResourceTestResult<GitHubCliExtensionProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<GitHubCliExtensionProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        string shortName = test.ActualState.Name ?? ResolveShortName(desired.Repository, desired.Name);

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            GitHubCliExtensionProperties simulated = desiredExist
                ? new GitHubCliExtensionProperties
                {
                    Repository = desired.Repository,
                    Name = shortName,
                    Pin = desired.Pin,
                    Exist = true,
                    Version = desired.Pin ?? test.ActualState.Version,
                }
                : new GitHubCliExtensionProperties
                {
                    Repository = desired.Repository,
                    Name = shortName,
                    Pin = desired.Pin,
                    Exist = false,
                };
            return new DscResourceSetResult<GitHubCliExtensionProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        string gh = GitHubCliUtilities.ResolveGh(processRunner)
            ?? throw new InvalidOperationException("gh CLI was not found on PATH.");

        if (desiredExist)
        {
            List<string> args = ["extension", "install", desired.Repository];
            if (desired.Pin is not null)
            {
                args.Add("--pin");
                args.Add(desired.Pin);
            }

            if (test.ActualState.Exist == true)
            {
                args.Add("--force");
            }

            DscToolProcessResult installResult = await processRunner.RunAsync(gh, args, timeout: null, cancellationToken).ConfigureAwait(false);
            string combined = DevToolsHostFactory.CombineOutput(installResult);
            if (!installResult.Found || installResult.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"gh extension install '{desired.Repository}' failed (exit {installResult.ExitCode}): {combined.Trim()}");
            }
        }
        else
        {
            await RemoveExtensionAsync(gh, shortName, cancellationToken).ConfigureAwait(false);
        }

        GitHubCliExtensionProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<GitHubCliExtensionProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override async Task DeleteCoreAsync(
        GitHubCliExtensionProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        GitHubCliExtensionProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.Exist != true)
        {
            return;
        }

        string gh = GitHubCliUtilities.ResolveGh(processRunner)
            ?? throw new InvalidOperationException("gh CLI was not found on PATH.");
        string shortName = actual.Name ?? ResolveShortName(desired.Repository, desired.Name);
        await RemoveExtensionAsync(gh, shortName, cancellationToken).ConfigureAwait(false);
    }

    protected override async Task<DscConfigurationDocument> ExportCoreAsync(
        GitHubCliExtensionProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? gh = GitHubCliUtilities.ResolveGh(processRunner);
        if (gh is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "gh CLI was not found on PATH; exporting 0 extensions.", cancellationToken).ConfigureAwait(false);
            return GitHubCliUtilities.EmptyExportDocument();
        }

        IReadOnlyList<InstalledExtension> installed = await ListExtensionsAsync(gh, cancellationToken).ConfigureAwait(false);
        List<GitHubCliExtensionResource> resources = new(installed.Count);
        foreach (InstalledExtension ext in installed)
        {
            resources.Add(new GitHubCliExtensionResource
            {
                Name = $"gh-ext-{ext.ShortName}",
                Properties = new GitHubCliExtensionProperties
                {
                    Repository = ext.Repository,
                    Name = ext.ShortName,
                    Exist = true,
                    Version = ext.Version,
                },
            });
        }

        return GitHubCliUtilities.CreateExportDocument(
            resources,
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliExtensionResource);
    }

    private async Task<IReadOnlyList<InstalledExtension>> ListExtensionsAsync(string gh, CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(gh, ["extension", "list"], timeout: null, cancellationToken).ConfigureAwait(false);
        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException($"gh extension list failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        return ParseExtensionList(result.StandardOutput);
    }

    private async Task RemoveExtensionAsync(string gh, string shortName, CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(gh, ["extension", "remove", shortName], timeout: null, cancellationToken).ConfigureAwait(false);
        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException($"gh extension remove '{shortName}' failed (exit {result.ExitCode}): {combined.Trim()}");
        }
    }

    private static InstalledExtension? FindMatch(IReadOnlyList<InstalledExtension> installed, string repository, string shortName)
    {
        string normalizedDesiredRepo = NormalizeRepository(repository);
        foreach (InstalledExtension ext in installed)
        {
            if (StringComparer.OrdinalIgnoreCase.Equals(NormalizeRepository(ext.Repository), normalizedDesiredRepo)
                || StringComparer.OrdinalIgnoreCase.Equals(ext.ShortName, shortName))
            {
                return ext;
            }
        }

        return null;
    }

    private static void ValidateInput(GitHubCliExtensionProperties desired)
    {
        GitHubCliUtilities.ValidateIdentifier(desired.Repository, "repository");
        if (desired.Name is not null)
        {
            GitHubCliUtilities.ValidateIdentifier(desired.Name, "name");
        }

        if (desired.Pin is not null)
        {
            GitHubCliUtilities.ValidateIdentifier(desired.Pin, "pin");
        }
    }
}
