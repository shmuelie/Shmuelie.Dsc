using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed partial class NpmPackageHandler(IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<NpmPackageProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageProperties),
      IDscResourceHandler
{
    public override string ResourceType => NpmPackageResource.ResourceType;

    public override string CommandName => "npm-package";

    public override string Description => "Manage a globally installed npm package.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Npm", "Node", "Package"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static IReadOnlyDictionary<string, string> ParseGlobalListJson(string stdout)
    {
        Dictionary<string, string> packages = new(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return packages;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(stdout).Trim();
        int jsonStart = clean.IndexOf('{');
        if (jsonStart < 0)
        {
            return packages;
        }

        using JsonDocument doc = JsonDocument.Parse(clean[jsonStart..]);
        if (doc.RootElement.ValueKind != JsonValueKind.Object
            || !doc.RootElement.TryGetProperty("dependencies", out JsonElement deps)
            || deps.ValueKind != JsonValueKind.Object)
        {
            return packages;
        }

        foreach (JsonProperty prop in deps.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.Object
                && prop.Value.TryGetProperty("version", out JsonElement verEl)
                && verEl.ValueKind == JsonValueKind.String)
            {
                string? ver = verEl.GetString();
                if (!string.IsNullOrWhiteSpace(ver))
                {
                    packages[prop.Name] = ver;
                }
            }
        }

        return packages;
    }

    internal static bool MatchesVersion(string? installedVersion, string desiredVersion)
    {
        if (string.IsNullOrWhiteSpace(installedVersion))
        {
            return false;
        }

        string installed = installedVersion.Trim().TrimStart('v', 'V');
        string desired = desiredVersion.Trim();
        if (desired.Length == 0)
        {
            return true;
        }

        if (desired is "*" or "latest")
        {
            return true;
        }

        string exactDesired = desired.TrimStart('=', 'v', 'V');
        if (StringComparer.OrdinalIgnoreCase.Equals(installed, exactDesired))
        {
            return true;
        }

        if (!TryParseSemVer(installed, out SemVer instVer))
        {
            return false;
        }

        // Caret range: ^major.minor.patch
        if (desired.StartsWith('^') && TryParseSemVer(desired[1..].TrimStart('v', 'V'), out SemVer caretMin))
        {
            SemVer caretMax = caretMin.Major > 0
                ? new SemVer(caretMin.Major + 1, 0, 0)
                : caretMin.Minor > 0
                    ? new SemVer(0, caretMin.Minor + 1, 0)
                    : new SemVer(0, 0, caretMin.Patch + 1);
            return instVer.CompareTo(caretMin) >= 0 && instVer.CompareTo(caretMax) < 0;
        }

        // Tilde range: ~major.minor.patch
        if (desired.StartsWith('~') && TryParseSemVer(desired[1..].TrimStart('v', 'V'), out SemVer tildeMin))
        {
            SemVer tildeMax = new(tildeMin.Major, tildeMin.Minor + 1, 0);
            return instVer.CompareTo(tildeMin) >= 0 && instVer.CompareTo(tildeMax) < 0;
        }

        // Wildcard ranges: 1.*, 1.x, 1.2.*, 1.2.x
        Match wildcard = WildcardVersionRegex().Match(desired);
        if (wildcard.Success)
        {
            int major = int.Parse(wildcard.Groups["major"].Value, CultureInfo.InvariantCulture);
            if (instVer.Major != major)
            {
                return false;
            }

            if (wildcard.Groups["minor"].Success)
            {
                int minor = int.Parse(wildcard.Groups["minor"].Value, CultureInfo.InvariantCulture);
                return instVer.Minor == minor;
            }

            return true;
        }

        return false;
    }

    protected override async Task<NpmPackageProperties> GetCoreAsync(
        NpmPackageProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string? npm = ResolveNpm();
        if (npm is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "npm CLI was not found on PATH; reporting _exist=false.", cancellationToken).ConfigureAwait(false);
            return new NpmPackageProperties
            {
                Name = desired.Name,
                Version = desired.Version,
                Registry = desired.Registry,
                Exist = false,
            };
        }

        IReadOnlyDictionary<string, string> installed = await ListGlobalPackagesAsync(npm, cancellationToken).ConfigureAwait(false);
        if (installed.TryGetValue(desired.Name, out string? installedVersion))
        {
            return new NpmPackageProperties
            {
                Name = desired.Name,
                Version = desired.Version,
                Registry = desired.Registry,
                Exist = true,
                InstalledVersion = installedVersion,
            };
        }

        return new NpmPackageProperties
        {
            Name = desired.Name,
            Version = desired.Version,
            Registry = desired.Registry,
            Exist = false,
        };
    }

    protected override async Task<DscResourceTestResult<NpmPackageProperties>> TestCoreAsync(
        NpmPackageProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        NpmPackageProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;

        List<string> diff = [];
        if (desiredExist)
        {
            if (actual.Exist != true)
            {
                diff.Add("_exist");
            }
            else if (desired.Version is not null && !MatchesVersion(actual.InstalledVersion, desired.Version))
            {
                diff.Add("version");
            }
        }
        else if (actual.Exist == true)
        {
            diff.Add("_exist");
        }

        return new DscResourceTestResult<NpmPackageProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<NpmPackageProperties>> SetCoreAsync(
        NpmPackageProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        DscResourceTestResult<NpmPackageProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<NpmPackageProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            NpmPackageProperties simulated = desiredExist
                ? new NpmPackageProperties
                {
                    Name = desired.Name,
                    Version = desired.Version,
                    Registry = desired.Registry,
                    Exist = true,
                    InstalledVersion = desired.Version ?? test.ActualState.InstalledVersion,
                }
                : new NpmPackageProperties
                {
                    Name = desired.Name,
                    Version = desired.Version,
                    Registry = desired.Registry,
                    Exist = false,
                };
            return new DscResourceSetResult<NpmPackageProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        string npm = ResolveNpm()
            ?? throw new InvalidOperationException("npm CLI is not installed or not found on PATH.");

        if (desiredExist)
        {
            await InstallAsync(npm, desired.Name, desired.Version, desired.Registry, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await UninstallAsync(npm, desired.Name, cancellationToken).ConfigureAwait(false);
        }

        NpmPackageProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<NpmPackageProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override async Task DeleteCoreAsync(
        NpmPackageProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        NpmPackageProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.Exist != true)
        {
            return;
        }

        string npm = ResolveNpm()
            ?? throw new InvalidOperationException("npm CLI is not installed or not found on PATH.");
        await UninstallAsync(npm, desired.Name, cancellationToken).ConfigureAwait(false);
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
        NpmPackageProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        return ExportAllAsync(context, cancellationToken);
    }

    private async Task<DscConfigurationDocument> ExportAllAsync(
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? npm = ResolveNpm();
        if (npm is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "npm CLI was not found on PATH; exporting 0 global packages.", cancellationToken).ConfigureAwait(false);
            return GitHubCliUtilities.EmptyExportDocument();
        }

        IReadOnlyDictionary<string, string> installed = await ListGlobalPackagesAsync(npm, cancellationToken).ConfigureAwait(false);
        List<NpmPackageResource> resources = new(installed.Count);
        foreach (KeyValuePair<string, string> entry in installed.OrderBy(static kv => kv.Key, StringComparer.Ordinal))
        {
            resources.Add(new NpmPackageResource
            {
                Name = $"npm-package-{entry.Key}",
                Properties = new NpmPackageProperties
                {
                    Name = entry.Key,
                    Version = entry.Value,
                    Exist = true,
                    InstalledVersion = entry.Value,
                },
            });
        }

        return GitHubCliUtilities.CreateExportDocument(
            resources,
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageResource);
    }

    internal static async Task<IReadOnlyDictionary<string, string>> ListGlobalPackagesAsync(
        IDscToolProcessRunner processRunner,
        string npm,
        CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(
            npm,
            ["list", "-g", "--depth=0", "--json"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!result.Found)
        {
            throw new InvalidOperationException($"Failed to invoke npm CLI: {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }

        string stdout = result.StandardOutput;
        if (string.IsNullOrWhiteSpace(stdout))
        {
            if (result.ExitCode == 0)
            {
                return new Dictionary<string, string>(StringComparer.Ordinal);
            }

            // npm list -g exits non-zero with empty output only on unexpected failure
            throw new InvalidOperationException($"npm list -g failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }

        try
        {
            return ParseGlobalListJson(stdout);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Failed to parse JSON output from npm list -g (exit {result.ExitCode}): {ex.Message}", ex);
        }
    }

    private Task<IReadOnlyDictionary<string, string>> ListGlobalPackagesAsync(
        string npm,
        CancellationToken cancellationToken) =>
        ListGlobalPackagesAsync(processRunner, npm, cancellationToken);

    private async Task InstallAsync(
        string npm,
        string name,
        string? version,
        string? registry,
        CancellationToken cancellationToken)
    {
        string spec = version is null ? name : $"{name}@{version}";
        List<string> args = ["install", "-g"];
        if (registry is not null)
        {
            args.Add("--registry");
            args.Add(registry);
        }

        args.Add(spec);

        DscToolProcessResult result = await processRunner.RunAsync(npm, args, timeout: null, cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"npm install -g '{spec}' failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }
    }

    private async Task UninstallAsync(string npm, string name, CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(
            npm,
            ["uninstall", "-g", name],
            timeout: null,
            cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"npm uninstall -g '{name}' failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }
    }

    internal static string? ResolveNpm(IDscToolProcessRunner processRunner)
    {
        if (OperatingSystem.IsWindows())
        {
            string? cmd = processRunner.ResolveExecutable("npm.cmd") ?? processRunner.ResolveExecutable("npm");
            if (cmd is not null)
            {
                return cmd;
            }

            processRunner.RefreshProcessPath();
            return processRunner.ResolveExecutable("npm.cmd") ?? processRunner.ResolveExecutable("npm");
        }

        return DevToolsHostFactory.ResolveWithRefresh(processRunner, "npm");
    }

    private string? ResolveNpm() => ResolveNpm(processRunner);

    internal static void ValidatePackageName(string name)
    {
        GitHubCliUtilities.ValidateIdentifier(name, "name");
        DscToolProcessRunner.ValidateShellSafeArgument(name, "name");
        if (!NpmPackageNameRegex().IsMatch(name))
        {
            throw new DscResourceInputException($"Parameter 'name' value '{name}' is not a valid npm package name.");
        }
    }

    internal static void ValidateVersion(string version)
    {
        GitHubCliUtilities.ValidateSingleLineValue(version, "version", allowEmpty: false);
        string trimmedVersion = version.Trim();
        if (trimmedVersion.StartsWith('-'))
        {
            throw new DscResourceInputException("Parameter 'version' cannot start with '-'.");
        }

        DscToolProcessRunner.ValidateShellSafeArgument(version, "version");
    }

    internal static void ValidateRegistry(string registry)
    {
        GitHubCliUtilities.ValidateIdentifier(registry, "registry");
        DscToolProcessRunner.ValidateShellSafeArgument(registry, "registry");
        if (!Uri.TryCreate(registry, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new DscResourceInputException($"Parameter 'registry' value '{registry}' must be an absolute HTTP or HTTPS URL.");
        }
    }

    private static void ValidateInput(NpmPackageProperties desired)
    {
        ValidatePackageName(desired.Name);

        if (desired.Version is not null)
        {
            ValidateVersion(desired.Version);
        }

        if (desired.Registry is not null)
        {
            ValidateRegistry(desired.Registry);
        }
    }

    private static bool TryParseSemVer(string text, out SemVer version)
    {
        Match m = SemVerRegex().Match(text);
        if (!m.Success)
        {
            version = default;
            return false;
        }

        int major = int.Parse(m.Groups["major"].Value, CultureInfo.InvariantCulture);
        int minor = m.Groups["minor"].Success ? int.Parse(m.Groups["minor"].Value, CultureInfo.InvariantCulture) : 0;
        int patch = m.Groups["patch"].Success ? int.Parse(m.Groups["patch"].Value, CultureInfo.InvariantCulture) : 0;
        version = new SemVer(major, minor, patch);
        return true;
    }

    private readonly record struct SemVer(int Major, int Minor, int Patch) : IComparable<SemVer>
    {
        public int CompareTo(SemVer other)
        {
            int c = Major.CompareTo(other.Major);
            if (c != 0)
            {
                return c;
            }

            c = Minor.CompareTo(other.Minor);
            return c != 0 ? c : Patch.CompareTo(other.Patch);
        }
    }

    [GeneratedRegex(@"^(?:@[A-Za-z0-9._-]+/)?[A-Za-z0-9][A-Za-z0-9._-]*$")]
    private static partial Regex NpmPackageNameRegex();

    [GeneratedRegex(@"^(?<major>\d+)(?:\.(?<minor>\d+)(?:\.(?<patch>\d+))?)?(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$")]
    private static partial Regex SemVerRegex();

    [GeneratedRegex(@"^(?<major>\d+)(?:\.(?<minor>\d+))?\.[xX*]$")]
    private static partial Regex WildcardVersionRegex();
}