using System.Text.Json;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DotNet;

namespace Shmuelie.Dsc.Tools.DotNet;

internal sealed partial class DotNetToolHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<DotNetToolProperties>(
        ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties),
      IDscResourceHandler
{
    public override string ResourceType => DotNetToolResource.ResourceType;

    public override string CommandName => "dotnet-tool";

    public override string Description => "Manage one or more .NET global or tool-path CLI tools via dotnet tool.";

    public override IReadOnlyList<string> Tags => ["DotNet", "Tool", "CLI", "NuGet"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static Dictionary<string, string> ParseToolListOutput(string stdout)
    {
        Dictionary<string, string> installed = new(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return installed;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(stdout);
        bool pastSeparator = false;
        foreach (string rawLine in clean.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (!pastSeparator)
            {
                if (IsSeparatorLine(line))
                {
                    pastSeparator = true;
                }

                continue;
            }

            string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                installed[parts[0]] = parts[1];
            }
        }

        return installed;
    }

    protected override async Task<DotNetToolProperties> GetCoreAsync(
        DotNetToolProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        Dictionary<string, string> installed = await ListInstalledToolsAsync(desired.ToolPath, context, cancellationToken).ConfigureAwait(false);
        return BuildObservedState(desired, installed);
    }

    protected override async Task<DscResourceTestResult<DotNetToolProperties>> TestCoreAsync(
        DotNetToolProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        Dictionary<string, string> installed = await ListInstalledToolsAsync(desired.ToolPath, context, cancellationToken).ConfigureAwait(false);
        DotNetToolProperties actual = BuildObservedState(desired, installed);
        List<string> diff = ComputeDiff(desired, actual, installed);
        return new DscResourceTestResult<DotNetToolProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<DotNetToolProperties>> SetCoreAsync(
        DotNetToolProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        Dictionary<string, string> installed = await ListInstalledToolsAsync(desired.ToolPath, context, cancellationToken).ConfigureAwait(false);
        DotNetToolProperties before = BuildObservedState(desired, installed);
        List<string> diff = ComputeDiff(desired, before, installed);

        if (diff.Count == 0)
        {
            return new DscResourceSetResult<DotNetToolProperties>(before, before, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            DotNetToolProperties simulated = desired.Tools is not null
                ? before with { InSync = true, MissingTools = [] }
                : (desired.Exist ?? true)
                    ? before with
                    {
                        Exist = true,
                        InstalledVersion = desired.Version ?? before.InstalledVersion,
                        InSync = true,
                        MissingTools = [],
                    }
                    : before with
                    {
                        Exist = false,
                        InstalledVersion = null,
                        InSync = true,
                        MissingTools = [],
                    };
            return new DscResourceSetResult<DotNetToolProperties>(before, simulated, diff);
        }

        string dotnet = DotNetHostFactory.ResolveWithRefresh(processRunner, "dotnet")
            ?? throw new InvalidOperationException("dotnet CLI is not installed or not found on PATH.");

        IReadOnlyList<DotNetToolEntry> items = GetEffectiveEntries(desired);
        List<(DotNetToolEntry Entry, bool IsUpdate)> toInstallOrUpdate = [];
        List<string> toUninstall = [];

        foreach (DotNetToolEntry entry in items)
        {
            bool isPresent = installed.TryGetValue(entry.PackageId, out string? currentVersion);
            bool desiredExist = entry.Exist ?? true;
            if (desiredExist)
            {
                if (!isPresent)
                {
                    toInstallOrUpdate.Add((entry, false));
                }
                else if (entry.Version is not null
                    && !StringComparer.OrdinalIgnoreCase.Equals(currentVersion?.Trim(), entry.Version.Trim()))
                {
                    toInstallOrUpdate.Add((entry, true));
                }
            }
            else if (isPresent)
            {
                toUninstall.Add(entry.PackageId);
            }
        }

        int maxConcurrency = Math.Clamp(desired.MaxConcurrency ?? 1, 1, 16);
        if (toInstallOrUpdate.Count > 0)
        {
            if (maxConcurrency == 1 || toInstallOrUpdate.Count == 1)
            {
                foreach ((DotNetToolEntry entry, bool isUpdate) in toInstallOrUpdate)
                {
                    await InstallOrUpdateToolAsync(dotnet, desired, entry, isUpdate, cancellationToken).ConfigureAwait(false);
                }
            }
            else
            {
                using SemaphoreSlim gate = new(maxConcurrency, maxConcurrency);
                Task[] tasks = new Task[toInstallOrUpdate.Count];
                for (int i = 0; i < toInstallOrUpdate.Count; i++)
                {
                    (DotNetToolEntry entry, bool isUpdate) = toInstallOrUpdate[i];
                    tasks[i] = RunThrottledAsync(gate, () => InstallOrUpdateToolAsync(dotnet, desired, entry, isUpdate, cancellationToken), cancellationToken);
                }

                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
        }

        foreach (string packageId in toUninstall)
        {
            await UninstallToolAsync(dotnet, desired.ToolPath, packageId, cancellationToken).ConfigureAwait(false);
        }

        Dictionary<string, string> afterInstalled = await ListInstalledToolsAsync(desired.ToolPath, context, cancellationToken).ConfigureAwait(false);
        DotNetToolProperties after = BuildObservedState(desired, afterInstalled);
        return new DscResourceSetResult<DotNetToolProperties>(before, after, diff);
    }

    protected override async Task DeleteCoreAsync(
        DotNetToolProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        Dictionary<string, string> installed = await ListInstalledToolsAsync(desired.ToolPath, context, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DotNetToolEntry> items = GetEffectiveEntries(desired);
        List<string> present = [];
        foreach (DotNetToolEntry entry in items)
        {
            if (installed.ContainsKey(entry.PackageId))
            {
                present.Add(entry.PackageId);
            }
        }

        if (present.Count == 0)
        {
            return;
        }

        string dotnet = DotNetHostFactory.ResolveWithRefresh(processRunner, "dotnet")
            ?? throw new InvalidOperationException("dotnet CLI is not installed or not found on PATH.");

        foreach (string packageId in present)
        {
            await UninstallToolAsync(dotnet, desired.ToolPath, packageId, cancellationToken).ConfigureAwait(false);
        }
    }

    Task<DscConfigurationDocument> IDscResourceHandler.ExportAsync(
        JsonElement? properties,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string? toolPath = null;
        if (properties is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined } element)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new DscResourceInputException($"Resource '{ResourceType}' export filter must be a JSON object.");
            }

            if (element.TryGetProperty("toolPath", out JsonElement pathEl) && pathEl.ValueKind != JsonValueKind.Null)
            {
                if (pathEl.ValueKind != JsonValueKind.String)
                {
                    throw new DscResourceInputException("Parameter 'toolPath' must be a string.");
                }

                toolPath = pathEl.GetString();
                if (toolPath is not null)
                {
                    ValidateNonOptionPath(toolPath, "toolPath");
                }
            }
        }

        return ExportToolsAsync(toolPath, context, cancellationToken);
    }

    protected override Task<DscConfigurationDocument> ExportCoreAsync(
        DotNetToolProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        if (filter?.ToolPath is not null)
        {
            ValidateNonOptionPath(filter.ToolPath, "toolPath");
        }

        return ExportToolsAsync(filter?.ToolPath, context, cancellationToken);
    }

    private async Task<DscConfigurationDocument> ExportToolsAsync(
        string? toolPath,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string> installed = await ListInstalledToolsAsync(toolPath, context, cancellationToken).ConfigureAwait(false);
        if (installed.Count == 0)
        {
            return DotNetHostFactory.EmptyExportDocument();
        }

        List<DotNetToolResource> resources = new(installed.Count);
        foreach (KeyValuePair<string, string> entry in installed.OrderBy(static kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            resources.Add(new DotNetToolResource
            {
                Name = $"dotnet-tool-{entry.Key}",
                Properties = new DotNetToolProperties
                {
                    PackageId = entry.Key,
                    Version = entry.Value,
                    ToolPath = toolPath,
                    Exist = true,
                    InstalledVersion = entry.Value,
                    InSync = true,
                },
            });
        }

        return DotNetHostFactory.CreateExportDocument(
            resources,
            ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolResource);
    }

    private async Task<Dictionary<string, string>> ListInstalledToolsAsync(
        string? toolPath,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? dotnet = DotNetHostFactory.ResolveWithRefresh(processRunner, "dotnet");
        if (dotnet is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "dotnet CLI was not found on PATH; reporting 0 installed tools.", cancellationToken).ConfigureAwait(false);
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        List<string> args = ["tool", "list"];
        AppendScopeArgs(args, toolPath);

        DscToolProcessResult result = await processRunner.RunAsync(dotnet, args, timeout: null, cancellationToken).ConfigureAwait(false);
        string combined = DotNetHostFactory.CombineOutput(result);
        if (!result.Found)
        {
            await context.TraceAsync(DscMessageLevel.Information, "dotnet CLI could not be started; reporting 0 installed tools.", cancellationToken).ConfigureAwait(false);
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        if (result.ExitCode != 0)
        {
            // When --tool-path directory does not yet exist, treat as empty rather than failing read-only get/test.
            if (toolPath is not null && !Directory.Exists(toolPath))
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            throw new InvalidOperationException($"dotnet tool list failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        return ParseToolListOutput(result.StandardOutput);
    }

    private async Task InstallOrUpdateToolAsync(
        string dotnet,
        DotNetToolProperties desired,
        DotNetToolEntry entry,
        bool isUpdate,
        CancellationToken cancellationToken)
    {
        List<string> args = ["tool", isUpdate ? "update" : "install"];
        AppendScopeArgs(args, desired.ToolPath);

        if (entry.Version is not null)
        {
            args.Add("--version");
            args.Add(entry.Version.Trim());
        }
        else if (entry.Prerelease ?? desired.Prerelease ?? false)
        {
            args.Add("--prerelease");
        }

        if (desired.AddSource is not null)
        {
            foreach (string source in desired.AddSource)
            {
                args.Add("--add-source");
                args.Add(source);
            }
        }

        if (desired.ConfigFile is not null)
        {
            args.Add("--configfile");
            args.Add(desired.ConfigFile);
        }

        if (desired.Interactive == true)
        {
            args.Add("--interactive");
        }

        args.Add(entry.PackageId);

        DscToolProcessResult result = await processRunner.RunAsync(dotnet, args, timeout: null, cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            string verb = isUpdate ? "update" : "install";
            throw new InvalidOperationException(
                $"dotnet tool {verb} '{entry.PackageId}' failed (exit {result.ExitCode}): {DotNetHostFactory.CombineOutput(result).Trim()}");
        }
    }

    private async Task UninstallToolAsync(
        string dotnet,
        string? toolPath,
        string packageId,
        CancellationToken cancellationToken)
    {
        List<string> args = ["tool", "uninstall"];
        AppendScopeArgs(args, toolPath);
        args.Add(packageId);

        DscToolProcessResult result = await processRunner.RunAsync(dotnet, args, timeout: null, cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"dotnet tool uninstall '{packageId}' failed (exit {result.ExitCode}): {DotNetHostFactory.CombineOutput(result).Trim()}");
        }
    }

    private static async Task RunThrottledAsync(SemaphoreSlim gate, Func<Task> action, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await action().ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    private static void AppendScopeArgs(List<string> args, string? toolPath)
    {
        if (string.IsNullOrWhiteSpace(toolPath))
        {
            args.Add("--global");
        }
        else
        {
            args.Add("--tool-path");
            args.Add(toolPath);
        }
    }

    private static DotNetToolProperties BuildObservedState(
        DotNetToolProperties desired,
        Dictionary<string, string> installed)
    {
        if (desired.Tools is not null)
        {
            List<string> missing = [];
            foreach (DotNetToolEntry entry in desired.Tools)
            {
                bool isPresent = installed.TryGetValue(entry.PackageId, out string? currentVersion);
                bool desiredExist = entry.Exist ?? true;
                if (desiredExist)
                {
                    if (!isPresent
                        || (entry.Version is not null
                            && !StringComparer.OrdinalIgnoreCase.Equals(currentVersion?.Trim(), entry.Version.Trim())))
                    {
                        missing.Add(entry.PackageId);
                    }
                }
                else if (isPresent)
                {
                    missing.Add(entry.PackageId);
                }
            }

            return new DotNetToolProperties
            {
                Tools = desired.Tools,
                Prerelease = desired.Prerelease,
                AddSource = desired.AddSource,
                ConfigFile = desired.ConfigFile,
                ToolPath = desired.ToolPath,
                Interactive = desired.Interactive,
                MaxConcurrency = desired.MaxConcurrency,
                InSync = missing.Count == 0,
                MissingTools = missing,
            };
        }

        string pkgId = desired.PackageId!;
        bool present = installed.TryGetValue(pkgId, out string? version);
        bool wantExist = desired.Exist ?? true;
        bool compliant = wantExist
            ? present && (desired.Version is null || StringComparer.OrdinalIgnoreCase.Equals(version?.Trim(), desired.Version.Trim()))
            : !present;

        return new DotNetToolProperties
        {
            PackageId = pkgId,
            Version = desired.Version,
            Prerelease = desired.Prerelease,
            AddSource = desired.AddSource,
            ConfigFile = desired.ConfigFile,
            ToolPath = desired.ToolPath,
            Interactive = desired.Interactive,
            Exist = present,
            InstalledVersion = present ? version : null,
            InSync = compliant,
            MissingTools = compliant ? [] : [pkgId],
        };
    }

    private static List<string> ComputeDiff(
        DotNetToolProperties desired,
        DotNetToolProperties actual,
        Dictionary<string, string> installed)
    {
        if (desired.Tools is not null)
        {
            return actual.InSync == true ? [] : ["tools"];
        }

        List<string> diff = [];
        bool desiredExist = desired.Exist ?? true;
        bool isPresent = installed.TryGetValue(desired.PackageId!, out string? installedVersion);
        if (desiredExist)
        {
            if (!isPresent)
            {
                diff.Add("_exist");
            }
            else if (desired.Version is not null
                && !StringComparer.OrdinalIgnoreCase.Equals(installedVersion?.Trim(), desired.Version.Trim()))
            {
                diff.Add("version");
            }
        }
        else if (isPresent)
        {
            diff.Add("_exist");
        }

        return diff;
    }

    private static IReadOnlyList<DotNetToolEntry> GetEffectiveEntries(DotNetToolProperties desired)
    {
        if (desired.Tools is not null)
        {
            return desired.Tools;
        }

        return
        [
            new DotNetToolEntry
            {
                PackageId = desired.PackageId!,
                Version = desired.Version,
                Prerelease = desired.Prerelease,
                Exist = desired.Exist,
            },
        ];
    }

    private static bool IsSeparatorLine(string line)
    {
        if (line.Length < 3)
        {
            return false;
        }

        foreach (char c in line)
        {
            if (c != '-')
            {
                return false;
            }
        }

        return true;
    }

    private static void ValidateInput(DotNetToolProperties desired)
    {
        bool hasSingle = desired.PackageId is not null;
        bool hasBatch = desired.Tools is not null;
        if (hasSingle == hasBatch)
        {
            throw new DscResourceInputException("Specify exactly one of 'packageId' (single tool) or 'tools' (batch).");
        }

        if (hasSingle)
        {
            ValidatePackageId(desired.PackageId!);
            if (desired.Version is not null)
            {
                ValidateVersion(desired.Version);
            }
        }
        else
        {
            if (desired.Version is not null)
            {
                throw new DscResourceInputException("Parameter 'version' cannot be used at the top level when 'tools' is specified; set 'version' on individual tool entries.");
            }

            if (desired.Tools!.Count == 0)
            {
                throw new DscResourceInputException("Parameter 'tools' must contain at least one tool entry.");
            }

            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
            foreach (DotNetToolEntry entry in desired.Tools)
            {
                if (entry is null)
                {
                    throw new DscResourceInputException("Parameter 'tools' cannot contain null entries.");
                }

                ValidatePackageId(entry.PackageId);
                if (entry.Version is not null)
                {
                    ValidateVersion(entry.Version);
                }

                if (!seen.Add(entry.PackageId))
                {
                    throw new DscResourceInputException($"Duplicate tool packageId '{entry.PackageId}' in 'tools'.");
                }
            }
        }

        if (desired.AddSource is not null)
        {
            if (desired.AddSource.Count == 0)
            {
                throw new DscResourceInputException("Parameter 'addSource' cannot be empty when specified.");
            }

            foreach (string source in desired.AddSource)
            {
                ValidateNonOptionPath(source, "addSource");
            }
        }

        if (desired.ConfigFile is not null)
        {
            ValidateNonOptionPath(desired.ConfigFile, "configFile");
        }

        if (desired.ToolPath is not null)
        {
            ValidateNonOptionPath(desired.ToolPath, "toolPath");
        }

        if (desired.MaxConcurrency is < 1 or > 16)
        {
            throw new DscResourceInputException("Parameter 'maxConcurrency' must be between 1 and 16.");
        }
    }

    private static void ValidatePackageId(string packageId)
    {
        if (string.IsNullOrWhiteSpace(packageId) || !NuGetPackageIdRegex().IsMatch(packageId))
        {
            throw new DscResourceInputException($"Parameter 'packageId' value '{packageId}' is not a valid NuGet package ID.");
        }
    }

    private static void ValidateVersion(string version)
    {
        if (string.IsNullOrWhiteSpace(version) || version.TrimStart().StartsWith('-'))
        {
            throw new DscResourceInputException($"Parameter 'version' value '{version}' is not valid.");
        }

        foreach (char c in version)
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                throw new DscResourceInputException($"Parameter 'version' value '{version}' contains invalid characters.");
            }
        }
    }

    private static void ValidateNonOptionPath(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DscResourceInputException($"Parameter '{paramName}' must be a non-empty string.");
        }

        if (value.TrimStart().StartsWith('-'))
        {
            throw new DscResourceInputException($"Parameter '{paramName}' cannot start with '-'.");
        }

        foreach (char c in value)
        {
            if (char.IsControl(c))
            {
                throw new DscResourceInputException($"Parameter '{paramName}' contains disallowed control characters.");
            }
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9](?:[A-Za-z0-9._-]*[A-Za-z0-9])?$")]
    private static partial Regex NuGetPackageIdRegex();
}