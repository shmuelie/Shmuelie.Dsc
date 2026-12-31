using System.Text.Json;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

namespace Shmuelie.Dsc.Tools.VisualStudio;

internal sealed partial class VsComponentsHandler(
    IVisualStudioPlatform platform,
    IDscToolProcessRunner processRunner,
    IVsEnvironment vsEnvironment)
    : DscSchemaResourceHandlerBase<VsComponentsProperties>(
        ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties)
{
    private const int DefaultTimeoutSeconds = 1800;
    private const int ExitCodeRebootRequired = 3010;

    private static readonly JsonDocumentOptions VsConfigJsonOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    public override string ResourceType => VsComponentsResource.ResourceType;

    public override string CommandName => "vs-components";

    public override string Description => "Manages Visual Studio workloads and individual components via vswhere, instance state metadata, and vs_installer.exe.";

    public override IReadOnlyList<string> Tags => ["Windows", "VisualStudio", "Components", "VsConfig"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    internal static IReadOnlyList<string> ParseVsConfigJson(string json, string sourceLabel)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new DscResourceInputException($"Visual Studio configuration file '{sourceLabel}' is empty.");
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json, VsConfigJsonOptions);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new DscResourceInputException($"Visual Studio configuration file '{sourceLabel}' must contain a JSON object.");
            }

            if (!doc.RootElement.TryGetProperty("components", out JsonElement componentsEl))
            {
                return [];
            }

            if (componentsEl.ValueKind != JsonValueKind.Array)
            {
                throw new DscResourceInputException($"Property 'components' in '{sourceLabel}' must be a JSON array.");
            }

            List<string> components = [];
            foreach (JsonElement item in componentsEl.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    throw new DscResourceInputException($"All entries in 'components' of '{sourceLabel}' must be strings.");
                }

                string? value = item.GetString();
                if (string.IsNullOrWhiteSpace(value))
                {
                    throw new DscResourceInputException($"Entries in 'components' of '{sourceLabel}' must be non-empty strings.");
                }

                ValidateComponentId(value, sourceLabel);
                components.Add(value.Trim());
            }

            return components;
        }
        catch (JsonException ex)
        {
            throw new DscResourceInputException($"Visual Studio configuration file '{sourceLabel}' is not valid JSON: {ex.Message}", ex);
        }
    }

    internal static HashSet<string> ParseInstalledComponentsFromStateJson(string stateJson)
    {
        HashSet<string> installed = new(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(stateJson))
        {
            return installed;
        }

        using JsonDocument doc = JsonDocument.Parse(stateJson, VsConfigJsonOptions);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            return installed;
        }

        if (doc.RootElement.TryGetProperty("packages", out JsonElement packagesEl) && packagesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement pkg in packagesEl.EnumerateArray())
            {
                if (pkg.ValueKind == JsonValueKind.Object
                    && pkg.TryGetProperty("id", out JsonElement idEl)
                    && idEl.ValueKind == JsonValueKind.String)
                {
                    string? id = idEl.GetString();
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        installed.Add(id);
                    }
                }
            }
        }

        if (doc.RootElement.TryGetProperty("selectedPackages", out JsonElement selectedEl) && selectedEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement entry in selectedEl.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String)
                {
                    string? id = entry.GetString();
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        installed.Add(id);
                    }
                }
                else if (entry.ValueKind == JsonValueKind.Object
                    && entry.TryGetProperty("id", out JsonElement idEl)
                    && idEl.ValueKind == JsonValueKind.String)
                {
                    string? id = idEl.GetString();
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        installed.Add(id);
                    }
                }
            }
        }

        return installed;
    }

    protected override async Task<VsComponentsProperties> GetCoreAsync(
        VsComponentsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
        ValidatedRequest request = ValidateAndResolveRequest(desired);

        (VsSettingsHandler.VsInstanceInfo? instance, HashSet<string> vsWherePackages) =
            await ResolveInstanceAsync(desired, cancellationToken).ConfigureAwait(false);

        if (instance is null)
        {
            await context.TraceAsync(
                DscMessageLevel.Information,
                "Target Visual Studio instance was not found via vswhere; reporting configured=false.",
                cancellationToken).ConfigureAwait(false);

            return CreateState(desired, request, configured: false, missing: request.RequestedComponents, restartRequired: null);
        }

        HashSet<string> installed = ReadInstalledComponents(instance, vsWherePackages);
        List<string> missing = ComputeMissingComponents(request.RequestedComponents, installed);
        IReadOnlyList<DscRestartRequired>? restart = instance.IsRebootRequired
            ? [new DscRestartRequired { System = Environment.MachineName }]
            : null;

        return CreateState(desired, request, configured: missing.Count == 0, missing, restart);
    }

    protected override async Task<DscResourceTestResult<VsComponentsProperties>> TestCoreAsync(
        VsComponentsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VsComponentsProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.Configured == true;
        return new DscResourceTestResult<VsComponentsProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["configured", "missingComponents"]);
    }

    protected override async Task<DscResourceSetResult<VsComponentsProperties>> SetCoreAsync(
        VsComponentsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
        ValidatedRequest request = ValidateAndResolveRequest(desired);

        (VsSettingsHandler.VsInstanceInfo? instance, HashSet<string> vsWherePackages) =
            await ResolveInstanceAsync(desired, cancellationToken).ConfigureAwait(false);

        HashSet<string> installedBefore = instance is not null
            ? ReadInstalledComponents(instance, vsWherePackages)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        List<string> missingBefore = instance is not null
            ? ComputeMissingComponents(request.RequestedComponents, installedBefore)
            : [.. request.RequestedComponents];

        IReadOnlyList<DscRestartRequired>? restartBefore = instance?.IsRebootRequired == true
            ? [new DscRestartRequired { System = Environment.MachineName }]
            : null;

        VsComponentsProperties before = CreateState(
            desired,
            request,
            configured: instance is not null && missingBefore.Count == 0,
            missingBefore,
            restartBefore);

        if (before.Configured == true)
        {
            return new DscResourceSetResult<VsComponentsProperties>(before, before, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            if (instance is not null)
            {
                IReadOnlyList<string> plannedArgs = BuildInstallerArguments(instance.InstallationPath, request, missingBefore);
                await context.TraceAsync(
                    DscMessageLevel.Information,
                    $"WhatIf: would run vs_installer.exe {string.Join(' ', plannedArgs)}.",
                    cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await context.TraceAsync(
                    DscMessageLevel.Warning,
                    "WhatIf: target Visual Studio instance was not found via vswhere.",
                    cancellationToken).ConfigureAwait(false);
            }

            VsComponentsProperties simulatedAfter = CreateState(desired, request, configured: true, missing: [], restartRequired: null);
            return new DscResourceSetResult<VsComponentsProperties>(before, simulatedAfter, ["configured", "missingComponents"]);
        }

        if (instance is null)
        {
            throw new InvalidOperationException("No matching Visual Studio installation was found via vswhere.exe.");
        }

        string vsInstaller = vsEnvironment.ResolveVsInstallerPath()
            ?? throw new InvalidOperationException("Visual Studio Installer (vs_installer.exe) was not found.");

        IReadOnlyList<string> args = BuildInstallerArguments(instance.InstallationPath, request, missingBefore);
        DscToolProcessResult result = await processRunner.RunAsync(
            vsInstaller,
            args,
            TimeSpan.FromSeconds(request.TimeoutSeconds),
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || (result.ExitCode != 0 && result.ExitCode != ExitCodeRebootRequired))
        {
            throw new InvalidOperationException(
                $"vs_installer.exe modify failed (exit {result.ExitCode}): {VisualStudioHostFactory.CombineOutput(result).Trim()}");
        }

        bool rebootRequired = result.ExitCode == ExitCodeRebootRequired;
        IReadOnlyList<DscRestartRequired>? restartAfter = rebootRequired
            ? [new DscRestartRequired { System = Environment.MachineName }]
            : null;

        if (rebootRequired)
        {
            await context.TraceAsync(
                DscMessageLevel.Warning,
                "vs_installer.exe returned exit code 3010 (ERROR_SUCCESS_REBOOT_REQUIRED); system restart is required.",
                cancellationToken).ConfigureAwait(false);
        }

        // Re-verify post-install convergence from instance state.json (and vswhere if state.json is absent).
        (VsSettingsHandler.VsInstanceInfo? refreshedInstance, HashSet<string> refreshedPackages) =
            await ResolveInstanceAsync(desired, cancellationToken).ConfigureAwait(false);

        VsSettingsHandler.VsInstanceInfo targetInstance = refreshedInstance ?? instance;
        HashSet<string> installedAfter = ReadInstalledComponents(targetInstance, refreshedPackages);
        List<string> missingAfter = ComputeMissingComponents(request.RequestedComponents, installedAfter);

        if (missingAfter.Count > 0 && !rebootRequired)
        {
            throw new InvalidOperationException(
                $"Visual Studio component modification completed with exit code 0, but the following requested components are still missing: {string.Join(", ", missingAfter)}.");
        }

        if (restartAfter is null && targetInstance.IsRebootRequired)
        {
            restartAfter = [new DscRestartRequired { System = Environment.MachineName }];
        }

        VsComponentsProperties after = CreateState(
            desired,
            request,
            configured: missingAfter.Count == 0,
            missingAfter,
            restartAfter);

        return new DscResourceSetResult<VsComponentsProperties>(before, after, ["configured", "missingComponents"]);
    }

    internal static IReadOnlyList<string> BuildInstallerArguments(
        string installationPath,
        ValidatedRequest request,
        IReadOnlyList<string> missingComponents)
    {
        List<string> args =
        [
            "modify",
            "--installPath",
            installationPath,
            "--quiet",
            "--norestart",
        ];

        if (request.ResolvedVsConfigFile is not null)
        {
            args.Add("--config");
            args.Add(request.ResolvedVsConfigFile);

            foreach (string component in missingComponents)
            {
                if (!request.VsConfigComponentSet.Contains(component))
                {
                    args.Add("--add");
                    args.Add(component);
                }
            }
        }
        else
        {
            foreach (string component in missingComponents)
            {
                args.Add("--add");
                args.Add(component);
            }
        }

        if (request.IncludeRecommended)
        {
            args.Add("--includeRecommended");
        }

        if (request.IncludeOptional)
        {
            args.Add("--includeOptional");
        }

        return args;
    }

    private HashSet<string> ReadInstalledComponents(
        VsSettingsHandler.VsInstanceInfo instance,
        HashSet<string> vsWherePackages)
    {
        HashSet<string> installed = new(vsWherePackages, StringComparer.OrdinalIgnoreCase);

        string instancesRoot = vsEnvironment.GetVsInstancesRootPath();
        string statePath = Path.Combine(instancesRoot, instance.InstanceId, "state.json");
        if (File.Exists(statePath))
        {
            string stateJson = File.ReadAllText(statePath);
            foreach (string id in ParseInstalledComponentsFromStateJson(stateJson))
            {
                installed.Add(id);
            }
        }

        return installed;
    }

    private async Task<(VsSettingsHandler.VsInstanceInfo? Instance, HashSet<string> Packages)> ResolveInstanceAsync(
        VsComponentsProperties desired,
        CancellationToken cancellationToken)
    {
        string? vswhere = vsEnvironment.ResolveVsWherePath();
        if (vswhere is null)
        {
            return (null, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        }

        List<string> args = ["-all", "-prerelease", "-format", "json"];
        if (!string.IsNullOrWhiteSpace(desired.ProductId))
        {
            args.Add("-products");
            args.Add(desired.ProductId);
        }
        else
        {
            args.Add("-products");
            args.Add("*");
        }

        DscToolProcessResult result = await processRunner.RunAsync(vswhere, args, TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0 || string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return (null, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        }

        return SelectInstance(result.StandardOutput, desired.ChannelId, desired.InstallationPath);
    }

    internal static (VsSettingsHandler.VsInstanceInfo? Instance, HashSet<string> Packages) SelectInstance(
        string vsWhereJson,
        string? channelId,
        string? installationPath)
    {
        HashSet<string> emptyPackages = new(StringComparer.OrdinalIgnoreCase);
        string clean = DscToolProcessRunner.StripAnsiSequences(vsWhereJson).Trim();
        if (clean.Length == 0)
        {
            return (null, emptyPackages);
        }

        using JsonDocument doc = JsonDocument.Parse(clean);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return (null, emptyPackages);
        }

        string? normalizedTargetPath = string.IsNullOrWhiteSpace(installationPath)
            ? null
            : NormalizeDirectoryPath(installationPath);

        Regex? channelPrefixRegex = !string.IsNullOrWhiteSpace(channelId) && VersionPrefixRegex().IsMatch(channelId)
            ? new Regex($"^{Regex.Escape(channelId)}(?:\\.|$)", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
            : null;

        List<(VsSettingsHandler.VsInstanceInfo Info, HashSet<string> Packages)> matches = [];
        foreach (JsonElement inst in doc.RootElement.EnumerateArray())
        {
            if (inst.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string? instanceId = TryGetString(inst, "instanceId");
            string? installPath = TryGetString(inst, "installationPath");
            string? verText = TryGetString(inst, "installationVersion");
            if (string.IsNullOrWhiteSpace(instanceId)
                || string.IsNullOrWhiteSpace(installPath)
                || !Version.TryParse(verText, out Version? ver))
            {
                continue;
            }

            if (normalizedTargetPath is not null
                && !string.Equals(NormalizeDirectoryPath(installPath), normalizedTargetPath, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string instChannel = TryGetString(inst, "channelId") ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(channelId))
            {
                bool channelMatched = string.Equals(instChannel, channelId, StringComparison.OrdinalIgnoreCase)
                    || (channelPrefixRegex is not null && channelPrefixRegex.IsMatch(verText));
                if (!channelMatched)
                {
                    continue;
                }
            }

            string? productPath = TryGetString(inst, "productPath");
            if (string.IsNullOrWhiteSpace(productPath))
            {
                productPath = Path.Combine(installPath, "Common7", "IDE", "devenv.exe");
            }

            bool isComplete = !inst.TryGetProperty("isComplete", out JsonElement compEl) || compEl.ValueKind != JsonValueKind.False;
            bool isLaunchable = !inst.TryGetProperty("isLaunchable", out JsonElement launchEl) || launchEl.ValueKind != JsonValueKind.False;
            bool isReboot = inst.TryGetProperty("isRebootRequired", out JsonElement rebEl) && rebEl.ValueKind == JsonValueKind.True;

            HashSet<string> packages = new(StringComparer.OrdinalIgnoreCase);
            if (inst.TryGetProperty("packages", out JsonElement pkgArray) && pkgArray.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement pkg in pkgArray.EnumerateArray())
                {
                    if (pkg.ValueKind == JsonValueKind.Object)
                    {
                        string? pkgId = TryGetString(pkg, "id");
                        if (!string.IsNullOrWhiteSpace(pkgId))
                        {
                            packages.Add(pkgId);
                        }
                    }
                    else if (pkg.ValueKind == JsonValueKind.String)
                    {
                        string? pkgId = pkg.GetString();
                        if (!string.IsNullOrWhiteSpace(pkgId))
                        {
                            packages.Add(pkgId);
                        }
                    }
                }
            }

            matches.Add((
                new VsSettingsHandler.VsInstanceInfo(instanceId, installPath, ver, instChannel, productPath, isComplete, isLaunchable, isReboot),
                packages));
        }

        if (matches.Count == 0)
        {
            return (null, emptyPackages);
        }

        (VsSettingsHandler.VsInstanceInfo best, HashSet<string> bestPackages) = matches
            .OrderByDescending(static m => m.Info.IsComplete && !m.Info.IsRebootRequired && m.Info.IsLaunchable)
            .ThenByDescending(static m => m.Info.IsLaunchable)
            .ThenByDescending(static m => m.Info.IsComplete)
            .ThenByDescending(static m => !m.Info.IsRebootRequired)
            .ThenByDescending(static m => m.Info.InstallationVersion)
            .First();

        return (best, bestPackages);
    }

    private static List<string> ComputeMissingComponents(
        IReadOnlyList<string> requestedComponents,
        HashSet<string> installedComponents)
    {
        List<string> missing = [];
        foreach (string component in requestedComponents)
        {
            if (!installedComponents.Contains(component))
            {
                missing.Add(component);
            }
        }

        return missing;
    }

    private static VsComponentsProperties CreateState(
        VsComponentsProperties desired,
        ValidatedRequest request,
        bool configured,
        IReadOnlyList<string> missing,
        IReadOnlyList<DscRestartRequired>? restartRequired) =>
        new()
        {
            ProductId = desired.ProductId,
            ChannelId = desired.ChannelId,
            InstallationPath = desired.InstallationPath,
            VsConfigFile = desired.VsConfigFile,
            Components = desired.Components,
            IncludeRecommended = request.IncludeRecommended,
            IncludeOptional = request.IncludeOptional,
            TimeoutSeconds = request.TimeoutSeconds,
            Configured = configured,
            MissingComponents = missing,
            RestartRequired = restartRequired,
        };

    private static ValidatedRequest ValidateAndResolveRequest(VsComponentsProperties desired)
    {
        if (desired.ProductId is not null)
        {
            ValidateSingleLine(desired.ProductId, "productId");
        }

        if (desired.ChannelId is not null)
        {
            ValidateSingleLine(desired.ChannelId, "channelId");
        }

        if (desired.InstallationPath is not null)
        {
            ValidateSingleLine(desired.InstallationPath, "installationPath");
        }

        if (desired.VsConfigFile is not null)
        {
            ValidateSingleLine(desired.VsConfigFile, "vsConfigFile");
        }

        int timeoutSeconds = desired.TimeoutSeconds ?? DefaultTimeoutSeconds;
        if (timeoutSeconds < 1)
        {
            throw new DscResourceInputException("Parameter 'timeoutSeconds' must be at least 1.");
        }

        bool hasVsConfig = !string.IsNullOrWhiteSpace(desired.VsConfigFile);
        bool hasComponents = desired.Components is { Count: > 0 };
        if (!hasVsConfig && !hasComponents)
        {
            throw new DscResourceInputException("At least one of 'vsConfigFile' or 'components' must be specified.");
        }

        List<string> requested = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> vsConfigSet = new(StringComparer.OrdinalIgnoreCase);
        string? resolvedVsConfig = null;

        if (hasVsConfig)
        {
            resolvedVsConfig = Path.GetFullPath(desired.VsConfigFile!);
            if (!File.Exists(resolvedVsConfig))
            {
                throw new FileNotFoundException(
                    $"Visual Studio configuration file '{desired.VsConfigFile}' does not exist.",
                    resolvedVsConfig);
            }

            string json = File.ReadAllText(resolvedVsConfig);
            foreach (string component in ParseVsConfigJson(json, desired.VsConfigFile!))
            {
                vsConfigSet.Add(component);
                if (seen.Add(component))
                {
                    requested.Add(component);
                }
            }
        }

        if (desired.Components is not null)
        {
            if (desired.Components.Count == 0)
            {
                throw new DscResourceInputException("Parameter 'components' must contain at least one component ID when specified.");
            }

            foreach (string component in desired.Components)
            {
                ValidateComponentId(component, "components");
                string trimmed = component.Trim();
                if (seen.Add(trimmed))
                {
                    requested.Add(trimmed);
                }
            }
        }

        if (requested.Count == 0)
        {
            throw new DscResourceInputException("No Visual Studio component IDs were found in 'vsConfigFile' or 'components'.");
        }

        return new ValidatedRequest(
            resolvedVsConfig,
            vsConfigSet,
            requested,
            desired.IncludeRecommended ?? true,
            desired.IncludeOptional ?? false,
            timeoutSeconds);
    }

    private static void ValidateComponentId(string value, string paramName)
    {
        ValidateSingleLine(value, paramName);
        string trimmed = value.Trim();
        if (trimmed.StartsWith('-'))
        {
            throw new DscResourceInputException($"Component ID '{trimmed}' in '{paramName}' cannot start with '-'.");
        }

        foreach (char c in trimmed)
        {
            if (char.IsWhiteSpace(c))
            {
                throw new DscResourceInputException($"Component ID '{trimmed}' in '{paramName}' cannot contain whitespace.");
            }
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

    private static string NormalizeDirectoryPath(string path)
    {
        string full = Path.GetFullPath(path.Trim());
        return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static string? TryGetString(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out JsonElement el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    [GeneratedRegex(@"^\d+(?:\.\d+)*$")]
    private static partial Regex VersionPrefixRegex();

    internal sealed record ValidatedRequest(
        string? ResolvedVsConfigFile,
        HashSet<string> VsConfigComponentSet,
        IReadOnlyList<string> RequestedComponents,
        bool IncludeRecommended,
        bool IncludeOptional,
        int TimeoutSeconds);
}