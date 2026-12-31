using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.DevTools;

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
