using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;

namespace Shmuelie.Dsc.Tools.Windows;

internal sealed class DevDriveFiltersHandler(
    IWindowsPlatform platform,
    IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<DevDriveFiltersProperties>(
        ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveFiltersProperties)
{
    public override string ResourceType => DevDriveFiltersResource.ResourceType;

    public override string CommandName => "dev-drive-filters";

    public override string Description => "Ensure required filesystem minifilters are allowed on Windows Dev Drives via fsutil devdrv.";

    public override IReadOnlyList<string> Tags => ["Windows", "DevDrive", "Filesystem", "Minifilters"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    internal static IReadOnlyList<string> ParseAllowedFilters(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(output);
        string[] lines = clean.Split(["\r\n", "\n"], StringSplitOptions.None);
        List<string> results = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        bool expectNextLineList = false;
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (expectNextLineList)
            {
                if (line.Length == 0 || line.Contains(':', StringComparison.Ordinal))
                {
                    expectNextLineList = false;
                }
                else
                {
                    AddCommaSeparatedFilters(line, results, seen);
                    continue;
                }
            }

            if (line.StartsWith("Filters allowed on any developer volume", StringComparison.OrdinalIgnoreCase))
            {
                int colon = line.IndexOf(':');
                if (colon >= 0)
                {
                    string remainder = line[(colon + 1)..].Trim();
                    if (remainder.Length > 0)
                    {
                        AddCommaSeparatedFilters(remainder, results, seen);
                    }
                    else
                    {
                        expectNextLineList = true;
                    }
                }
            }
        }

        return results;
    }

    internal static IReadOnlyList<string> ComputeTargetFilters(
        IReadOnlyList<string> currentAllowed,
        IReadOnlyList<string> requestedFilters,
        string mode)
    {
        List<string> target = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        if (string.Equals(mode, "Merge", StringComparison.OrdinalIgnoreCase))
        {
            foreach (string existing in currentAllowed)
            {
                string trimmed = existing.Trim();
                if (trimmed.Length > 0 && seen.Add(trimmed))
                {
                    target.Add(trimmed);
                }
            }
        }

        foreach (string req in requestedFilters)
        {
            string trimmed = req.Trim();
            if (trimmed.Length > 0 && seen.Add(trimmed))
            {
                target.Add(trimmed);
            }
        }

        return target;
    }

    protected override async Task<DevDriveFiltersProperties> GetCoreAsync(
        DevDriveFiltersProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        (string driveLetter, string mode, List<string> normalizedFilters) = ValidateInput(desired);

        string? fsutil = ResolveFsutil();
        if (fsutil is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "fsutil.exe was not found on PATH; reporting empty allowedFilters.", cancellationToken).ConfigureAwait(false);
            return CreateState(driveLetter, normalizedFilters, mode, []);
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            fsutil,
            ["devdrv", "query", $"{driveLetter}:"],
            timeout: TimeSpan.FromSeconds(30),
            cancellationToken).ConfigureAwait(false);

        string combined = WindowsHostFactory.CombineOutput(result);
        if (!result.Found)
        {
            return CreateState(driveLetter, normalizedFilters, mode, []);
        }

        if (result.ExitCode != 0)
        {
            if (combined.Contains("Access is denied", StringComparison.OrdinalIgnoreCase)
                || combined.Contains("Error 5", StringComparison.OrdinalIgnoreCase)
                || combined.Contains("elevation", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"fsutil devdrv query {driveLetter}: requires elevation (exit {result.ExitCode}): {combined.Trim()}");
            }

            // Drive not yet formatted as Dev Drive or missing -> report empty allowedFilters cleanly
            await context.TraceAsync(
                DscMessageLevel.Information,
                $"fsutil devdrv query {driveLetter}: returned exit {result.ExitCode}; reporting empty allowedFilters.",
                cancellationToken).ConfigureAwait(false);
            return CreateState(driveLetter, normalizedFilters, mode, []);
        }

        IReadOnlyList<string> allowed = ParseAllowedFilters(result.StandardOutput);
        return CreateState(driveLetter, normalizedFilters, mode, allowed);
    }

    protected override async Task<DscResourceTestResult<DevDriveFiltersProperties>> TestCoreAsync(
        DevDriveFiltersProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        DevDriveFiltersProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        string mode = actual.Mode ?? "Merge";
        HashSet<string> allowedSet = new(actual.AllowedFilters ?? [], StringComparer.OrdinalIgnoreCase);
        HashSet<string> requestedSet = new(actual.Filters, StringComparer.OrdinalIgnoreCase);

        bool compliant = string.Equals(mode, "Exact", StringComparison.OrdinalIgnoreCase)
            ? allowedSet.SetEquals(requestedSet)
            : requestedSet.IsSubsetOf(allowedSet);

        return new DscResourceTestResult<DevDriveFiltersProperties>(
            actual,
            compliant,
            compliant ? [] : ["allowedFilters"]);
    }

    protected override async Task<DscResourceSetResult<DevDriveFiltersProperties>> SetCoreAsync(
        DevDriveFiltersProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        DscResourceTestResult<DevDriveFiltersProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<DevDriveFiltersProperties>(test.ActualState, test.ActualState, []);
        }

        string mode = test.ActualState.Mode ?? "Merge";
        IReadOnlyList<string> targetFilters = ComputeTargetFilters(
            test.ActualState.AllowedFilters ?? [],
            test.ActualState.Filters,
            mode);

        DevDriveFiltersProperties after = test.ActualState with { AllowedFilters = targetFilters };
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<DevDriveFiltersProperties>(test.ActualState, after, ["allowedFilters"]);
        }

        string fsutil = ResolveFsutil()
            ?? throw new InvalidOperationException("fsutil.exe is not available on PATH.");

        string csv = string.Join(", ", targetFilters);
        DscToolProcessResult result = await processRunner.RunAsync(
            fsutil,
            ["devdrv", "setfiltersallowed", csv],
            timeout: TimeSpan.FromSeconds(30),
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            string combined = WindowsHostFactory.CombineOutput(result).Trim();
            throw new InvalidOperationException(
                $"fsutil devdrv setfiltersallowed failed (exit {result.ExitCode}; elevation may be required): {combined}");
        }

        return new DscResourceSetResult<DevDriveFiltersProperties>(test.ActualState, after, ["allowedFilters"]);
    }

    private string? ResolveFsutil()
    {
        string? resolved = processRunner.ResolveExecutable("fsutil.exe") ?? processRunner.ResolveExecutable("fsutil");
        if (resolved is not null)
        {
            return resolved;
        }

        processRunner.RefreshProcessPath();
        return processRunner.ResolveExecutable("fsutil.exe") ?? processRunner.ResolveExecutable("fsutil");
    }

    private static DevDriveFiltersProperties CreateState(
        string driveLetter,
        IReadOnlyList<string> filters,
        string mode,
        IReadOnlyList<string> allowedFilters) =>
        new()
        {
            DriveLetter = driveLetter,
            Filters = filters,
            Mode = mode,
            AllowedFilters = allowedFilters,
        };

    private static void AddCommaSeparatedFilters(string text, List<string> target, HashSet<string> seen)
    {
        foreach (string token in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string clean = token.Trim();
            if (clean.Length == 0
                || string.Equals(clean, "<none>", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "none", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (seen.Add(clean))
            {
                target.Add(clean);
            }
        }
    }

    private static (string DriveLetter, string Mode, List<string> Filters) ValidateInput(DevDriveFiltersProperties desired)
    {
        string rawDrive = (desired.DriveLetter ?? "D").Trim().TrimEnd(':');
        if (rawDrive.Length != 1 || !char.IsAsciiLetter(rawDrive[0]))
        {
            throw new DscResourceInputException($"Parameter 'driveLetter' value '{desired.DriveLetter}' must be a single ASCII drive letter (for example 'D' or 'D:').");
        }

        string driveLetter = char.ToUpperInvariant(rawDrive[0]).ToString();

        string rawMode = desired.Mode ?? "Merge";
        string mode;
        if (string.Equals(rawMode, "Merge", StringComparison.OrdinalIgnoreCase))
        {
            mode = "Merge";
        }
        else if (string.Equals(rawMode, "Exact", StringComparison.OrdinalIgnoreCase))
        {
            mode = "Exact";
        }
        else
        {
            throw new DscResourceInputException($"Parameter 'mode' value '{desired.Mode}' must be 'Merge' or 'Exact'.");
        }

        if (desired.Filters is null || desired.Filters.Count == 0)
        {
            throw new DscResourceInputException("Parameter 'filters' must contain at least one minifilter name.");
        }

        List<string> filters = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in desired.Filters)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                throw new DscResourceInputException("Parameter 'filters' cannot contain empty entries.");
            }

            string trimmed = raw.Trim();
            if (trimmed.StartsWith('-') || trimmed.IndexOfAny([',', ';', '\0', '\r', '\n']) >= 0)
            {
                throw new DscResourceInputException($"Filter name '{raw}' contains disallowed characters.");
            }

            if (seen.Add(trimmed))
            {
                filters.Add(trimmed);
            }
        }

        return (driveLetter, mode, filters);
    }
}