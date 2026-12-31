using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Chocolatey/ChocoInstaller</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "ChocoInstaller", Description = "Ensures Chocolatey CLI (choco.exe) is installed on Windows.")]
public sealed partial record ChocoInstallerProperties
{
    /// <summary>
    /// Gets the default Chocolatey installation directory (<c>C:\ProgramData\chocolatey</c>).
    /// </summary>
    public const string DefaultInstallDirectory = @"C:\ProgramData\chocolatey";

    /// <summary>
    /// Gets the default Chocolatey installation script URL.
    /// </summary>
    public const string DefaultInstallScriptUrl = "https://community.chocolatey.org/install.ps1";

    /// <summary>
    /// Gets the target Chocolatey installation directory (default <c>C:\ProgramData\chocolatey</c>).
    /// </summary>
    [JsonPropertyName("installDirectory")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    [DefaultValue(@"C:\ProgramData\chocolatey")]
    public string? InstallDirectory { get; init; }

    /// <summary>
    /// Gets an optional exact Chocolatey version to ensure is installed (for example <c>2.4.1</c>).
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets an optional custom installation script URL or local <c>.ps1</c> path (default <c>https://community.chocolatey.org/install.ps1</c>).
    /// </summary>
    [JsonPropertyName("installScriptUrl")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    [DefaultValue("https://community.chocolatey.org/install.ps1")]
    public string? InstallScriptUrl { get; init; }

    /// <summary>
    /// Gets an optional custom Chocolatey package download URL or internal package source (<c>chocolateyDownloadUrl</c>).
    /// </summary>
    [JsonPropertyName("packageSource")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? PackageSource { get; init; }

    /// <summary>
    /// Gets a read-only value indicating whether Chocolatey CLI is installed and satisfies the requested version.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Installed { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the resolved path to <c>choco.exe</c> when installed.
    /// </summary>
    [JsonPropertyName("executablePath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? ExecutablePath { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the installed Chocolatey version returned by <c>choco --version</c>.
    /// </summary>
    [JsonPropertyName("installedVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? InstalledVersion { get; init; }

    /// <inheritdoc/>
    public bool Equals(ChocoInstallerProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(InstallDirectory, other.InstallDirectory)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && StringComparer.Ordinal.Equals(InstallScriptUrl, other.InstallScriptUrl)
            && StringComparer.Ordinal.Equals(PackageSource, other.PackageSource)
            && Installed == other.Installed
            && StringComparer.Ordinal.Equals(ExecutablePath, other.ExecutablePath)
            && StringComparer.Ordinal.Equals(InstalledVersion, other.InstalledVersion);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            InstallDirectory is null ? 0 : StringComparer.Ordinal.GetHashCode(InstallDirectory),
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            InstallScriptUrl is null ? 0 : StringComparer.Ordinal.GetHashCode(InstallScriptUrl),
            PackageSource is null ? 0 : StringComparer.Ordinal.GetHashCode(PackageSource),
            Installed,
            ExecutablePath is null ? 0 : StringComparer.Ordinal.GetHashCode(ExecutablePath),
            InstalledVersion is null ? 0 : StringComparer.Ordinal.GetHashCode(InstalledVersion));
    }
}