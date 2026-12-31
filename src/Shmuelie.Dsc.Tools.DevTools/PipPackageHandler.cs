using System.Text.Json;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed partial class PipPackageHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<PipPackageProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageProperties),
      IDscResourceHandler
{
    public override string ResourceType => PipPackageResource.ResourceType;

    public override string CommandName => "pip-package";

    public override string Description => "Manage a Python package installed via pip.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Python", "Pip", "Package"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static string NormalizePep503Name(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return Pep503SeparatorRegex().Replace(name.Trim(), "-").ToLowerInvariant();
    }

    internal static IReadOnlyList<(string Name, string Version)> ParsePipListJson(string stdout)
    {
        List<(string Name, string Version)> results = [];
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return results;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(stdout).Trim();
        int arrayStart = clean.IndexOf('[');
        if (arrayStart < 0)
        {
            return results;
        }

        using JsonDocument doc = JsonDocument.Parse(clean[arrayStart..]);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return results;
        }

        foreach (JsonElement item in doc.RootElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (item.TryGetProperty("name", out JsonElement nameEl)
                && nameEl.ValueKind == JsonValueKind.String
                && item.TryGetProperty("version", out JsonElement verEl)
                && verEl.ValueKind == JsonValueKind.String)
            {
                string? pkgName = nameEl.GetString();
                string? pkgVer = verEl.GetString();
                if (!string.IsNullOrWhiteSpace(pkgName) && !string.IsNullOrWhiteSpace(pkgVer))
                {
                    results.Add((pkgName, pkgVer));
                }
            }
        }

        return results;
    }

    protected override async Task<PipPackageProperties> GetCoreAsync(
        PipPackageProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string? python = ResolvePython(desired.PythonExecutable);
        if (python is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "Python executable was not found on PATH; reporting _exist=false.", cancellationToken).ConfigureAwait(false);
            return CreateAbsentState(desired);
        }

        IReadOnlyList<(string Name, string Version)>? installed = await TryListInstalledAsync(python, context, cancellationToken).ConfigureAwait(false);
        if (installed is null)
        {
            return CreateAbsentState(desired);
        }

        string normalizedTarget = NormalizePep503Name(desired.Name);
        foreach ((string pkgName, string pkgVersion) in installed)
        {
            if (StringComparer.Ordinal.Equals(NormalizePep503Name(pkgName), normalizedTarget))
            {
                return new PipPackageProperties
                {
                    Name = desired.Name,
                    Version = desired.Version,
                    IndexUrl = desired.IndexUrl,
                    PythonExecutable = desired.PythonExecutable,
                    Exist = true,
                    InstalledVersion = pkgVersion,
                };
            }
        }

        return CreateAbsentState(desired);
    }

    protected override async Task<DscResourceTestResult<PipPackageProperties>> TestCoreAsync(
        PipPackageProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        PipPackageProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;

        List<string> diff = [];
        if (desiredExist)
        {
            if (actual.Exist != true)
            {
                diff.Add("_exist");
            }
            else if (desired.Version is not null
                && !StringComparer.OrdinalIgnoreCase.Equals(actual.InstalledVersion?.Trim(), desired.Version.Trim()))
            {
                diff.Add("version");
            }
        }
        else if (actual.Exist == true)
        {
            diff.Add("_exist");
        }

        return new DscResourceTestResult<PipPackageProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<PipPackageProperties>> SetCoreAsync(
        PipPackageProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        DscResourceTestResult<PipPackageProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<PipPackageProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            PipPackageProperties simulated = desiredExist
                ? new PipPackageProperties
                {
                    Name = desired.Name,
                    Version = desired.Version,
                    IndexUrl = desired.IndexUrl,
                    PythonExecutable = desired.PythonExecutable,
                    Exist = true,
                    InstalledVersion = desired.Version ?? test.ActualState.InstalledVersion,
                }
                : CreateAbsentState(desired);
            return new DscResourceSetResult<PipPackageProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        string python = ResolvePython(desired.PythonExecutable)
            ?? throw new InvalidOperationException(
                desired.PythonExecutable is not null
                    ? $"Python executable '{desired.PythonExecutable}' was not found."
                    : "Python executable (python/python3/py) was not found on PATH.");

        if (desiredExist)
        {
            await InstallAsync(python, desired.Name, desired.Version, desired.IndexUrl, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await UninstallAsync(python, desired.Name, cancellationToken).ConfigureAwait(false);
        }

        PipPackageProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<PipPackageProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override async Task DeleteCoreAsync(
        PipPackageProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        PipPackageProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.Exist != true)
        {
            return;
        }

        string python = ResolvePython(desired.PythonExecutable)
            ?? throw new InvalidOperationException("Python executable was not found on PATH.");
        await UninstallAsync(python, desired.Name, cancellationToken).ConfigureAwait(false);
    }

    Task<DscConfigurationDocument> IDscResourceHandler.ExportAsync(
        JsonElement? properties,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string? pythonExecutable = null;
        if (properties is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined } element)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new DscResourceInputException($"Resource '{ResourceType}' export filter must be a JSON object.");
            }

            if (element.TryGetProperty("pythonExecutable", out JsonElement pyEl) && pyEl.ValueKind != JsonValueKind.Null)
            {
                if (pyEl.ValueKind != JsonValueKind.String)
                {
                    throw new DscResourceInputException("Parameter 'pythonExecutable' must be a string.");
                }

                pythonExecutable = pyEl.GetString();
            }
        }

        return ExportPackagesAsync(pythonExecutable, context, cancellationToken);
    }

    protected override Task<DscConfigurationDocument> ExportCoreAsync(
        PipPackageProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        return ExportPackagesAsync(filter?.PythonExecutable, context, cancellationToken);
    }

    private async Task<DscConfigurationDocument> ExportPackagesAsync(
        string? pythonExecutable,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        if (pythonExecutable is not null)
        {
            ValidateExecutable(pythonExecutable);
        }

        string? python = ResolvePython(pythonExecutable);
        if (python is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "Python executable was not found on PATH; exporting 0 pip packages.", cancellationToken).ConfigureAwait(false);
            return GitHubCliUtilities.EmptyExportDocument();
        }

        IReadOnlyList<(string Name, string Version)>? installed = await TryListInstalledAsync(python, context, cancellationToken).ConfigureAwait(false);
        if (installed is null || installed.Count == 0)
        {
            return GitHubCliUtilities.EmptyExportDocument();
        }

        List<PipPackageResource> resources = new(installed.Count);
        foreach ((string pkgName, string pkgVersion) in installed.OrderBy(static p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            resources.Add(new PipPackageResource
            {
                Name = $"pip-package-{NormalizePep503Name(pkgName)}",
                Properties = new PipPackageProperties
                {
                    Name = pkgName,
                    Version = pkgVersion,
                    PythonExecutable = pythonExecutable,
                    Exist = true,
                    InstalledVersion = pkgVersion,
                },
            });
        }

        return GitHubCliUtilities.CreateExportDocument(
            resources,
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageResource);
    }

    internal static async Task<IReadOnlyList<(string Name, string Version)>?> TryListInstalledAsync(
        IDscToolProcessRunner processRunner,
        string python,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(
            python,
            ["-m", "pip", "list", "--format=json"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found)
        {
            await context.TraceAsync(DscMessageLevel.Information, $"Python executable '{python}' could not be started; reporting absent.", cancellationToken).ConfigureAwait(false);
            return null;
        }

        if (result.ExitCode != 0)
        {
            if (combined.Contains("No module named pip", StringComparison.OrdinalIgnoreCase))
            {
                await context.TraceAsync(DscMessageLevel.Information, "pip module is not installed for the resolved Python executable; reporting absent.", cancellationToken).ConfigureAwait(false);
                return null;
            }

            throw new InvalidOperationException($"pip list failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        try
        {
            return ParsePipListJson(result.StandardOutput);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Failed to parse JSON output from pip list: {ex.Message}", ex);
        }
    }

    private Task<IReadOnlyList<(string Name, string Version)>?> TryListInstalledAsync(
        string python,
        DscResourceContext context,
        CancellationToken cancellationToken) =>
        TryListInstalledAsync(processRunner, python, context, cancellationToken);

    private async Task InstallAsync(
        string python,
        string name,
        string? version,
        string? indexUrl,
        CancellationToken cancellationToken)
    {
        string spec = version is null ? name : $"{name}=={version}";
        List<string> args = ["-m", "pip", "install"];
        if (indexUrl is not null)
        {
            args.Add("--index-url");
            args.Add(indexUrl);
        }

        args.Add(spec);

        DscToolProcessResult result = await processRunner.RunAsync(python, args, timeout: null, cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"pip install '{spec}' failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }
    }

    private async Task UninstallAsync(string python, string name, CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(
            python,
            ["-m", "pip", "uninstall", "-y", name],
            timeout: null,
            cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"pip uninstall '{name}' failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }
    }

    internal static string? ResolvePython(IDscToolProcessRunner processRunner, string? explicitExecutable)
    {
        if (!string.IsNullOrWhiteSpace(explicitExecutable))
        {
            return DevToolsHostFactory.ResolveWithRefresh(processRunner, explicitExecutable);
        }

        string[] candidates = OperatingSystem.IsWindows()
            ? ["python", "python3", "py"]
            : ["python3", "python"];

        foreach (string candidate in candidates)
        {
            string? found = processRunner.ResolveExecutable(candidate);
            if (found is not null)
            {
                return found;
            }
        }

        processRunner.RefreshProcessPath();
        foreach (string candidate in candidates)
        {
            string? found = processRunner.ResolveExecutable(candidate);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private string? ResolvePython(string? explicitExecutable) =>
        ResolvePython(processRunner, explicitExecutable);

    private static PipPackageProperties CreateAbsentState(PipPackageProperties desired) =>
        new()
        {
            Name = desired.Name,
            Version = desired.Version,
            IndexUrl = desired.IndexUrl,
            PythonExecutable = desired.PythonExecutable,
            Exist = false,
        };

    internal static void ValidatePackageName(string name)
    {
        GitHubCliUtilities.ValidateIdentifier(name, "name");
        if (!PipPackageNameRegex().IsMatch(name))
        {
            throw new DscResourceInputException($"Parameter 'name' value '{name}' is not a valid Python distribution name.");
        }
    }

    internal static void ValidateIndexUrl(string indexUrl)
    {
        GitHubCliUtilities.ValidateIdentifier(indexUrl, "indexUrl");
        if (!Uri.TryCreate(indexUrl, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeFile))
        {
            throw new DscResourceInputException($"Parameter 'indexUrl' value '{indexUrl}' must be an absolute URL.");
        }
    }

    private static void ValidateInput(PipPackageProperties desired)
    {
        ValidatePackageName(desired.Name);

        if (desired.Version is not null)
        {
            GitHubCliUtilities.ValidateIdentifier(desired.Version, "version");
        }

        if (desired.IndexUrl is not null)
        {
            ValidateIndexUrl(desired.IndexUrl);
        }

        if (desired.PythonExecutable is not null)
        {
            ValidateExecutable(desired.PythonExecutable);
        }
    }

    internal static void ValidateExecutable(string value)
    {
        GitHubCliUtilities.ValidateSingleLineValue(value, "pythonExecutable", allowEmpty: false);
        if (value.Trim().StartsWith('-'))
        {
            throw new DscResourceInputException("Parameter 'pythonExecutable' cannot start with '-'.");
        }
    }

    [GeneratedRegex("[-_.]+")]
    private static partial Regex Pep503SeparatorRegex();

    [GeneratedRegex(@"^[A-Za-z0-9](?:[A-Za-z0-9._-]*[A-Za-z0-9])?$")]
    private static partial Regex PipPackageNameRegex();
}