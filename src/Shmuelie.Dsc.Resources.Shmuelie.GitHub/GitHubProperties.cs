using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.GitHub;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.GitHub/GitHubCliConfig</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "GitHubCliConfig")]
public sealed partial record GitHubCliConfigProperties
{
    /// <summary>
    /// Gets the GitHub CLI configuration key (for example <c>git_protocol</c>, <c>editor</c>, or <c>prompt</c>).
    /// </summary>
    [JsonPropertyName("key")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Key { get; init; }

    /// <summary>
    /// Gets the desired or observed configuration value, if set.
    /// </summary>
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Value { get; init; }

    /// <summary>
    /// Gets an optional GitHub hostname passed to <c>gh config --host</c> for per-host settings.
    /// </summary>
    [JsonPropertyName("host")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Host { get; init; }

    /// <summary>
    /// Gets a value indicating whether the configuration setting should be present (<see langword="true"/>, default) or cleared (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(GitHubCliConfigProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Key, other.Key)
            && StringComparer.Ordinal.Equals(Value, other.Value)
            && StringComparer.Ordinal.Equals(Host, other.Host)
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Key is null ? 0 : StringComparer.Ordinal.GetHashCode(Key),
            Value is null ? 0 : StringComparer.Ordinal.GetHashCode(Value),
            Host is null ? 0 : StringComparer.Ordinal.GetHashCode(Host),
            Exist);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.GitHub/GitHubCliExtension</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "GitHubCliExtension")]
public sealed partial record GitHubCliExtensionProperties
{
    /// <summary>
    /// Gets the extension repository in <c>OWNER/REPO</c> format or as a full repository URL.
    /// </summary>
    [JsonPropertyName("repository")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Repository { get; init; }

    /// <summary>
    /// Gets an optional short extension command name (without the <c>gh-</c> prefix) used for matching and removal.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Name { get; init; }

    /// <summary>
    /// Gets an optional release tag or commit ref passed to <c>gh extension install --pin</c>.
    /// </summary>
    [JsonPropertyName("pin")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Pin { get; init; }

    /// <summary>
    /// Gets a value indicating whether the extension should be installed (<see langword="true"/>, default) or removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the currently installed extension version or commit ref.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? Version { get; init; }

    /// <inheritdoc/>
    public bool Equals(GitHubCliExtensionProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Repository, other.Repository)
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Pin, other.Pin)
            && Exist == other.Exist
            && StringComparer.Ordinal.Equals(Version, other.Version);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Repository is null ? 0 : StringComparer.Ordinal.GetHashCode(Repository),
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Pin is null ? 0 : StringComparer.Ordinal.GetHashCode(Pin),
            Exist,
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version));
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.GitHub/GitHubCliAlias</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "GitHubCliAlias")]
public sealed partial record GitHubCliAliasProperties
{
    /// <summary>
    /// Gets the GitHub CLI alias name (for example <c>co</c> or <c>issue mine</c>).
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the command expansion string for the alias.
    /// </summary>
    [JsonPropertyName("expansion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Expansion { get; init; }

    /// <summary>
    /// Gets a value indicating whether the alias is a shell alias (<c>gh alias set --shell</c>).
    /// </summary>
    [JsonPropertyName("shell")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? Shell { get; init; }

    /// <summary>
    /// Gets a value indicating whether the alias should exist (<see langword="true"/>, default) or be deleted (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(GitHubCliAliasProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Expansion, other.Expansion)
            && Shell == other.Shell
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Expansion is null ? 0 : StringComparer.Ordinal.GetHashCode(Expansion),
            Shell,
            Exist);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.GitHub/GitHubCliGitCredential</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "GitHubCliGitCredential")]
public sealed partial record GitHubCliGitCredentialProperties
{
    /// <summary>
    /// Gets the target GitHub hostname whose Git credential helper is managed (defaults to <c>github.com</c>).
    /// </summary>
    [JsonPropertyName("hostname")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Hostname { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>gh auth setup-git --force</c> should be used when configuring the host.
    /// </summary>
    [JsonPropertyName("force")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? Force { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>gh auth git-credential</c> should be configured for the host (<see langword="true"/>, default) or removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(GitHubCliGitCredentialProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Hostname, other.Hostname)
            && Force == other.Force
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Hostname is null ? 0 : StringComparer.Ordinal.GetHashCode(Hostname),
            Force,
            Exist);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.GitHub/GitHubReleaseAsset</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "GitHubReleaseAsset", Description = "Downloads and optionally extracts a SHA-256 verified GitHub Release asset.")]
public sealed partial record GitHubReleaseAssetProperties
{
    /// <summary>
    /// Gets the GitHub repository in <c>owner/repo</c> form.
    /// </summary>
    [JsonPropertyName("repository")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Repository { get; init; }

    /// <summary>
    /// Gets the exact asset filename, glob pattern, or regex pattern (<c>regex:...</c>) supporting <c>{os}</c> and <c>{arch}</c> tokens.
    /// </summary>
    [JsonPropertyName("assetPattern")]
    [DscSchemaProperty(MinLength = 1)]
    public required string AssetPattern { get; init; }

    /// <summary>
    /// Gets the destination file path (for raw downloads) or extraction directory (when <see cref="Extract"/> is <see langword="true"/>).
    /// </summary>
    [JsonPropertyName("destination")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Destination { get; init; }

    /// <summary>
    /// Gets the target release tag (for example <c>v1.4.1</c>) or <c>latest</c> (default).
    /// </summary>
    [JsonPropertyName("tag")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    [DefaultValue("latest")]
    public string? Tag { get; init; }

    /// <summary>
    /// Gets an optional minimum acceptable version when checking an existing installation.
    /// </summary>
    [JsonPropertyName("minimumVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? MinimumVersion { get; init; }

    /// <summary>
    /// Gets an optional checksum file asset name in the same release (for example <c>SHA256SUMS.txt</c>) used to verify SHA-256 before installing.
    /// </summary>
    [JsonPropertyName("checksumAsset")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? ChecksumAsset { get; init; }

    /// <summary>
    /// Gets an optional explicit expected SHA-256 hex digest for the selected asset.
    /// </summary>
    [JsonPropertyName("sha256")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 64)]
    public string? Sha256 { get; init; }

    /// <summary>
    /// Gets a value indicating whether to extract <c>.zip</c> or <c>.tar.gz</c> archives into <see cref="Destination"/>.
    /// </summary>
    [JsonPropertyName("extract")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? Extract { get; init; }

    /// <summary>
    /// Gets an optional command and arguments (for example <c>["tool.exe", "--version"]</c>) used to inspect the installed version.
    /// </summary>
    [JsonPropertyName("versionCommand")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinItems = 1)]
    public IReadOnlyList<string>? VersionCommand { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the currently installed release version or tag marker.
    /// </summary>
    [JsonPropertyName("installedVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? InstalledVersion { get; init; }

    /// <inheritdoc/>
    public bool Equals(GitHubReleaseAssetProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Repository, other.Repository)
            && StringComparer.Ordinal.Equals(AssetPattern, other.AssetPattern)
            && StringComparer.Ordinal.Equals(Destination, other.Destination)
            && StringComparer.Ordinal.Equals(Tag, other.Tag)
            && StringComparer.Ordinal.Equals(MinimumVersion, other.MinimumVersion)
            && StringComparer.Ordinal.Equals(ChecksumAsset, other.ChecksumAsset)
            && StringComparer.Ordinal.Equals(Sha256, other.Sha256)
            && Extract == other.Extract
            && ListsEqual(VersionCommand, other.VersionCommand)
            && StringComparer.Ordinal.Equals(InstalledVersion, other.InstalledVersion);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Repository, StringComparer.Ordinal);
        hash.Add(AssetPattern, StringComparer.Ordinal);
        hash.Add(Destination, StringComparer.Ordinal);
        hash.Add(Tag, StringComparer.Ordinal);
        hash.Add(MinimumVersion, StringComparer.Ordinal);
        hash.Add(ChecksumAsset, StringComparer.Ordinal);
        hash.Add(Sha256, StringComparer.Ordinal);
        hash.Add(Extract);
        if (VersionCommand is not null)
        {
            hash.Add(VersionCommand.Count);
            foreach (string arg in VersionCommand)
            {
                hash.Add(arg, StringComparer.Ordinal);
            }
        }

        hash.Add(InstalledVersion, StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    private static bool ListsEqual(IReadOnlyList<string>? left, IReadOnlyList<string>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!StringComparer.Ordinal.Equals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }
}
