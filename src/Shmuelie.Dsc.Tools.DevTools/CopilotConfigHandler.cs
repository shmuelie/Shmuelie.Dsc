using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class CopilotConfigHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<CopilotConfigProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotConfigProperties),
      IDscResourceHandler
{
    private static readonly string[] SecretKeyMarkers =
    [
        "token",
        "secret",
        "password",
        "passwd",
        "apikey",
        "api_key",
        "credential",
        "auth",
    ];

    public override string ResourceType => CopilotConfigResource.ResourceType;

    public override string CommandName => "copilot-config";

    public override string Description => "Manage a GitHub Copilot CLI configuration setting.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Copilot", "Config"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static string NormalizeComparableValue(string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Equals("on", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("true", StringComparison.OrdinalIgnoreCase))
        {
            return "true";
        }

        if (trimmed.Equals("off", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            return "false";
        }

        return trimmed;
    }

    internal static bool IsSecretKey(string key)
    {
        foreach (string marker in SecretKeyMarkers)
        {
            if (key.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static IReadOnlyList<(string Key, string Value)> ParseConfigListJson(string stdout)
    {
        List<(string Key, string Value)> entries = [];
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return entries;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(stdout).Trim();
        int jsonStart = clean.IndexOf('{');
        if (jsonStart < 0)
        {
            return entries;
        }

        using JsonDocument doc = JsonDocument.Parse(clean[jsonStart..]);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            return entries;
        }

        FlattenObject(doc.RootElement, prefix: string.Empty, entries);
        return entries;
    }

    protected override async Task<CopilotConfigProperties> GetCoreAsync(
        CopilotConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateKey(desired.Key);
        string? copilot = ResolveCopilot();
        if (copilot is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "copilot CLI was not found on PATH; reporting _exist=false.", cancellationToken).ConfigureAwait(false);
            return new CopilotConfigProperties
            {
                Key = desired.Key,
                Exist = false,
            };
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            copilot,
            ["config", desired.Key],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found)
        {
            throw new InvalidOperationException($"Failed to invoke copilot CLI: {combined.Trim()}");
        }

        if (result.ExitCode != 0)
        {
            if (result.ExitCode == 1
                || combined.Contains("not set", StringComparison.OrdinalIgnoreCase)
                || combined.Contains("not found", StringComparison.OrdinalIgnoreCase)
                || combined.Contains("unknown", StringComparison.OrdinalIgnoreCase))
            {
                return new CopilotConfigProperties
                {
                    Key = desired.Key,
                    Exist = false,
                };
            }

            throw new InvalidOperationException($"copilot config '{desired.Key}' failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        string value = DscToolProcessRunner.StripAnsiSequences(result.StandardOutput).TrimEnd('\r', '\n');
        if (string.IsNullOrEmpty(value))
        {
            return new CopilotConfigProperties
            {
                Key = desired.Key,
                Exist = false,
            };
        }

        return new CopilotConfigProperties
        {
            Key = desired.Key,
            Value = value,
            Exist = true,
        };
    }

    protected override async Task<DscResourceTestResult<CopilotConfigProperties>> TestCoreAsync(
        CopilotConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateForDesiredState(desired);
        CopilotConfigProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;

        List<string> diff = [];
        if (desiredExist)
        {
            if (actual.Exist != true)
            {
                diff.Add("_exist");
            }

            if (actual.Value is null
                || !StringComparer.Ordinal.Equals(
                    NormalizeComparableValue(actual.Value),
                    NormalizeComparableValue(desired.Value!)))
            {
                diff.Add("value");
            }
        }
        else if (actual.Exist == true)
        {
            diff.Add("_exist");
        }

        return new DscResourceTestResult<CopilotConfigProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<CopilotConfigProperties>> SetCoreAsync(
        CopilotConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateForDesiredState(desired);
        DscResourceTestResult<CopilotConfigProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<CopilotConfigProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            CopilotConfigProperties simulated = desiredExist
                ? new CopilotConfigProperties { Key = desired.Key, Value = desired.Value, Exist = true }
                : new CopilotConfigProperties { Key = desired.Key, Exist = false };
            return new DscResourceSetResult<CopilotConfigProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        if (desiredExist)
        {
            await SetKeyAsync(desired.Key, desired.Value!, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await RemoveKeyAsync(desired.Key, cancellationToken).ConfigureAwait(false);
        }

        CopilotConfigProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<CopilotConfigProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override async Task DeleteCoreAsync(
        CopilotConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateKey(desired.Key);
        CopilotConfigProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.Exist != true)
        {
            return;
        }

        await RemoveKeyAsync(desired.Key, cancellationToken).ConfigureAwait(false);
    }

    Task<DscConfigurationDocument> IDscResourceHandler.ExportAsync(
        JsonElement? properties,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ExportAllAsync(context, cancellationToken);
    }

    protected override Task<DscConfigurationDocument> ExportCoreAsync(
        CopilotConfigProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        return ExportAllAsync(context, cancellationToken);
    }

    private async Task<DscConfigurationDocument> ExportAllAsync(
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? copilot = ResolveCopilot();
        if (copilot is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "copilot CLI was not found on PATH; exporting 0 config entries.", cancellationToken).ConfigureAwait(false);
            return GitHubCliUtilities.EmptyExportDocument();
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            copilot,
            ["config", "--list", "--json"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException($"copilot config --list --json failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        IReadOnlyList<(string Key, string Value)> entries = ParseConfigListJson(result.StandardOutput);
        List<CopilotConfigResource> resources = new(entries.Count);
        foreach ((string key, string value) in entries)
        {
            resources.Add(new CopilotConfigResource
            {
                Name = $"copilot-config-{key}",
                Properties = new CopilotConfigProperties
                {
                    Key = key,
                    Value = value,
                    Exist = true,
                },
            });
        }

        return GitHubCliUtilities.CreateExportDocument(
            resources,
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotConfigResource);
    }

    private async Task SetKeyAsync(string key, string value, CancellationToken cancellationToken)
    {
        string copilot = ResolveCopilot()
            ?? throw new InvalidOperationException("copilot CLI is not installed or not found on PATH.");

        List<string> args = ["config", key];
        if (value.StartsWith('-'))
        {
            args.Add("--");
        }

        args.Add(value);

        DscToolProcessResult result = await processRunner.RunAsync(copilot, args, timeout: null, cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Failed to set Copilot CLI config key '{key}' (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }
    }

    private async Task RemoveKeyAsync(string key, CancellationToken cancellationToken)
    {
        string copilot = ResolveCopilot()
            ?? throw new InvalidOperationException("copilot CLI is not installed or not found on PATH.");

        DscToolProcessResult result = await processRunner.RunAsync(
            copilot,
            ["config", "--rm", key],
            timeout: null,
            cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Failed to remove Copilot CLI config key '{key}' (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }
    }

    private string? ResolveCopilot()
    {
        string? resolved = DevToolsHostFactory.ResolveWithRefresh(processRunner, "copilot");
        if (resolved is not null || !OperatingSystem.IsWindows())
        {
            return resolved;
        }

        string? localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        string? userProfile = Environment.GetEnvironmentVariable("USERPROFILE");
        string[] fallbacks =
        [
            .. string.IsNullOrWhiteSpace(localAppData) ? Array.Empty<string>() :
            [
                Path.Combine(localAppData, "Microsoft", "WinGet", "Links", "copilot.exe"),
                Path.Combine(localAppData, "GitHub", "copilot", "copilot.exe"),
            ],
            .. string.IsNullOrWhiteSpace(userProfile) ? Array.Empty<string>() :
            [
                Path.Combine(userProfile, ".local", "bin", "copilot.exe"),
            ],
        ];

        foreach (string candidate in fallbacks)
        {
            string? found = processRunner.ResolveExecutable(candidate);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static void FlattenObject(
        JsonElement obj,
        string prefix,
        List<(string Key, string Value)> output)
    {
        foreach (JsonProperty prop in obj.EnumerateObject().OrderBy(static p => p.Name, StringComparer.Ordinal))
        {
            string fullKey = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}.{prop.Name}";
            if (IsSecretKey(fullKey))
            {
                continue;
            }

            switch (prop.Value.ValueKind)
            {
                case JsonValueKind.Object:
                    FlattenObject(prop.Value, fullKey, output);
                    break;
                case JsonValueKind.String:
                    string? str = prop.Value.GetString();
                    if (!string.IsNullOrEmpty(str))
                    {
                        output.Add((fullKey, str));
                    }

                    break;
                case JsonValueKind.True:
                    output.Add((fullKey, "true"));
                    break;
                case JsonValueKind.False:
                    output.Add((fullKey, "false"));
                    break;
                case JsonValueKind.Number:
                    output.Add((fullKey, prop.Value.GetRawText()));
                    break;
            }
        }
    }

    private static void ValidateKey(string key)
    {
        GitHubCliUtilities.ValidateIdentifier(key, "key");
    }

    private static void ValidateForDesiredState(CopilotConfigProperties desired)
    {
        ValidateKey(desired.Key);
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