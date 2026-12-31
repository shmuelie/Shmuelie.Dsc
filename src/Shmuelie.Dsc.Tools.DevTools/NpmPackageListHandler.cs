using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class NpmPackageListHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<NpmPackageListProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListProperties)
{
    public override string ResourceType => NpmPackageListResource.ResourceType;

    public override string CommandName => "npm-package-list";

    public override string Description => "Manage multiple globally installed npm packages in a single batched npm list/install pass.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Npm", "Node", "Package", "Batch"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf;

    protected override async Task<NpmPackageListProperties> GetCoreAsync(
        NpmPackageListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        (List<string> drifted, _, _) = await EvaluateAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return CreateState(desired, drifted);
    }

    protected override async Task<DscResourceTestResult<NpmPackageListProperties>> TestCoreAsync(
        NpmPackageListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        (List<string> drifted, _, _) = await EvaluateAsync(desired, context, cancellationToken).ConfigureAwait(false);
        NpmPackageListProperties actual = CreateState(desired, drifted);
        return drifted.Count == 0
            ? new DscResourceTestResult<NpmPackageListProperties>(actual, true, [])
            : new DscResourceTestResult<NpmPackageListProperties>(actual, false, ["packages"]);
    }

    protected override async Task<DscResourceSetResult<NpmPackageListProperties>> SetCoreAsync(
        NpmPackageListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        (List<string> drifted, List<NpmPackageListEntry> toInstall, List<string> toUninstall) =
            await EvaluateAsync(desired, context, cancellationToken).ConfigureAwait(false);

        NpmPackageListProperties before = CreateState(desired, drifted);
        if (drifted.Count == 0)
        {
            return new DscResourceSetResult<NpmPackageListProperties>(before, before, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<NpmPackageListProperties>(before, CreateState(desired, []), ["packages"]);
        }

        string npm = NpmPackageHandler.ResolveNpm(processRunner)
            ?? throw new InvalidOperationException("npm CLI is not installed or not found on PATH.");

        if (toInstall.Count > 0)
        {
            List<string> installArgs = ["install", "-g"];
            if (desired.Registry is not null)
            {
                installArgs.Add("--registry");
                installArgs.Add(desired.Registry);
            }

            foreach (NpmPackageListEntry entry in toInstall)
            {
                installArgs.Add(entry.Version is null ? entry.Name : $"{entry.Name}@{entry.Version}");
            }

            DscToolProcessResult installResult = await processRunner.RunAsync(npm, installArgs, timeout: null, cancellationToken).ConfigureAwait(false);
            if (!installResult.Found || installResult.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"npm install -g failed (exit {installResult.ExitCode}): {DevToolsHostFactory.CombineOutput(installResult).Trim()}");
            }
        }

        if (toUninstall.Count > 0)
        {
            List<string> uninstallArgs = ["uninstall", "-g", .. toUninstall];
            DscToolProcessResult uninstallResult = await processRunner.RunAsync(npm, uninstallArgs, timeout: null, cancellationToken).ConfigureAwait(false);
            if (!uninstallResult.Found || uninstallResult.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"npm uninstall -g failed (exit {uninstallResult.ExitCode}): {DevToolsHostFactory.CombineOutput(uninstallResult).Trim()}");
            }
        }

        NpmPackageListProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<NpmPackageListProperties>(before, after, ["packages"]);
    }

    private async Task<(List<string> Drifted, List<NpmPackageListEntry> ToInstall, List<string> ToUninstall)> EvaluateAsync(
        NpmPackageListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, string> installed = new Dictionary<string, string>(StringComparer.Ordinal);
        string? npm = NpmPackageHandler.ResolveNpm(processRunner);
        if (npm is not null)
        {
            installed = await NpmPackageHandler.ListGlobalPackagesAsync(processRunner, npm, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await context.TraceAsync(DscMessageLevel.Information, "npm CLI was not found on PATH; reporting all desired packages as missing.", cancellationToken).ConfigureAwait(false);
        }

        List<string> drifted = [];
        List<NpmPackageListEntry> toInstall = [];
        List<string> toUninstall = [];

        foreach (NpmPackageListEntry entry in desired.Packages)
        {
            bool isInstalled = installed.TryGetValue(entry.Name, out string? installedVersion);
            bool desiredExist = entry.Exist ?? true;

            if (desiredExist)
            {
                if (!isInstalled
                    || (entry.Version is not null && !NpmPackageHandler.MatchesVersion(installedVersion, entry.Version)))
                {
                    drifted.Add(entry.Name);
                    toInstall.Add(entry);
                }
            }
            else if (isInstalled)
            {
                drifted.Add(entry.Name);
                toUninstall.Add(entry.Name);
            }
        }

        return (drifted, toInstall, toUninstall);
    }

    private static NpmPackageListProperties CreateState(NpmPackageListProperties desired, IReadOnlyList<string> missingPackages) =>
        new()
        {
            Packages = desired.Packages,
            Registry = desired.Registry,
            InSync = missingPackages.Count == 0,
            MissingPackages = missingPackages,
        };

    private static void ValidateInput(NpmPackageListProperties desired)
    {
        if (desired.Packages is null || desired.Packages.Count == 0)
        {
            throw new DscResourceInputException("Parameter 'packages' must contain at least one package entry.");
        }

        if (desired.Registry is not null)
        {
            NpmPackageHandler.ValidateRegistry(desired.Registry);
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (NpmPackageListEntry entry in desired.Packages)
        {
            if (entry is null)
            {
                throw new DscResourceInputException("Parameter 'packages' cannot contain null entries.");
            }

            NpmPackageHandler.ValidatePackageName(entry.Name);
            if (entry.Version is not null)
            {
                NpmPackageHandler.ValidateVersion(entry.Version);
            }

            if (!seen.Add(entry.Name))
            {
                throw new DscResourceInputException($"Duplicate package '{entry.Name}' in 'packages'.");
            }
        }
    }
}