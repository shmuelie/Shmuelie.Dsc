using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Npm;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Npm/NpmUserConfig</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.Npm/NpmPackage</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.Npm/NpmPackageList</c> resource instance.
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