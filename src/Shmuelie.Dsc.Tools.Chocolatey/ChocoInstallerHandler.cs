using System.Text;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;

namespace Shmuelie.Dsc.Tools.Chocolatey;

internal sealed class ChocoInstallerHandler(
    IChocolateyPlatform platform,
    IDscToolProcessRunner processRunner,
    HttpClient? httpClient = null)
    : DscSchemaResourceHandlerBase<ChocoInstallerProperties>(
        ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoInstallerProperties)
{
    private const string ChocolateyInstallEnvVar = "ChocolateyInstall";
    private const string ChocolateyVersionEnvVar = "chocolateyVersion";
    private const string ChocolateyDownloadUrlEnvVar = "chocolateyDownloadUrl";

    private static readonly Lazy<HttpClient> SharedHttpClient = new(() =>
    {
        HttpClient client = new() { Timeout = TimeSpan.FromMinutes(2) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Shmuelie.Dsc.Tools.Chocolatey/1.0");
        return client;
    });

    public override string ResourceType => ChocoInstallerResource.ResourceType;

    public override string CommandName => "choco-installer";

    public override string Description => "Ensures Chocolatey CLI (choco.exe) is installed on Windows without PowerShell startup overhead during get/test.";

    public override IReadOnlyList<string> Tags => ["Windows", "Chocolatey", "Choco", "Bootstrap"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    internal static string? ParseChocoVersion(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(output);
        foreach (string rawLine in clean.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            // Ignore informational banner lines such as "Chocolatey v2.4.1" -> extract token if present
            if (line.StartsWith("Chocolatey v", StringComparison.OrdinalIgnoreCase))
            {
                string remainder = line["Chocolatey v".Length..].Trim();
                int space = remainder.IndexOf(' ');
                return space > 0 ? remainder[..space] : remainder;
            }

            return line;
        }

        return null;
    }

    internal static bool IsDefaultInstallDirectory(string installDirectory)
    {
        string normalized = NormalizeDirectory(installDirectory);
        string defaultNormalized = NormalizeDirectory(ChocoInstallerProperties.DefaultInstallDirectory);
        return string.Equals(normalized, defaultNormalized, StringComparison.OrdinalIgnoreCase);
    }

    protected override async Task<ChocoInstallerProperties> GetCoreAsync(
        ChocoInstallerProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ChocolateyHostFactory.EnsureWindows(platform, ResourceType);
        ValidatedInput input = ValidateInput(desired);

        string? chocoExe = ResolveChocoExecutable(input);
        if (chocoExe is null)
        {
            return CreateState(desired, input, installed: false, executablePath: null, installedVersion: null);
        }

        string? installedVersion = await QueryChocoVersionAsync(chocoExe, cancellationToken).ConfigureAwait(false);
        bool versionMatches = input.Version is null
            || (installedVersion is not null
                && string.Equals(installedVersion, input.Version, StringComparison.OrdinalIgnoreCase));

        return CreateState(desired, input, installed: versionMatches, executablePath: chocoExe, installedVersion: installedVersion);
    }

    protected override async Task<DscResourceTestResult<ChocoInstallerProperties>> TestCoreAsync(
        ChocoInstallerProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ChocoInstallerProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.Installed == true;
        List<string> differing = [];
        if (!inDesiredState)
        {
            differing.Add("installed");
            if (desired.Version is not null && actual.ExecutablePath is not null)
            {
                differing.Add("installedVersion");
            }
        }

        return new DscResourceTestResult<ChocoInstallerProperties>(actual, inDesiredState, differing);
    }

    protected override async Task<DscResourceSetResult<ChocoInstallerProperties>> SetCoreAsync(
        ChocoInstallerProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ChocolateyHostFactory.EnsureWindows(platform, ResourceType);
        ValidatedInput input = ValidateInput(desired);

        ChocoInstallerProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (before.Installed == true)
        {
            return new DscResourceSetResult<ChocoInstallerProperties>(before, before, []);
        }

        List<string> changed = ["installed"];
        if (input.Version is not null)
        {
            changed.Add("installedVersion");
        }

        string expectedChocoExe = Path.Combine(input.InstallDirectory, "bin", "choco.exe");
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            bool persistMachine = !IsDefaultInstallDirectory(input.InstallDirectory);
            await context.TraceAsync(
                DscMessageLevel.Information,
                $"WhatIf: would install Chocolatey to '{input.InstallDirectory}' using '{input.InstallScriptUrl}' (persistMachineChocolateyInstall={persistMachine}).",
                cancellationToken).ConfigureAwait(false);

            ChocoInstallerProperties simulatedAfter = CreateState(
                desired,
                input,
                installed: true,
                executablePath: expectedChocoExe,
                installedVersion: input.Version ?? before.InstalledVersion);

            return new DscResourceSetResult<ChocoInstallerProperties>(before, simulatedAfter, changed);
        }

        await InstallChocolateyAsync(input, context, cancellationToken).ConfigureAwait(false);

        processRunner.RefreshProcessPath();
        ChocoInstallerProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (after.Installed != true || string.IsNullOrWhiteSpace(after.ExecutablePath))
        {
            throw new InvalidOperationException(
                input.Version is not null
                    ? $"Chocolatey installation completed, but expected version '{input.Version}' at '{expectedChocoExe}' was not verified (detected: '{after.InstalledVersion ?? "none"}')."
                    : $"Chocolatey installation completed, but '{expectedChocoExe}' was not found.");
        }

        return new DscResourceSetResult<ChocoInstallerProperties>(before, after, changed);
    }

    private async Task InstallChocolateyAsync(
        ValidatedInput input,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        // Always set ChocolateyInstall in the current process environment before invoking the installer.
        platform.SetEnvironmentVariable(ChocolateyInstallEnvVar, input.InstallDirectory, EnvironmentVariableTarget.Process);

        // Persist ChocolateyInstall at Machine scope whenever installDirectory differs from C:\ProgramData\chocolatey.
        if (!IsDefaultInstallDirectory(input.InstallDirectory))
        {
            await context.TraceAsync(
                DscMessageLevel.Information,
                $"Persisting Machine-scope '{ChocolateyInstallEnvVar}={input.InstallDirectory}'.",
                cancellationToken).ConfigureAwait(false);
            platform.SetEnvironmentVariable(ChocolateyInstallEnvVar, input.InstallDirectory, EnvironmentVariableTarget.Machine);
        }

        string? previousVersionEnv = platform.GetEnvironmentVariable(ChocolateyVersionEnvVar, EnvironmentVariableTarget.Process);
        string? previousDownloadUrlEnv = platform.GetEnvironmentVariable(ChocolateyDownloadUrlEnvVar, EnvironmentVariableTarget.Process);

        string? tempScriptPath = null;
        try
        {
            if (input.Version is not null)
            {
                platform.SetEnvironmentVariable(ChocolateyVersionEnvVar, input.Version, EnvironmentVariableTarget.Process);
            }

            if (input.PackageSource is not null)
            {
                platform.SetEnvironmentVariable(ChocolateyDownloadUrlEnvVar, input.PackageSource, EnvironmentVariableTarget.Process);
            }

            string scriptPath;
            if (Uri.TryCreate(input.InstallScriptUrl, UriKind.Absolute, out Uri? uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            {
                HttpClient client = httpClient ?? SharedHttpClient.Value;
                using HttpResponseMessage response = await client.GetAsync(uri, cancellationToken).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                string scriptText = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

                tempScriptPath = Path.Combine(Path.GetTempPath(), $"shmuelie-choco-install-{Guid.NewGuid():N}.ps1");
                await File.WriteAllTextAsync(tempScriptPath, scriptText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken).ConfigureAwait(false);
                scriptPath = tempScriptPath;
            }
            else
            {
                string resolvedLocal = Path.GetFullPath(input.InstallScriptUrl);
                if (!platform.FileExists(resolvedLocal))
                {
                    throw new FileNotFoundException(
                        $"Chocolatey installation script '{input.InstallScriptUrl}' does not exist.",
                        resolvedLocal);
                }

                scriptPath = resolvedLocal;
            }

            string shell = processRunner.ResolveExecutable("powershell.exe")
                ?? processRunner.ResolveExecutable("powershell")
                ?? processRunner.ResolveExecutable("pwsh.exe")
                ?? processRunner.ResolveExecutable("pwsh")
                ?? throw new InvalidOperationException("Neither powershell.exe nor pwsh was found on PATH to run the Chocolatey install script.");

            DscToolProcessResult result = await processRunner.RunAsync(
                shell,
                ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", scriptPath],
                TimeSpan.FromMinutes(10),
                cancellationToken).ConfigureAwait(false);

            if (!result.Found || result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"Chocolatey install script failed (exit {result.ExitCode}): {ChocolateyHostFactory.CombineOutput(result).Trim()}");
            }
        }
        finally
        {
            if (input.Version is not null)
            {
                platform.SetEnvironmentVariable(ChocolateyVersionEnvVar, previousVersionEnv, EnvironmentVariableTarget.Process);
            }

            if (input.PackageSource is not null)
            {
                platform.SetEnvironmentVariable(ChocolateyDownloadUrlEnvVar, previousDownloadUrlEnv, EnvironmentVariableTarget.Process);
            }

            if (tempScriptPath is not null && File.Exists(tempScriptPath))
            {
                try
                {
                    File.Delete(tempScriptPath);
                }
                catch
                {
                    // Best-effort temp cleanup.
                }
            }
        }
    }

    private string? ResolveChocoExecutable(ValidatedInput input)
    {
        string targetCandidate = Path.Combine(input.InstallDirectory, "bin", "choco.exe");
        if (platform.FileExists(targetCandidate))
        {
            return targetCandidate;
        }

        // When the caller explicitly requested a custom install directory, do not satisfy it with another location.
        if (input.ExplicitInstallDirectory)
        {
            return null;
        }

        string? envInstall = platform.GetEnvironmentVariable(ChocolateyInstallEnvVar, EnvironmentVariableTarget.Process)
            ?? platform.GetEnvironmentVariable(ChocolateyInstallEnvVar, EnvironmentVariableTarget.Machine);
        if (!string.IsNullOrWhiteSpace(envInstall))
        {
            string envCandidate = Path.Combine(envInstall.Trim(), "bin", "choco.exe");
            if (platform.FileExists(envCandidate))
            {
                return envCandidate;
            }
        }

        string? fromPath = processRunner.ResolveExecutable("choco.exe")
            ?? processRunner.ResolveExecutable("choco");
        if (!string.IsNullOrWhiteSpace(fromPath) && platform.FileExists(fromPath))
        {
            return fromPath;
        }

        return null;
    }

    private async Task<string?> QueryChocoVersionAsync(string chocoExe, CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(
            chocoExe,
            ["--version"],
            TimeSpan.FromSeconds(30),
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            return null;
        }

        return ParseChocoVersion(result.StandardOutput);
    }

    private static ChocoInstallerProperties CreateState(
        ChocoInstallerProperties desired,
        ValidatedInput input,
        bool installed,
        string? executablePath,
        string? installedVersion) =>
        new()
        {
            InstallDirectory = input.InstallDirectory,
            Version = desired.Version,
            InstallScriptUrl = desired.InstallScriptUrl,
            PackageSource = desired.PackageSource,
            Installed = installed,
            ExecutablePath = executablePath,
            InstalledVersion = installedVersion,
        };

    private static ValidatedInput ValidateInput(ChocoInstallerProperties desired)
    {
        bool explicitInstallDir = desired.InstallDirectory is not null;
        string installDir = desired.InstallDirectory ?? ChocoInstallerProperties.DefaultInstallDirectory;
        ValidateSingleLine(installDir, "installDirectory");
        installDir = NormalizeDirectory(installDir);

        string? version = null;
        if (desired.Version is not null)
        {
            ValidateSingleLine(desired.Version, "version");
            version = desired.Version.Trim();
            if (version.StartsWith('-'))
            {
                throw new DscResourceInputException("Parameter 'version' cannot start with '-'.");
            }
        }

        string scriptUrl = desired.InstallScriptUrl ?? ChocoInstallerProperties.DefaultInstallScriptUrl;
        ValidateSingleLine(scriptUrl, "installScriptUrl");
        scriptUrl = scriptUrl.Trim();

        string? packageSource = null;
        if (desired.PackageSource is not null)
        {
            ValidateSingleLine(desired.PackageSource, "packageSource");
            packageSource = desired.PackageSource.Trim();
        }

        return new ValidatedInput(installDir, explicitInstallDir, version, scriptUrl, packageSource);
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

    private static string NormalizeDirectory(string path)
    {
        string trimmed = path.Trim().Replace('/', '\\');
        while (trimmed.Length > 3 && trimmed.EndsWith('\\'))
        {
            trimmed = trimmed[..^1];
        }

        return trimmed;
    }

    private sealed record ValidatedInput(
        string InstallDirectory,
        bool ExplicitInstallDirectory,
        string? Version,
        string InstallScriptUrl,
        string? PackageSource);
}