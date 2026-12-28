using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Yaml;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class GitHubCliAliasHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<GitHubCliAliasProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasProperties)
{
    internal sealed record ParsedAlias(string Name, string Expansion, bool Shell);

    public override string ResourceType => GitHubCliAliasResource.ResourceType;

    public override string CommandName => "github-cli-alias";

    public override string Description => "Manage a GitHub CLI (gh) command or shell alias.";

    public override IReadOnlyList<string> Tags => ["DevTools", "GitHub", "GitHubCli", "Alias"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static (string Expansion, bool Shell) NormalizeExpansion(string rawExpansion, bool? requestedShell)
    {
        if (rawExpansion.StartsWith('!'))
        {
            return (rawExpansion[1..], true);
        }

        return (rawExpansion, requestedShell ?? false);
    }

    internal static IReadOnlyList<ParsedAlias> ParseAliasList(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(output).Trim();
        if (string.IsNullOrEmpty(clean) || clean.StartsWith("no aliases configured", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        JsonElement root = DscYamlSerializer.ToJsonElement(clean);
        if (root.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        List<ParsedAlias> results = [];
        foreach (JsonProperty prop in root.EnumerateObject())
        {
            string rawValue = prop.Value.ValueKind switch
            {
                JsonValueKind.String => prop.Value.GetString() ?? string.Empty,
                JsonValueKind.Null => string.Empty,
                _ => prop.Value.GetRawText(),
            };

            (string expansion, bool shell) = NormalizeExpansion(rawValue, requestedShell: false);
            results.Add(new ParsedAlias(prop.Name, expansion, shell));
        }

        return results;
    }

    protected override async Task<GitHubCliAliasProperties> GetCoreAsync(
        GitHubCliAliasProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        GitHubCliUtilities.ValidateIdentifier(desired.Name, "name", allowSpaces: true);

        string? gh = GitHubCliUtilities.ResolveGh(processRunner);
        if (gh is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "gh CLI was not found on PATH; reporting _exist=false.", cancellationToken).ConfigureAwait(false);
            return new GitHubCliAliasProperties
            {
                Name = desired.Name,
                Exist = false,
            };
        }

        IReadOnlyList<ParsedAlias> aliases = await ListAliasesAsync(gh, cancellationToken).ConfigureAwait(false);
        ParsedAlias? match = null;
        foreach (ParsedAlias alias in aliases)
        {
            if (StringComparer.Ordinal.Equals(alias.Name, desired.Name))
            {
                match = alias;
                break;
            }
        }

        if (match is null)
        {
            return new GitHubCliAliasProperties
            {
                Name = desired.Name,
                Exist = false,
            };
        }

        return new GitHubCliAliasProperties
        {
            Name = match.Name,
            Expansion = match.Expansion,
            Shell = match.Shell,
            Exist = true,
        };
    }

    protected override async Task<DscResourceTestResult<GitHubCliAliasProperties>> TestCoreAsync(
        GitHubCliAliasProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        (string? normalizedExpansion, bool desiredShell) = ValidateForDesiredState(desired);
        GitHubCliAliasProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;

        List<string> diff = [];
        if (desiredExist)
        {
            if (actual.Exist != true)
            {
                diff.Add("_exist");
            }

            if (!StringComparer.Ordinal.Equals(actual.Expansion, normalizedExpansion))
            {
                diff.Add("expansion");
            }

            if ((actual.Shell ?? false) != desiredShell)
            {
                diff.Add("shell");
            }
        }
        else if (actual.Exist == true)
        {
            diff.Add("_exist");
        }

        return new DscResourceTestResult<GitHubCliAliasProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<GitHubCliAliasProperties>> SetCoreAsync(
        GitHubCliAliasProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        (string? normalizedExpansion, bool desiredShell) = ValidateForDesiredState(desired);
        DscResourceTestResult<GitHubCliAliasProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<GitHubCliAliasProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            GitHubCliAliasProperties simulated = desiredExist
                ? new GitHubCliAliasProperties
                {
                    Name = desired.Name,
                    Expansion = normalizedExpansion,
                    Shell = desiredShell,
                    Exist = true,
                }
                : new GitHubCliAliasProperties
                {
                    Name = desired.Name,
                    Exist = false,
                };
            return new DscResourceSetResult<GitHubCliAliasProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        string gh = GitHubCliUtilities.ResolveGh(processRunner)
            ?? throw new InvalidOperationException("gh CLI was not found on PATH.");

        if (desiredExist)
        {
            List<string> args = ["alias", "set", desired.Name, normalizedExpansion!, "--clobber"];
            if (desiredShell)
            {
                args.Add("--shell");
            }

            DscToolProcessResult setResult = await processRunner.RunAsync(gh, args, timeout: null, cancellationToken).ConfigureAwait(false);
            string combined = DevToolsHostFactory.CombineOutput(setResult);
            if (!setResult.Found || setResult.ExitCode != 0)
            {
                throw new InvalidOperationException($"gh alias set '{desired.Name}' failed (exit {setResult.ExitCode}): {combined.Trim()}");
            }
        }
        else
        {
            await DeleteAliasAsync(gh, desired.Name, cancellationToken).ConfigureAwait(false);
        }

        GitHubCliAliasProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<GitHubCliAliasProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override async Task DeleteCoreAsync(
        GitHubCliAliasProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        GitHubCliUtilities.ValidateIdentifier(desired.Name, "name", allowSpaces: true);
        GitHubCliAliasProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.Exist != true)
        {
            return;
        }

        string gh = GitHubCliUtilities.ResolveGh(processRunner)
            ?? throw new InvalidOperationException("gh CLI was not found on PATH.");
        await DeleteAliasAsync(gh, desired.Name, cancellationToken).ConfigureAwait(false);
    }

    protected override async Task<DscConfigurationDocument> ExportCoreAsync(
        GitHubCliAliasProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? gh = GitHubCliUtilities.ResolveGh(processRunner);
        if (gh is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "gh CLI was not found on PATH; exporting 0 aliases.", cancellationToken).ConfigureAwait(false);
            return GitHubCliUtilities.EmptyExportDocument();
        }

        IReadOnlyList<ParsedAlias> aliases = await ListAliasesAsync(gh, cancellationToken).ConfigureAwait(false);
        List<GitHubCliAliasResource> resources = new(aliases.Count);
        foreach (ParsedAlias alias in aliases)
        {
            resources.Add(new GitHubCliAliasResource
            {
                Name = $"gh-alias-{alias.Name.Replace(' ', '-')}",
                Properties = new GitHubCliAliasProperties
                {
                    Name = alias.Name,
                    Expansion = alias.Expansion,
                    Shell = alias.Shell,
                    Exist = true,
                },
            });
        }

        return GitHubCliUtilities.CreateExportDocument(
            resources,
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasResource);
    }

    private async Task<IReadOnlyList<ParsedAlias>> ListAliasesAsync(string gh, CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(gh, ["alias", "list"], timeout: null, cancellationToken).ConfigureAwait(false);
        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException($"gh alias list failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        return ParseAliasList(result.StandardOutput);
    }

    private async Task DeleteAliasAsync(string gh, string name, CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(gh, ["alias", "delete", name], timeout: null, cancellationToken).ConfigureAwait(false);
        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException($"gh alias delete '{name}' failed (exit {result.ExitCode}): {combined.Trim()}");
        }
    }

    private static (string? NormalizedExpansion, bool Shell) ValidateForDesiredState(GitHubCliAliasProperties desired)
    {
        GitHubCliUtilities.ValidateIdentifier(desired.Name, "name", allowSpaces: true);
        bool desiredExist = desired.Exist ?? true;
        if (!desiredExist)
        {
            return (null, desired.Shell ?? false);
        }

        if (desired.Expansion is null)
        {
            throw new DscResourceInputException("Parameter 'expansion' is required when '_exist' is true.");
        }

        GitHubCliUtilities.ValidateSingleLineValue(desired.Expansion, "expansion", allowEmpty: false);
        (string normalized, bool shell) = NormalizeExpansion(desired.Expansion, desired.Shell);
        GitHubCliUtilities.ValidateSingleLineValue(normalized, "expansion", allowEmpty: false);
        return (normalized, shell);
    }
}
