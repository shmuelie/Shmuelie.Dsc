using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.DevTools;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/CopilotPlugin</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "CopilotPlugin")]
public sealed partial record CopilotPluginProperties
{
    /// <summary>
    /// Gets the plugin source (<c>owner/repo</c>, <c>plugin@marketplace</c>, <c>market:plugin@marketplace</c>, or URL).
    /// </summary>
    [JsonPropertyName("source")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Source { get; init; }

    /// <summary>
    /// Gets an optional explicit plugin name used for presence matching.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the plugin is currently installed.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Installed { get; init; }

    /// <inheritdoc/>
    public bool Equals(CopilotPluginProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Source, other.Source)
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && Installed == other.Installed;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Source is null ? 0 : StringComparer.Ordinal.GetHashCode(Source),
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Installed);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/CopilotMarketplace</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "CopilotMarketplace")]
public sealed partial record CopilotMarketplaceProperties
{
    /// <summary>
    /// Gets the marketplace name declared in its <c>marketplace.json</c>.
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the marketplace source (<c>owner/repo</c>, URL, or local path).
    /// </summary>
    [JsonPropertyName("repository")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Repository { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the marketplace is registered.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Installed { get; init; }

    /// <inheritdoc/>
    public bool Equals(CopilotMarketplaceProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Repository, other.Repository)
            && Installed == other.Installed;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Repository is null ? 0 : StringComparer.Ordinal.GetHashCode(Repository),
            Installed);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/UvTool</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "UvTool")]
public sealed partial record UvToolProperties
{
    /// <summary>
    /// Gets the Python CLI tool package name managed via <c>uv tool install</c>.
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the tool is currently installed.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Installed { get; init; }

    /// <inheritdoc/>
    public bool Equals(UvToolProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && Installed == other.Installed;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Installed);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/NuGetSource</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "NuGetSource")]
public sealed partial record NuGetSourceProperties
{
    /// <summary>
    /// Gets the NuGet package source name.
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the package source URL or path (required when adding a missing source).
    /// </summary>
    [JsonPropertyName("source")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Source { get; init; }

    /// <summary>
    /// Gets an optional regular expression matched against registered source URLs.
    /// </summary>
    [JsonPropertyName("urlPattern")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UrlPattern { get; init; }

    /// <summary>
    /// Gets a value indicating whether the source should be enabled (<see langword="true"/>, default) or disabled (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("enabled")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Enabled { get; init; }

    /// <inheritdoc/>
    public bool Equals(NuGetSourceProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Source, other.Source)
            && StringComparer.Ordinal.Equals(UrlPattern, other.UrlPattern)
            && Enabled == other.Enabled;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Source is null ? 0 : StringComparer.Ordinal.GetHashCode(Source),
            UrlPattern is null ? 0 : StringComparer.Ordinal.GetHashCode(UrlPattern),
            Enabled);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/PythonRuntime</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "PythonRuntime")]
public sealed partial record PythonRuntimeProperties
{
    /// <summary>
    /// Gets the target Python <c>major.minor</c> version tag (for example, <c>3.14</c>).
    /// </summary>
    [JsonPropertyName("version")]
    [DscSchemaProperty(Pattern = @"^\d+\.\d+$")]
    public required string Version { get; init; }

    /// <summary>
    /// Gets the read-only resolved path to the managed Python executable (empty when absent).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? Executable { get; init; }

    /// <inheritdoc/>
    public bool Equals(PythonRuntimeProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && StringComparer.Ordinal.Equals(Executable, other.Executable);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            Executable is null ? 0 : StringComparer.Ordinal.GetHashCode(Executable));
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/ClaudeMcpServers</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "ClaudeMcpServers")]
public sealed partial record ClaudeMcpServersProperties
{
    /// <summary>
    /// Gets the path to the shared MCP servers JSON file containing a top-level <c>servers</c> object.
    /// </summary>
    [JsonPropertyName("sourceFile")]
    [DscSchemaProperty(MinLength = 1)]
    public required string SourceFile { get; init; }

    /// <summary>
    /// Gets an optional path override for Claude Code's user configuration file (defaults to <c>~/.claude.json</c>).
    /// </summary>
    [JsonPropertyName("claudeConfigPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ClaudeConfigPath { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether all desired MCP servers are registered with matching normalized configuration.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <inheritdoc/>
    public bool Equals(ClaudeMcpServersProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(SourceFile, other.SourceFile)
            && StringComparer.Ordinal.Equals(ClaudeConfigPath, other.ClaudeConfigPath)
            && InSync == other.InSync;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            SourceFile is null ? 0 : StringComparer.Ordinal.GetHashCode(SourceFile),
            ClaudeConfigPath is null ? 0 : StringComparer.Ordinal.GetHashCode(ClaudeConfigPath),
            InSync);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/VsCodeUserProfile</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "VsCodeUserProfile")]
public sealed partial record VsCodeUserProfileProperties
{
    /// <summary>
    /// Gets the display name of the VS Code user data profile.
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the directory containing <c>settings.json</c>, <c>keybindings.json</c>, and <c>extensions.json</c>.
    /// </summary>
    [JsonPropertyName("sourceDir")]
    [DscSchemaProperty(MinLength = 1)]
    public required string SourceDir { get; init; }

    /// <summary>
    /// Gets an optional override for the VS Code User data directory.
    /// </summary>
    [JsonPropertyName("userDataDir")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UserDataDir { get; init; }

    /// <summary>
    /// Gets an optional profile folder name under <c>&lt;userDataDir&gt;/profiles/</c>.
    /// </summary>
    [JsonPropertyName("location")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Location { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the profile entry, subdirectories, and symlinks are in sync.
    /// </summary>
    [JsonPropertyName("configured")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Configured { get; init; }

    /// <inheritdoc/>
    public bool Equals(VsCodeUserProfileProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(SourceDir, other.SourceDir)
            && StringComparer.Ordinal.Equals(UserDataDir, other.UserDataDir)
            && StringComparer.Ordinal.Equals(Location, other.Location)
            && Configured == other.Configured;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            SourceDir is null ? 0 : StringComparer.Ordinal.GetHashCode(SourceDir),
            UserDataDir is null ? 0 : StringComparer.Ordinal.GetHashCode(UserDataDir),
            Location is null ? 0 : StringComparer.Ordinal.GetHashCode(Location),
            Configured);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/EdgeLocalStateFlags</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "EdgeLocalStateFlags")]
public sealed partial record EdgeLocalStateFlagsProperties
{
    /// <summary>
    /// Gets the path to Microsoft Edge's <c>Local State</c> JSON file.
    /// </summary>
    [JsonPropertyName("localStatePath")]
    [DscSchemaProperty(MinLength = 1)]
    public required string LocalStatePath { get; init; }

    /// <summary>
    /// Gets the path to a JSON file containing an array of expected experiment flag strings.
    /// </summary>
    [JsonPropertyName("flagsFile")]
    [DscSchemaProperty(MinLength = 1)]
    public required string FlagsFile { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether <c>browser.enabled_labs_experiments</c> matches the expected flag set.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <inheritdoc/>
    public bool Equals(EdgeLocalStateFlagsProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(LocalStatePath, other.LocalStatePath)
            && StringComparer.Ordinal.Equals(FlagsFile, other.FlagsFile)
            && InSync == other.InSync;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            LocalStatePath is null ? 0 : StringComparer.Ordinal.GetHashCode(LocalStatePath),
            FlagsFile is null ? 0 : StringComparer.Ordinal.GetHashCode(FlagsFile),
            InSync);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/NpmUserConfig</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "NpmUserConfig")]
public sealed partial record NpmUserConfigProperties
{
    /// <summary>
    /// Gets the path to the target <c>.npmrc</c> file.
    /// </summary>
    [JsonPropertyName("path")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Path { get; init; }

    /// <summary>
    /// Gets the default npm registry URL (written as <c>registry=&lt;registry&gt;</c>).
    /// </summary>
    [JsonPropertyName("registry")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Registry { get; init; }

    /// <summary>
    /// Gets optional additional required <c>.npmrc</c> lines (such as scoped registries or token references).
    /// </summary>
    [JsonPropertyName("authLines")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? AuthLines { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether <c>.npmrc</c> contains the desired registry and all required auth lines.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <inheritdoc/>
    public bool Equals(NpmUserConfigProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Path, other.Path)
            && StringComparer.Ordinal.Equals(Registry, other.Registry)
            && InSync == other.InSync
            && ListsEqual(AuthLines, other.AuthLines);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Path, StringComparer.Ordinal);
        hash.Add(Registry, StringComparer.Ordinal);
        hash.Add(InSync);
        if (AuthLines is not null)
        {
            hash.Add(AuthLines.Count);
            foreach (string line in AuthLines)
            {
                hash.Add(line, StringComparer.Ordinal);
            }
        }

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

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/GitHubCliConfig</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/GitHubCliExtension</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/GitHubCliAlias</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/GitHubCliGitCredential</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/NpmPackage</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "NpmPackage", Description = "Manages a globally installed npm package.")]
public sealed partial record NpmPackageProperties
{
    /// <summary>
    /// Gets the npm package name (supports scoped names such as <c>@scope/pkg</c>).
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets an optional desired exact version or semver range. When omitted, any installed version satisfies presence.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets an optional registry URL override passed to <c>npm install --registry</c>.
    /// </summary>
    [JsonPropertyName("registry")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Registry { get; init; }

    /// <summary>
    /// Gets a value indicating whether the global package should be installed (<see langword="true"/>, default) or uninstalled (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the currently installed package version when present.
    /// </summary>
    [JsonPropertyName("installedVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? InstalledVersion { get; init; }

    /// <inheritdoc/>
    public bool Equals(NpmPackageProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && StringComparer.Ordinal.Equals(Registry, other.Registry)
            && Exist == other.Exist
            && StringComparer.Ordinal.Equals(InstalledVersion, other.InstalledVersion);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            Registry is null ? 0 : StringComparer.Ordinal.GetHashCode(Registry),
            Exist,
            InstalledVersion is null ? 0 : StringComparer.Ordinal.GetHashCode(InstalledVersion));
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/PipPackage</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "PipPackage", Description = "Manages a Python package installed via pip.")]
public sealed partial record PipPackageProperties
{
    /// <summary>
    /// Gets the Python distribution package name (matched using PEP 503 normalization).
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets an optional desired exact package version (for example <c>1.2.3</c>). When omitted, any installed version satisfies presence.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets an optional PyPI index URL passed via <c>--index-url</c>.
    /// </summary>
    [JsonPropertyName("indexUrl")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? IndexUrl { get; init; }

    /// <summary>
    /// Gets an optional explicit Python executable path (defaults to resolving <c>python</c>, <c>python3</c>, or <c>py</c> on <c>PATH</c>).
    /// </summary>
    [JsonPropertyName("pythonExecutable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? PythonExecutable { get; init; }

    /// <summary>
    /// Gets a value indicating whether the package should be installed (<see langword="true"/>, default) or uninstalled (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the currently installed package version when present.
    /// </summary>
    [JsonPropertyName("installedVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? InstalledVersion { get; init; }

    /// <inheritdoc/>
    public bool Equals(PipPackageProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && StringComparer.Ordinal.Equals(IndexUrl, other.IndexUrl)
            && StringComparer.Ordinal.Equals(PythonExecutable, other.PythonExecutable)
            && Exist == other.Exist
            && StringComparer.Ordinal.Equals(InstalledVersion, other.InstalledVersion);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            IndexUrl is null ? 0 : StringComparer.Ordinal.GetHashCode(IndexUrl),
            PythonExecutable is null ? 0 : StringComparer.Ordinal.GetHashCode(PythonExecutable),
            Exist,
            InstalledVersion is null ? 0 : StringComparer.Ordinal.GetHashCode(InstalledVersion));
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/CopilotConfig</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "CopilotConfig", Description = "Manages a GitHub Copilot CLI configuration setting.")]
public sealed partial record CopilotConfigProperties
{
    /// <summary>
    /// Gets the dot-notation Copilot CLI setting key (for example <c>dynamicRetrieval.skills</c>, <c>theme</c>, or <c>footer.showQuota</c>).
    /// </summary>
    [JsonPropertyName("key")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Key { get; init; }

    /// <summary>
    /// Gets the desired or observed setting value, if set.
    /// </summary>
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Value { get; init; }

    /// <summary>
    /// Gets a value indicating whether the setting should be configured (<see langword="true"/>, default) or removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(CopilotConfigProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Key, other.Key)
            && StringComparer.Ordinal.Equals(Value, other.Value)
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Key is null ? 0 : StringComparer.Ordinal.GetHashCode(Key),
            Value is null ? 0 : StringComparer.Ordinal.GetHashCode(Value),
            Exist);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/GitHubReleaseAsset</c> resource instance.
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

/// <summary>
/// Represents a single Python package entry inside <see cref="PipPackageListProperties"/>.
/// </summary>
public sealed record PipPackageListEntry
{
    /// <summary>
    /// Gets the Python distribution package name (matched using PEP 503 normalization).
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets an optional desired exact version (for example <c>2.32.0</c>). When omitted, any installed version satisfies presence.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets a value indicating whether the package should be installed (<see langword="true"/>, default) or uninstalled (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(PipPackageListEntry? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            Exist);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/PipPackageList</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "PipPackageList", Description = "Manages multiple Python packages in a single batched pip list/install pass.")]
public sealed partial record PipPackageListProperties
{
    /// <summary>
    /// Gets the ordered list of Python packages to reconcile in a single batch.
    /// </summary>
    [JsonPropertyName("packages")]
    [DscSchemaProperty(MinItems = 1)]
    public required IReadOnlyList<PipPackageListEntry> Packages { get; init; }

    /// <summary>
    /// Gets an optional PyPI index URL passed via <c>--index-url</c>.
    /// </summary>
    [JsonPropertyName("indexUrl")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? IndexUrl { get; init; }

    /// <summary>
    /// Gets an optional explicit Python executable path (defaults to resolving <c>python</c>, <c>python3</c>, or <c>py</c> on <c>PATH</c>).
    /// </summary>
    [JsonPropertyName("pythonExecutable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? PythonExecutable { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether all declared packages are currently compliant.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <summary>
    /// Gets an ordered read-only list of package names that are missing or out of compliance.
    /// </summary>
    [JsonPropertyName("missingPackages")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? MissingPackages { get; init; }

    /// <inheritdoc/>
    public bool Equals(PipPackageListProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && EntryListsEqual(Packages, other.Packages)
            && StringComparer.Ordinal.Equals(IndexUrl, other.IndexUrl)
            && StringComparer.Ordinal.Equals(PythonExecutable, other.PythonExecutable)
            && InSync == other.InSync
            && StringListsEqual(MissingPackages, other.MissingPackages);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        if (Packages is not null)
        {
            hash.Add(Packages.Count);
            foreach (PipPackageListEntry pkg in Packages)
            {
                hash.Add(pkg);
            }
        }

        hash.Add(IndexUrl, StringComparer.Ordinal);
        hash.Add(PythonExecutable, StringComparer.Ordinal);
        hash.Add(InSync);
        if (MissingPackages is not null)
        {
            hash.Add(MissingPackages.Count);
            foreach (string name in MissingPackages)
            {
                hash.Add(name, StringComparer.Ordinal);
            }
        }

        return hash.ToHashCode();
    }

    private static bool EntryListsEqual(IReadOnlyList<PipPackageListEntry>? left, IReadOnlyList<PipPackageListEntry>? right)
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
            if (!EqualityComparer<PipPackageListEntry>.Default.Equals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool StringListsEqual(IReadOnlyList<string>? left, IReadOnlyList<string>? right)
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

/// <summary>
/// Represents a single <c>uv</c> tool entry inside <see cref="UvToolListProperties"/>.
/// </summary>
public sealed record UvToolListEntry
{
    /// <summary>
    /// Gets the Python CLI tool package name managed via <c>uv tool install</c>.
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets an optional exact version pin (for example <c>0.8.4</c>). When omitted, any installed version satisfies presence.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets an optional Python interpreter constraint passed via <c>--python</c> (for example <c>3.13</c>).
    /// </summary>
    [JsonPropertyName("python")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Python { get; init; }

    /// <inheritdoc/>
    public bool Equals(UvToolListEntry? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && StringComparer.Ordinal.Equals(Python, other.Python);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            Python is null ? 0 : StringComparer.Ordinal.GetHashCode(Python));
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/UvToolList</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "UvToolList", Description = "Manages multiple Python CLI tools via uv tool using a single uv tool list probe.")]
public sealed partial record UvToolListProperties
{
    /// <summary>
    /// Gets the ordered list of <c>uv</c> CLI tools to reconcile in a single batch.
    /// </summary>
    [JsonPropertyName("tools")]
    [DscSchemaProperty(MinItems = 1)]
    public required IReadOnlyList<UvToolListEntry> Tools { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether all declared tools are currently installed and satisfy version constraints.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <summary>
    /// Gets an ordered read-only list of tool names that are missing or drifted.
    /// </summary>
    [JsonPropertyName("missingTools")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? MissingTools { get; init; }

    /// <inheritdoc/>
    public bool Equals(UvToolListProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && ToolListsEqual(Tools, other.Tools)
            && InSync == other.InSync
            && StringListsEqual(MissingTools, other.MissingTools);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        if (Tools is not null)
        {
            hash.Add(Tools.Count);
            foreach (UvToolListEntry tool in Tools)
            {
                hash.Add(tool);
            }
        }

        hash.Add(InSync);
        if (MissingTools is not null)
        {
            hash.Add(MissingTools.Count);
            foreach (string name in MissingTools)
            {
                hash.Add(name, StringComparer.Ordinal);
            }
        }

        return hash.ToHashCode();
    }

    private static bool ToolListsEqual(IReadOnlyList<UvToolListEntry>? left, IReadOnlyList<UvToolListEntry>? right)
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
            if (!EqualityComparer<UvToolListEntry>.Default.Equals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool StringListsEqual(IReadOnlyList<string>? left, IReadOnlyList<string>? right)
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

/// <summary>
/// Represents a single global npm package entry inside <see cref="NpmPackageListProperties"/>.
/// </summary>
public sealed record NpmPackageListEntry
{
    /// <summary>
    /// Gets the npm package name (supports scoped names such as <c>@scope/pkg</c>).
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets an optional desired exact version or semver range. When omitted, any installed version satisfies presence.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets a value indicating whether the global package should be installed (<see langword="true"/>, default) or uninstalled (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(NpmPackageListEntry? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            Exist);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/NpmPackageList</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "NpmPackageList", Description = "Manages multiple globally installed npm packages in a single batched npm list/install pass.")]
public sealed partial record NpmPackageListProperties
{
    /// <summary>
    /// Gets the ordered list of global npm packages to reconcile in a single batch.
    /// </summary>
    [JsonPropertyName("packages")]
    [DscSchemaProperty(MinItems = 1)]
    public required IReadOnlyList<NpmPackageListEntry> Packages { get; init; }

    /// <summary>
    /// Gets an optional registry URL override passed to <c>npm install --registry</c>.
    /// </summary>
    [JsonPropertyName("registry")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Registry { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether all declared packages are currently compliant.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <summary>
    /// Gets an ordered read-only list of package names that are missing or out of compliance.
    /// </summary>
    [JsonPropertyName("missingPackages")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? MissingPackages { get; init; }

    /// <inheritdoc/>
    public bool Equals(NpmPackageListProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && EntryListsEqual(Packages, other.Packages)
            && StringComparer.Ordinal.Equals(Registry, other.Registry)
            && InSync == other.InSync
            && StringListsEqual(MissingPackages, other.MissingPackages);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        if (Packages is not null)
        {
            hash.Add(Packages.Count);
            foreach (NpmPackageListEntry pkg in Packages)
            {
                hash.Add(pkg);
            }
        }

        hash.Add(Registry, StringComparer.Ordinal);
        hash.Add(InSync);
        if (MissingPackages is not null)
        {
            hash.Add(MissingPackages.Count);
            foreach (string name in MissingPackages)
            {
                hash.Add(name, StringComparer.Ordinal);
            }
        }

        return hash.ToHashCode();
    }

    private static bool EntryListsEqual(IReadOnlyList<NpmPackageListEntry>? left, IReadOnlyList<NpmPackageListEntry>? right)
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
            if (!EqualityComparer<NpmPackageListEntry>.Default.Equals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool StringListsEqual(IReadOnlyList<string>? left, IReadOnlyList<string>? right)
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