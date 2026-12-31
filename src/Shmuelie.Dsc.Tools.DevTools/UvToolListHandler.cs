using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class UvToolListHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<UvToolListProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolListProperties)
{
    public override string ResourceType => UvToolListResource.ResourceType;

    public override string CommandName => "uv-tool-list";

    public override string Description => "Ensure multiple Python CLI tools are installed via uv tool using a single uv tool list probe.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Python", "Uv", "Batch"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf;

    internal static Dictionary<string, string> ParseUvToolList(string stdout)
    {
        Dictionary<string, string> installed = new(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return installed;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(stdout);
        foreach (string rawLine in clean.Split('\n'))
        {
            string line = rawLine.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line) || char.IsWhiteSpace(line[0]) || line[0] == '-')
            {
                continue;
            }

            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            string toolName = parts[0].Trim();
            string versionToken = parts[1].Trim();
            if (versionToken.StartsWith('v') || versionToken.StartsWith('V'))
            {
                versionToken = versionToken[1..];
            }

            if (toolName.Length > 0 && versionToken.Length > 0 && char.IsAsciiDigit(versionToken[0]))
            {
                installed[PipPackageHandler.NormalizePep503Name(toolName)] = versionToken;
            }
        }

        return installed;
    }

    protected override async Task<UvToolListProperties> GetCoreAsync(
        UvToolListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        (List<string> missingNames, _) = await EvaluateAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return CreateState(desired, missingNames);
    }

    protected override async Task<DscResourceTestResult<UvToolListProperties>> TestCoreAsync(
        UvToolListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        (List<string> missingNames, _) = await EvaluateAsync(desired, context, cancellationToken).ConfigureAwait(false);
        UvToolListProperties actual = CreateState(desired, missingNames);
        return missingNames.Count == 0
            ? new DscResourceTestResult<UvToolListProperties>(actual, true, [])
            : new DscResourceTestResult<UvToolListProperties>(actual, false, ["tools"]);
    }

    protected override async Task<DscResourceSetResult<UvToolListProperties>> SetCoreAsync(
        UvToolListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        (List<string> missingNames, List<(UvToolListEntry Entry, bool NeedsForce)> toInstall) =
            await EvaluateAsync(desired, context, cancellationToken).ConfigureAwait(false);

        UvToolListProperties before = CreateState(desired, missingNames);
        if (missingNames.Count == 0)
        {
            return new DscResourceSetResult<UvToolListProperties>(before, before, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<UvToolListProperties>(before, CreateState(desired, []), ["tools"]);
        }

        string uv = DevToolsHostFactory.ResolveWithRefresh(processRunner, "uv")
            ?? throw new InvalidOperationException("uv CLI is not installed or not found on PATH.");

        foreach ((UvToolListEntry entry, bool needsForce) in toInstall)
        {
            List<string> args = ["tool", "install"];
            if (needsForce)
            {
                args.Add("--force");
            }

            if (entry.Python is not null)
            {
                args.Add("--python");
                args.Add(entry.Python);
            }

            string spec = entry.Version is null ? entry.Name : $"{entry.Name}=={entry.Version}";
            args.Add(spec);

            DscToolProcessResult result = await processRunner.RunAsync(uv, args, timeout: null, cancellationToken).ConfigureAwait(false);
            if (!result.Found || result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"uv tool install '{spec}' failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
            }
        }

        UvToolListProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<UvToolListProperties>(before, after, ["tools"]);
    }

    private async Task<(List<string> MissingNames, List<(UvToolListEntry Entry, bool NeedsForce)> ToInstall)> EvaluateAsync(
        UvToolListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string> installedByName = new(StringComparer.Ordinal);
        string? uv = DevToolsHostFactory.ResolveWithRefresh(processRunner, "uv");
        if (uv is not null)
        {
            DscToolProcessResult result = await processRunner.RunAsync(
                uv,
                ["tool", "list"],
                timeout: null,
                cancellationToken).ConfigureAwait(false);

            string combined = DevToolsHostFactory.CombineOutput(result);
            if (!result.Found || result.ExitCode != 0)
            {
                throw new InvalidOperationException($"uv tool list failed (exit {result.ExitCode}): {combined.Trim()}");
            }

            installedByName = ParseUvToolList(result.StandardOutput);
        }
        else
        {
            await context.TraceAsync(DscMessageLevel.Information, "uv CLI was not found on PATH; reporting all desired tools as missing.", cancellationToken).ConfigureAwait(false);
        }

        List<string> missingNames = [];
        List<(UvToolListEntry Entry, bool NeedsForce)> toInstall = [];
        foreach (UvToolListEntry entry in desired.Tools)
        {
            string normalized = PipPackageHandler.NormalizePep503Name(entry.Name);
            bool isInstalled = installedByName.TryGetValue(normalized, out string? installedVersion);
            if (!isInstalled)
            {
                missingNames.Add(entry.Name);
                toInstall.Add((entry, false));
            }
            else if (entry.Version is not null
                && !StringComparer.OrdinalIgnoreCase.Equals(installedVersion?.Trim(), entry.Version.Trim()))
            {
                missingNames.Add(entry.Name);
                toInstall.Add((entry, true));
            }
        }

        return (missingNames, toInstall);
    }

    private static UvToolListProperties CreateState(UvToolListProperties desired, IReadOnlyList<string> missingTools) =>
        new()
        {
            Tools = desired.Tools,
            InSync = missingTools.Count == 0,
            MissingTools = missingTools,
        };

    private static void ValidateInput(UvToolListProperties desired)
    {
        if (desired.Tools is null || desired.Tools.Count == 0)
        {
            throw new DscResourceInputException("Parameter 'tools' must contain at least one tool entry.");
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (UvToolListEntry entry in desired.Tools)
        {
            if (entry is null)
            {
                throw new DscResourceInputException("Parameter 'tools' cannot contain null entries.");
            }

            PipPackageHandler.ValidatePackageName(entry.Name);
            if (entry.Version is not null)
            {
                GitHubCliUtilities.ValidateIdentifier(entry.Version, "version");
            }

            if (entry.Python is not null)
            {
                GitHubCliUtilities.ValidateSingleLineValue(entry.Python, "python", allowEmpty: false);
                if (entry.Python.Trim().StartsWith('-'))
                {
                    throw new DscResourceInputException("Parameter 'python' cannot start with '-'.");
                }
            }

            string normalized = PipPackageHandler.NormalizePep503Name(entry.Name);
            if (!seen.Add(normalized))
            {
                throw new DscResourceInputException($"Duplicate tool '{entry.Name}' in 'tools'.");
            }
        }
    }
}