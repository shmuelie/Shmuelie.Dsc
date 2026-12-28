using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class GitHubCliConfigHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<GitHubCliConfigProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigProperties),
      IDscResourceHandler
{
    public override string ResourceType => GitHubCliConfigResource.ResourceType;

    public override string CommandName => "github-cli-config";

    public override string Description => "Manage a GitHub CLI (gh) configuration setting globally or per host.";

    public override IReadOnlyList<string> Tags => ["DevTools", "GitHub", "GitHubCli", "Config"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static IReadOnlyList<(string Key, string Value)> ParseConfigList(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(output);
        string[] lines = clean.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        List<(string Key, string Value)> results = [];

        foreach (string line in lines)
        {
            int separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            string key = line[..separator].Trim();
            string value = line[(separator + 1)..];
            if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(value))
            {
                results.Add((key, value));
            }
        }

        return results;
    }

    protected override async Task<GitHubCliConfigProperties> GetCoreAsync(
        GitHubCliConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateKeyAndHost(desired);

        string? gh = GitHubCliUtilities.ResolveGh(processRunner);
        if (gh is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "gh CLI was not found on PATH; reporting _exist=false.", cancellationToken).ConfigureAwait(false);
            return new GitHubCliConfigProperties
            {
                Key = desired.Key,
                Host = desired.Host,
                Exist = false,
            };
        }

        List<string> args = ["config", "get", desired.Key];
        if (desired.Host is not null)
        {
            args.Add("--host");
            args.Add(desired.Host);
        }

        DscToolProcessResult result = await processRunner.RunAsync(gh, args, timeout: null, cancellationToken).ConfigureAwait(false);
        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found)
        {
            throw new InvalidOperationException($"Failed to invoke gh CLI: {combined.Trim()}");
        }

        if (result.ExitCode != 0)
        {
            if (combined.Contains("could not find key", StringComparison.OrdinalIgnoreCase)
                || combined.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                return new GitHubCliConfigProperties
                {
                    Key = desired.Key,
                    Host = desired.Host,
                    Exist = false,
                };
            }

            throw new InvalidOperationException($"gh config get failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        string value = DscToolProcessRunner.StripAnsiSequences(result.StandardOutput).TrimEnd('\r', '\n');
        if (string.IsNullOrEmpty(value))
        {
            return new GitHubCliConfigProperties
            {
                Key = desired.Key,
                Host = desired.Host,
                Exist = false,
            };
        }

        return new GitHubCliConfigProperties
        {
            Key = desired.Key,
            Host = desired.Host,
            Value = value,
            Exist = true,
        };
    }

    protected override async Task<DscResourceTestResult<GitHubCliConfigProperties>> TestCoreAsync(
        GitHubCliConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateForDesiredState(desired);
        GitHubCliConfigProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;

        List<string> diff = [];
        if (desiredExist)
        {
            if (actual.Exist != true)
            {
                diff.Add("_exist");
            }

            if (!StringComparer.Ordinal.Equals(actual.Value, desired.Value))
            {
                diff.Add("value");
            }
        }
        else if (actual.Exist == true)
        {
            diff.Add("_exist");
        }

        return new DscResourceTestResult<GitHubCliConfigProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<GitHubCliConfigProperties>> SetCoreAsync(
        GitHubCliConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateForDesiredState(desired);
        DscResourceTestResult<GitHubCliConfigProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<GitHubCliConfigProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            GitHubCliConfigProperties simulated = desiredExist
                ? new GitHubCliConfigProperties { Key = desired.Key, Host = desired.Host, Value = desired.Value, Exist = true }
                : new GitHubCliConfigProperties { Key = desired.Key, Host = desired.Host, Exist = false };
            return new DscResourceSetResult<GitHubCliConfigProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        await RunConfigSetAsync(desired.Key, desiredExist ? desired.Value! : string.Empty, desired.Host, clearing: !desiredExist, cancellationToken).ConfigureAwait(false);
        GitHubCliConfigProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<GitHubCliConfigProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override async Task DeleteCoreAsync(
        GitHubCliConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateKeyAndHost(desired);
        GitHubCliConfigProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.Exist != true)
        {
            return;
        }

        await RunConfigSetAsync(desired.Key, string.Empty, desired.Host, clearing: true, cancellationToken).ConfigureAwait(false);
    }

    Task<DscConfigurationDocument> IDscResourceHandler.ExportAsync(
        JsonElement? properties,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string? host = null;
        if (properties is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined } element)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new DscResourceInputException($"Resource '{ResourceType}' export filter must be a JSON object.");
            }

            if (element.TryGetProperty("host", out JsonElement hostElement) && hostElement.ValueKind != JsonValueKind.Null)
            {
                if (hostElement.ValueKind != JsonValueKind.String)
                {
                    throw new DscResourceInputException("Parameter 'host' must be a string.");
                }

                host = hostElement.GetString();
            }
        }

        return ExportHostAsync(host, context, cancellationToken);
    }

    protected override Task<DscConfigurationDocument> ExportCoreAsync(
        GitHubCliConfigProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        return ExportHostAsync(filter?.Host, context, cancellationToken);
    }

    private async Task<DscConfigurationDocument> ExportHostAsync(
        string? host,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        if (host is not null)
        {
            GitHubCliUtilities.ValidateIdentifier(host, "host");
        }

        string? gh = GitHubCliUtilities.ResolveGh(processRunner);
        if (gh is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "gh CLI was not found on PATH; exporting 0 config entries.", cancellationToken).ConfigureAwait(false);
            return GitHubCliUtilities.EmptyExportDocument();
        }

        List<string> args = ["config", "list"];
        if (host is not null)
        {
            args.Add("--host");
            args.Add(host);
        }

        DscToolProcessResult result = await processRunner.RunAsync(gh, args, timeout: null, cancellationToken).ConfigureAwait(false);
        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException($"gh config list failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        IReadOnlyList<(string Key, string Value)> entries = ParseConfigList(result.StandardOutput);
        List<GitHubCliConfigResource> resources = new(entries.Count);
        foreach ((string key, string value) in entries)
        {
            resources.Add(new GitHubCliConfigResource
            {
                Name = host is null ? $"gh-config-{key}" : $"gh-config-{host}-{key}",
                Properties = new GitHubCliConfigProperties
                {
                    Key = key,
                    Value = value,
                    Host = host,
                    Exist = true,
                },
            });
        }

        return GitHubCliUtilities.CreateExportDocument(
            resources,
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigResource);
    }

    private async Task RunConfigSetAsync(string key, string value, string? host, bool clearing, CancellationToken cancellationToken)
    {
        string gh = GitHubCliUtilities.ResolveGh(processRunner)
            ?? throw new InvalidOperationException("gh CLI was not found on PATH.");

        List<string> args = ["config", "set", key, value];
        if (host is not null)
        {
            args.Add("--host");
            args.Add(host);
        }

        DscToolProcessResult result = await processRunner.RunAsync(gh, args, timeout: null, cancellationToken).ConfigureAwait(false);
        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            string action = clearing ? $"clear GitHub CLI config key '{key}'" : $"set GitHub CLI config key '{key}'";
            throw new InvalidOperationException($"Failed to {action} (exit {result.ExitCode}): {combined.Trim()}");
        }
    }

    private static void ValidateKeyAndHost(GitHubCliConfigProperties desired)
    {
        GitHubCliUtilities.ValidateIdentifier(desired.Key, "key");
        if (desired.Host is not null)
        {
            GitHubCliUtilities.ValidateIdentifier(desired.Host, "host");
        }
    }

    private static void ValidateForDesiredState(GitHubCliConfigProperties desired)
    {
        ValidateKeyAndHost(desired);
        bool desiredExist = desired.Exist ?? true;
        if (desiredExist)
        {
            if (desired.Value is null)
            {
                throw new DscResourceInputException("Parameter 'value' is required when '_exist' is true.");
            }

            GitHubCliUtilities.ValidateSingleLineValue(desired.Value, "value", allowEmpty: false);
        }
    }
}
