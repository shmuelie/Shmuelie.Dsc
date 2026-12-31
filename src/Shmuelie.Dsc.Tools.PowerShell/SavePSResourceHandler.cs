using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.PowerShell;

namespace Shmuelie.Dsc.Tools.PowerShell;

internal sealed partial class SavePSResourceHandler(
    IDscToolProcessRunner processRunner,
    PSResourceRepositoryStore repositoryStore)
    : DscSchemaResourceHandlerBase<SavePSResourceProperties>(
        ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties)
{
    public override string ResourceType => SavePSResourceResource.ResourceType;

    public override string CommandName => "save-ps-resource";

    public override string Description => "Save one or more PowerShell modules to a target directory via Save-PSResource.";

    public override IReadOnlyList<string> Tags => ["PowerShell", "PSResourceGet", "Modules"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    internal static bool IsModuleSatisfiedOnDisk(
        string modulesRoot,
        string moduleName,
        string? minimumVersion,
        bool includePrerelease,
        string? exactVersion = null)
    {
        string moduleDir = Path.Combine(modulesRoot, moduleName);
        if (!Directory.Exists(moduleDir))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(exactVersion))
        {
            if (!TryParsePsVersion(exactVersion, out PsVersion parsedExact))
            {
                return false;
            }

            string exactDir = Path.Combine(moduleDir, exactVersion.Trim());
            if (!Directory.Exists(exactDir))
            {
                return false;
            }

            string exactManifestPath = Path.Combine(exactDir, $"{moduleName}.psd1");
            return PsModuleManifestValidator.IsManifestValidOnDisk(exactManifestPath, parsedExact);
        }

        PsVersion? minVer = null;
        if (!string.IsNullOrWhiteSpace(minimumVersion))
        {
            if (!TryParsePsVersion(minimumVersion, out PsVersion parsedMin))
            {
                return false;
            }

            minVer = parsedMin;
        }

        foreach (string versionDir in Directory.EnumerateDirectories(moduleDir))
        {
            string dirName = Path.GetFileName(versionDir);
            if (!TryParsePsVersion(dirName, out PsVersion foundVer))
            {
                continue;
            }

            if (foundVer.IsPrerelease && !includePrerelease && (minVer is null || !minVer.Value.IsPrerelease))
            {
                continue;
            }

            if (minVer is not null && foundVer.CompareTo(minVer.Value) < 0)
            {
                continue;
            }

            string manifestPath = Path.Combine(versionDir, $"{moduleName}.psd1");
            if (PsModuleManifestValidator.IsManifestValidOnDisk(manifestPath, foundVer))
            {
                return true;
            }
        }

        // Accept flat <path>/<name>/<name>.psd1 layout when neither exact version nor minimumVersion requires a version folder
        if (minVer is null)
        {
            string flatManifestPath = Path.Combine(moduleDir, $"{moduleName}.psd1");
            if (PsModuleManifestValidator.IsManifestValidOnDisk(flatManifestPath, expectedDirectoryVersion: null))
            {
                return true;
            }
        }

        return false;
    }

    internal static string? TryResolveLocalRepositoryPath(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return null;
        }

        string trimmed = uri.Trim();
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (trimmed.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? parsed) && parsed.IsFile)
            {
                return parsed.LocalPath;
            }

            return @"\\" + trimmed["file://".Length..].Replace('/', '\\');
        }

        if (trimmed.StartsWith(@"\\", StringComparison.Ordinal) || Path.IsPathRooted(trimmed))
        {
            return trimmed;
        }

        return null;
    }

    internal static bool TryParsePsVersion(string text, out PsVersion version)
    {
        Match m = PsVersionRegex().Match(text.Trim());
        if (!m.Success)
        {
            version = default;
            return false;
        }

        int major = int.Parse(m.Groups["major"].Value, CultureInfo.InvariantCulture);
        int minor = int.Parse(m.Groups["minor"].Value, CultureInfo.InvariantCulture);
        int patch = m.Groups["patch"].Success ? int.Parse(m.Groups["patch"].Value, CultureInfo.InvariantCulture) : 0;
        int revision = m.Groups["rev"].Success ? int.Parse(m.Groups["rev"].Value, CultureInfo.InvariantCulture) : 0;
        string? prerelease = m.Groups["pre"].Success ? m.Groups["pre"].Value : null;
        version = new PsVersion(major, minor, patch, revision, prerelease);
        return true;
    }

    protected override Task<SavePSResourceProperties> GetCoreAsync(
        SavePSResourceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string rootPath = Path.GetFullPath(desired.Path);
        List<string> missing = FindMissingModules(rootPath, desired);

        return Task.FromResult(new SavePSResourceProperties
        {
            Path = desired.Path,
            Names = desired.Names,
            Repository = desired.Repository,
            Version = desired.Version,
            MinimumVersion = desired.MinimumVersion,
            IncludeXml = desired.IncludeXml ?? true,
            Prerelease = desired.Prerelease ?? false,
            TrustRepository = desired.TrustRepository ?? true,
            AcceptLicense = desired.AcceptLicense ?? true,
            SkipDependencyCheck = desired.SkipDependencyCheck ?? false,
            GitHubAuthUser = desired.GitHubAuthUser,
            SkipIfUnauthenticated = desired.SkipIfUnauthenticated ?? false,
            SkipIfUnreachable = desired.SkipIfUnreachable ?? false,
            InSync = missing.Count == 0,
            MissingModules = missing,
        });
    }

    protected override async Task<DscResourceTestResult<SavePSResourceProperties>> TestCoreAsync(
        SavePSResourceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        SavePSResourceProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.InSync == true)
        {
            return new DscResourceTestResult<SavePSResourceProperties>(actual, true, []);
        }

        if (await ShouldSkipMissingModulesAsync(desired, context, cancellationToken).ConfigureAwait(false))
        {
            return new DscResourceTestResult<SavePSResourceProperties>(actual, true, []);
        }

        return new DscResourceTestResult<SavePSResourceProperties>(actual, false, ["inSync"]);
    }

    protected override async Task<DscResourceSetResult<SavePSResourceProperties>> SetCoreAsync(
        SavePSResourceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string rootPath = Path.GetFullPath(desired.Path);
        SavePSResourceProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        List<string> missing = FindMissingModules(rootPath, desired);

        if (missing.Count == 0)
        {
            return new DscResourceSetResult<SavePSResourceProperties>(before, before, []);
        }

        if (await ShouldSkipMissingModulesAsync(desired, context, cancellationToken).ConfigureAwait(false))
        {
            return new DscResourceSetResult<SavePSResourceProperties>(before, before, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            SavePSResourceProperties simulated = before with { InSync = true, MissingModules = [] };
            return new DscResourceSetResult<SavePSResourceProperties>(before, simulated, ["inSync"]);
        }

        string? token = null;
        if (!string.IsNullOrWhiteSpace(desired.GitHubAuthUser))
        {
            token = await TryGetGitHubTokenAsync(desired.GitHubAuthUser, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException(
                    $"Failed to obtain GitHub Packages token via 'gh auth token --hostname github.com --user {desired.GitHubAuthUser}'.");
        }

        string pwsh = PowerShellHostFactory.ResolveWithRefresh(processRunner, "pwsh")
            ?? throw new InvalidOperationException("pwsh (PowerShell 7+) is not installed or not found on PATH.");

        if (!Directory.Exists(rootPath))
        {
            Directory.CreateDirectory(rootPath);
        }

        string? tokenEnvVar = null;
        if (token is not null)
        {
            tokenEnvVar = "SHMUELIE_DSC_PSRES_TOKEN_" + Guid.NewGuid().ToString("N");
            Environment.SetEnvironmentVariable(tokenEnvVar, token);
        }

        try
        {
            string script = BuildSaveScript(rootPath, missing, desired, tokenEnvVar);
            DscToolProcessResult result = await processRunner.RunAsync(
                pwsh,
                ["-NoProfile", "-NonInteractive", "-Command", script],
                timeout: null,
                cancellationToken).ConfigureAwait(false);

            if (!result.Found || result.ExitCode != 0)
            {
                string output = PowerShellHostFactory.CombineOutput(result).Trim();
                if (token is not null && !string.IsNullOrEmpty(token))
                {
                    output = output.Replace(token, "***", StringComparison.Ordinal);
                }

                throw new InvalidOperationException($"Save-PSResource failed (exit {result.ExitCode}): {output}");
            }
        }
        finally
        {
            if (tokenEnvVar is not null)
            {
                Environment.SetEnvironmentVariable(tokenEnvVar, null);
            }
        }

        // Verify saved manifests exist post-install
        List<string> stillMissing = FindMissingModules(rootPath, desired);
        if (stillMissing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Save-PSResource completed, but expected module manifest(s) were not found under '{desired.Path}': {string.Join(", ", stillMissing)}.");
        }

        SavePSResourceProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<SavePSResourceProperties>(before, after, ["inSync"]);
    }

    private async Task<bool> ShouldSkipMissingModulesAsync(
        SavePSResourceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        if (desired.SkipIfUnreachable == true)
        {
            PSResourceRepositoryEntry? repo = repositoryStore.Find(desired.Repository);
            string? localRepoPath = TryResolveLocalRepositoryPath(repo?.Url);
            if (localRepoPath is not null && !Directory.Exists(localRepoPath))
            {
                await context.TraceAsync(
                    DscMessageLevel.Warning,
                    $"Skipping Save-PSResource from repository '{desired.Repository}' because local/UNC path '{localRepoPath}' is unreachable.",
                    cancellationToken).ConfigureAwait(false);
                return true;
            }
        }

        if (desired.SkipIfUnauthenticated == true && !string.IsNullOrWhiteSpace(desired.GitHubAuthUser))
        {
            string? token = await TryGetGitHubTokenAsync(desired.GitHubAuthUser, cancellationToken).ConfigureAwait(false);
            if (token is null)
            {
                await context.TraceAsync(
                    DscMessageLevel.Warning,
                    $"Skipping Save-PSResource from repository '{desired.Repository}' because GitHub auth for user '{desired.GitHubAuthUser}' is unavailable.",
                    cancellationToken).ConfigureAwait(false);
                return true;
            }
        }

        return false;
    }

    private async Task<string?> TryGetGitHubTokenAsync(string user, CancellationToken cancellationToken)
    {
        string? gh = PowerShellHostFactory.ResolveWithRefresh(processRunner, "gh");
        if (gh is null)
        {
            return null;
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            gh,
            ["auth", "token", "--hostname", "github.com", "--user", user],
            TimeSpan.FromSeconds(15),
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            return null;
        }

        string token = DscToolProcessRunner.StripAnsiSequences(result.StandardOutput).Trim();
        return token.Length > 0 ? token : null;
    }

    private static List<string> FindMissingModules(string rootPath, SavePSResourceProperties desired)
    {
        bool prerelease = desired.Prerelease ?? false;
        List<string> missing = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string name in desired.Names)
        {
            if (!seen.Add(name))
            {
                continue;
            }

            if (!IsModuleSatisfiedOnDisk(rootPath, name, desired.MinimumVersion, prerelease, desired.Version))
            {
                missing.Add(name);
            }
        }

        return missing;
    }

    internal static string BuildSaveScript(
        string rootPath,
        IReadOnlyList<string> moduleNames,
        SavePSResourceProperties desired,
        string? tokenEnvVar)
    {
        StringBuilder sb = new();
        sb.Append("$ErrorActionPreference = 'Stop'; ");
        sb.Append("Import-Module Microsoft.PowerShell.PSResourceGet -ErrorAction Stop; ");
        sb.Append("$params = @{ ");
        sb.Append("Name = @(");
        for (int i = 0; i < moduleNames.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.Append(QuotePsString(moduleNames[i]));
        }

        sb.Append("); ");
        sb.Append("Path = ").Append(QuotePsString(rootPath)).Append("; ");
        sb.Append("Repository = ").Append(QuotePsString(desired.Repository)).Append("; ");

        if (!string.IsNullOrWhiteSpace(desired.Version))
        {
            sb.Append("Version = ").Append(QuotePsString(desired.Version.Trim())).Append("; ");
        }
        else if (!string.IsNullOrWhiteSpace(desired.MinimumVersion))
        {
            sb.Append("Version = ").Append(QuotePsString($"[{desired.MinimumVersion}, )")).Append("; ");
        }

        if (desired.IncludeXml ?? true)
        {
            sb.Append("IncludeXml = $true; ");
        }

        if (desired.Prerelease == true)
        {
            sb.Append("Prerelease = $true; ");
        }

        if (desired.TrustRepository ?? true)
        {
            sb.Append("TrustRepository = $true; ");
        }

        if (desired.AcceptLicense ?? true)
        {
            sb.Append("AcceptLicense = $true; ");
        }

        if (desired.SkipDependencyCheck == true)
        {
            sb.Append("SkipDependencyCheck = $true; ");
        }

        if (tokenEnvVar is not null && !string.IsNullOrWhiteSpace(desired.GitHubAuthUser))
        {
            sb.Append("Credential = [System.Management.Automation.PSCredential]::new(")
              .Append(QuotePsString(desired.GitHubAuthUser))
              .Append(", (ConvertTo-SecureString ([Environment]::GetEnvironmentVariable(")
              .Append(QuotePsString(tokenEnvVar))
              .Append(")) -AsPlainText -Force)); ");
        }

        sb.Append("}; Save-PSResource @params");
        return sb.ToString();
    }

    private static string QuotePsString(string value) =>
        "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    private static void ValidateInput(SavePSResourceProperties desired)
    {
        ValidateSingleLine(desired.Path, "path");
        ValidateNonOption(desired.Repository, "repository");

        if (desired.Names is null || desired.Names.Count == 0)
        {
            throw new DscResourceInputException("Parameter 'names' must contain at least one module name.");
        }

        foreach (string name in desired.Names)
        {
            ValidateNonOption(name, "names");
        }

        if (desired.Version is not null && desired.MinimumVersion is not null)
        {
            throw new DscResourceInputException("Parameters 'version' and 'minimumVersion' cannot both be specified.");
        }

        if (desired.Version is not null)
        {
            if (desired.Names.Count > 1)
            {
                throw new DscResourceInputException("Parameter 'version' can only be specified when 'names' contains a single module.");
            }

            if (!TryParsePsVersion(desired.Version, out _))
            {
                throw new DscResourceInputException($"Parameter 'version' value '{desired.Version}' is not a valid version.");
            }
        }

        if (desired.MinimumVersion is not null && !TryParsePsVersion(desired.MinimumVersion, out _))
        {
            throw new DscResourceInputException($"Parameter 'minimumVersion' value '{desired.MinimumVersion}' is not a valid version.");
        }

        if (desired.GitHubAuthUser is not null)
        {
            ValidateNonOption(desired.GitHubAuthUser, "gitHubAuthUser");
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

    private static void ValidateNonOption(string value, string name)
    {
        ValidateSingleLine(value, name);
        if (value.TrimStart().StartsWith('-'))
        {
            throw new DscResourceInputException($"Parameter '{name}' cannot start with '-'.");
        }
    }

    internal readonly record struct PsVersion(int Major, int Minor, int Patch, int Revision, string? Prerelease)
        : IComparable<PsVersion>
    {
        public bool IsPrerelease => !string.IsNullOrEmpty(Prerelease);

        public int CompareTo(PsVersion other)
        {
            int c = Major.CompareTo(other.Major);
            if (c != 0)
            {
                return c;
            }

            c = Minor.CompareTo(other.Minor);
            if (c != 0)
            {
                return c;
            }

            c = Patch.CompareTo(other.Patch);
            if (c != 0)
            {
                return c;
            }

            c = Revision.CompareTo(other.Revision);
            if (c != 0)
            {
                return c;
            }

            if (!IsPrerelease && other.IsPrerelease)
            {
                return 1;
            }

            if (IsPrerelease && !other.IsPrerelease)
            {
                return -1;
            }

            return StringComparer.OrdinalIgnoreCase.Compare(Prerelease, other.Prerelease);
        }
    }

    [GeneratedRegex(@"^(?<major>\d+)\.(?<minor>\d+)(?:\.(?<patch>\d+)(?:\.(?<rev>\d+))?)?(?:-(?<pre>[0-9A-Za-z.-]+))?$")]
    private static partial Regex PsVersionRegex();
}