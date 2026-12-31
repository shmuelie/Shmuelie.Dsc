using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class PipPackageListHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<PipPackageListProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListProperties)
{
    public override string ResourceType => PipPackageListResource.ResourceType;

    public override string CommandName => "pip-package-list";

    public override string Description => "Manage multiple Python packages via pip in a single batched list/install pass.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Python", "Pip", "Package", "Batch"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf;

    protected override async Task<PipPackageListProperties> GetCoreAsync(
        PipPackageListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        (List<string> drifted, _, _) = await EvaluateAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return CreateState(desired, drifted);
    }

    protected override async Task<DscResourceTestResult<PipPackageListProperties>> TestCoreAsync(
        PipPackageListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        (List<string> drifted, _, _) = await EvaluateAsync(desired, context, cancellationToken).ConfigureAwait(false);
        PipPackageListProperties actual = CreateState(desired, drifted);
        return drifted.Count == 0
            ? new DscResourceTestResult<PipPackageListProperties>(actual, true, [])
            : new DscResourceTestResult<PipPackageListProperties>(actual, false, ["packages"]);
    }

    protected override async Task<DscResourceSetResult<PipPackageListProperties>> SetCoreAsync(
        PipPackageListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        (List<string> drifted, List<PipPackageListEntry> toInstall, List<string> toUninstall) =
            await EvaluateAsync(desired, context, cancellationToken).ConfigureAwait(false);

        PipPackageListProperties before = CreateState(desired, drifted);
        if (drifted.Count == 0)
        {
            return new DscResourceSetResult<PipPackageListProperties>(before, before, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<PipPackageListProperties>(before, CreateState(desired, []), ["packages"]);
        }

        string python = PipPackageHandler.ResolvePython(processRunner, desired.PythonExecutable)
            ?? throw new InvalidOperationException(
                desired.PythonExecutable is not null
                    ? $"Python executable '{desired.PythonExecutable}' was not found."
                    : "Python executable (python/python3/py) was not found on PATH.");

        if (toInstall.Count > 0)
        {
            List<string> installArgs = ["-m", "pip", "install"];
            if (desired.IndexUrl is not null)
            {
                installArgs.Add("--index-url");
                installArgs.Add(desired.IndexUrl);
            }

            foreach (PipPackageListEntry entry in toInstall)
            {
                installArgs.Add(entry.Version is null ? entry.Name : $"{entry.Name}=={entry.Version}");
            }

            DscToolProcessResult installResult = await processRunner.RunAsync(python, installArgs, timeout: null, cancellationToken).ConfigureAwait(false);
            if (!installResult.Found || installResult.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"pip install failed (exit {installResult.ExitCode}): {DevToolsHostFactory.CombineOutput(installResult).Trim()}");
            }
        }

        if (toUninstall.Count > 0)
        {
            List<string> uninstallArgs = ["-m", "pip", "uninstall", "-y", .. toUninstall];
            DscToolProcessResult uninstallResult = await processRunner.RunAsync(python, uninstallArgs, timeout: null, cancellationToken).ConfigureAwait(false);
            if (!uninstallResult.Found || uninstallResult.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"pip uninstall failed (exit {uninstallResult.ExitCode}): {DevToolsHostFactory.CombineOutput(uninstallResult).Trim()}");
            }
        }

        PipPackageListProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<PipPackageListProperties>(before, after, ["packages"]);
    }

    private async Task<(List<string> Drifted, List<PipPackageListEntry> ToInstall, List<string> ToUninstall)> EvaluateAsync(
        PipPackageListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string> installedByNormalizedName = new(StringComparer.Ordinal);
        string? python = PipPackageHandler.ResolvePython(processRunner, desired.PythonExecutable);
        if (python is not null)
        {
            IReadOnlyList<(string Name, string Version)>? installed =
                await PipPackageHandler.TryListInstalledAsync(processRunner, python, context, cancellationToken).ConfigureAwait(false);
            if (installed is not null)
            {
                foreach ((string pkgName, string pkgVersion) in installed)
                {
                    installedByNormalizedName[PipPackageHandler.NormalizePep503Name(pkgName)] = pkgVersion;
                }
            }
        }
        else
        {
            await context.TraceAsync(DscMessageLevel.Information, "Python executable was not found on PATH; reporting all desired packages as missing.", cancellationToken).ConfigureAwait(false);
        }

        List<string> drifted = [];
        List<PipPackageListEntry> toInstall = [];
        List<string> toUninstall = [];

        foreach (PipPackageListEntry entry in desired.Packages)
        {
            string normalized = PipPackageHandler.NormalizePep503Name(entry.Name);
            bool isInstalled = installedByNormalizedName.TryGetValue(normalized, out string? installedVersion);
            bool desiredExist = entry.Exist ?? true;

            if (desiredExist)
            {
                if (!isInstalled
                    || (entry.Version is not null
                        && !StringComparer.OrdinalIgnoreCase.Equals(installedVersion?.Trim(), entry.Version.Trim())))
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

    private static PipPackageListProperties CreateState(PipPackageListProperties desired, IReadOnlyList<string> missingPackages) =>
        new()
        {
            Packages = desired.Packages,
            IndexUrl = desired.IndexUrl,
            PythonExecutable = desired.PythonExecutable,
            InSync = missingPackages.Count == 0,
            MissingPackages = missingPackages,
        };

    private static void ValidateInput(PipPackageListProperties desired)
    {
        if (desired.Packages is null || desired.Packages.Count == 0)
        {
            throw new DscResourceInputException("Parameter 'packages' must contain at least one package entry.");
        }

        if (desired.IndexUrl is not null)
        {
            PipPackageHandler.ValidateIndexUrl(desired.IndexUrl);
        }

        if (desired.PythonExecutable is not null)
        {
            PipPackageHandler.ValidateExecutable(desired.PythonExecutable);
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (PipPackageListEntry entry in desired.Packages)
        {
            if (entry is null)
            {
                throw new DscResourceInputException("Parameter 'packages' cannot contain null entries.");
            }

            PipPackageHandler.ValidatePackageName(entry.Name);
            if (entry.Version is not null)
            {
                GitHubCliUtilities.ValidateIdentifier(entry.Version, "version");
            }

            string normalized = PipPackageHandler.NormalizePep503Name(entry.Name);
            if (!seen.Add(normalized))
            {
                throw new DscResourceInputException($"Duplicate package '{entry.Name}' (PEP 503 normalized: '{normalized}') in 'packages'.");
            }
        }
    }
}