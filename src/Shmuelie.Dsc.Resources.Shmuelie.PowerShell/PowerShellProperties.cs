using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.PowerShell;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.PowerShell/PSResourceRepository</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "PSResourceRepository", Description = "Manages a Microsoft.PowerShell.PSResourceGet repository registration.")]
public sealed partial record PSResourceRepositoryProperties
{
    /// <summary>
    /// Gets the repository name.
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the repository URI (HTTP/HTTPS NuGet v2/v3 or local/<c>file://</c> path).
    /// </summary>
    [JsonPropertyName("uri")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Uri { get; init; }

    /// <summary>
    /// Gets a value indicating whether the repository is trusted (defaults to <see langword="true"/>).
    /// </summary>
    [JsonPropertyName("trusted")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Trusted { get; init; }

    /// <summary>
    /// Gets the repository priority (0–100; PSResourceGet default is 50).
    /// </summary>
    [JsonPropertyName("priority")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Minimum = 0, Maximum = 100)]
    public int? Priority { get; init; }

    /// <summary>
    /// Gets the expected PSResourceGet API version.
    /// </summary>
    [JsonPropertyName("apiVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(AllowedValues = ["Auto", "V2", "V3", "Local", "ContainerRegistry", "NuGetServer"])]
    public string? ApiVersion { get; init; }

    /// <summary>
    /// Gets the optional expected credential provider name (or empty string to require none / clear an unwanted provider).
    /// </summary>
    [JsonPropertyName("credentialProvider")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CredentialProvider { get; init; }

    /// <summary>
    /// Gets a value indicating whether existing <see cref="Priority"/> and <see cref="CredentialProvider"/> settings should be preserved when <see cref="Uri"/>, <see cref="ApiVersion"/>, and <see cref="Trusted"/> already match.
    /// </summary>
    [JsonPropertyName("preserveExistingOptions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? PreserveExistingOptions { get; init; }

    /// <summary>
    /// Gets a value indicating whether the repository should be registered (<see langword="true"/>, default) or unregistered (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(PSResourceRepositoryProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Uri, other.Uri)
            && Trusted == other.Trusted
            && Priority == other.Priority
            && StringComparer.Ordinal.Equals(ApiVersion, other.ApiVersion)
            && StringComparer.Ordinal.Equals(CredentialProvider, other.CredentialProvider)
            && PreserveExistingOptions == other.PreserveExistingOptions
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Uri is null ? 0 : StringComparer.Ordinal.GetHashCode(Uri),
            Trusted,
            Priority,
            ApiVersion is null ? 0 : StringComparer.Ordinal.GetHashCode(ApiVersion),
            CredentialProvider is null ? 0 : StringComparer.Ordinal.GetHashCode(CredentialProvider),
            PreserveExistingOptions,
            Exist);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.PowerShell/SavePSResource</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "SavePSResource", Description = "Saves one or more PowerShell modules to a target directory using Save-PSResource.")]
public sealed partial record SavePSResourceProperties
{
    /// <summary>
    /// Gets the target module directory where versioned module folders are saved.
    /// </summary>
    [JsonPropertyName("path")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Path { get; init; }

    /// <summary>
    /// Gets one or more module names to save into <see cref="Path"/>.
    /// </summary>
    [JsonPropertyName("names")]
    [DscSchemaProperty(MinItems = 1)]
    public required IReadOnlyList<string> Names { get; init; }

    /// <summary>
    /// Gets the registered <c>PSResourceRepository</c> name to acquire modules from.
    /// </summary>
    [JsonPropertyName("repository")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Repository { get; init; }

    /// <summary>
    /// Gets an optional exact module version to pin (mutually exclusive with <see cref="MinimumVersion"/> and single-module only).
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets an optional minimum installed version floor.
    /// </summary>
    [JsonPropertyName("minimumVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? MinimumVersion { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>-IncludeXml</c> is passed to <c>Save-PSResource</c> (defaults to <see langword="true"/>).
    /// </summary>
    [JsonPropertyName("includeXml")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? IncludeXml { get; init; }

    /// <summary>
    /// Gets a value indicating whether prerelease versions are included (<c>-Prerelease</c>).
    /// </summary>
    [JsonPropertyName("prerelease")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? Prerelease { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>-TrustRepository</c> is passed (defaults to <see langword="true"/>).
    /// </summary>
    [JsonPropertyName("trustRepository")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? TrustRepository { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>-AcceptLicense</c> is passed (defaults to <see langword="true"/>).
    /// </summary>
    [JsonPropertyName("acceptLicense")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? AcceptLicense { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>-SkipDependencyCheck</c> is passed.
    /// </summary>
    [JsonPropertyName("skipDependencyCheck")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? SkipDependencyCheck { get; init; }

    /// <summary>
    /// Gets an optional GitHub CLI user account used to obtain an ephemeral token via <c>gh auth token</c> for GitHub Packages feeds.
    /// </summary>
    [JsonPropertyName("gitHubAuthUser")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? GitHubAuthUser { get; init; }

    /// <summary>
    /// Gets a value indicating whether missing modules should be skipped with a warning when <see cref="GitHubAuthUser"/> authentication is unavailable.
    /// </summary>
    [JsonPropertyName("skipIfUnauthenticated")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? SkipIfUnauthenticated { get; init; }

    /// <summary>
    /// Gets a value indicating whether missing modules should be skipped with a warning when a local/UNC repository path is currently unreachable.
    /// </summary>
    [JsonPropertyName("skipIfUnreachable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? SkipIfUnreachable { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether all requested modules are present and satisfy version and manifest checks.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <summary>
    /// Gets an ordered, case-insensitively deduplicated read-only list of requested module names that are missing or invalid on disk.
    /// </summary>
    [JsonPropertyName("missingModules")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? MissingModules { get; init; }

    /// <inheritdoc/>
    public bool Equals(SavePSResourceProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Path, other.Path)
            && ListsEqual(Names, other.Names)
            && StringComparer.Ordinal.Equals(Repository, other.Repository)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && StringComparer.Ordinal.Equals(MinimumVersion, other.MinimumVersion)
            && IncludeXml == other.IncludeXml
            && Prerelease == other.Prerelease
            && TrustRepository == other.TrustRepository
            && AcceptLicense == other.AcceptLicense
            && SkipDependencyCheck == other.SkipDependencyCheck
            && StringComparer.Ordinal.Equals(GitHubAuthUser, other.GitHubAuthUser)
            && SkipIfUnauthenticated == other.SkipIfUnauthenticated
            && SkipIfUnreachable == other.SkipIfUnreachable
            && InSync == other.InSync
            && ListsEqual(MissingModules, other.MissingModules);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Path, StringComparer.Ordinal);
        if (Names is not null)
        {
            hash.Add(Names.Count);
            foreach (string name in Names)
            {
                hash.Add(name, StringComparer.Ordinal);
            }
        }

        hash.Add(Repository, StringComparer.Ordinal);
        hash.Add(Version, StringComparer.Ordinal);
        hash.Add(MinimumVersion, StringComparer.Ordinal);
        hash.Add(IncludeXml);
        hash.Add(Prerelease);
        hash.Add(TrustRepository);
        hash.Add(AcceptLicense);
        hash.Add(SkipDependencyCheck);
        hash.Add(GitHubAuthUser, StringComparer.Ordinal);
        hash.Add(SkipIfUnauthenticated);
        hash.Add(SkipIfUnreachable);
        hash.Add(InSync);
        if (MissingModules is not null)
        {
            hash.Add(MissingModules.Count);
            foreach (string name in MissingModules)
            {
                hash.Add(name, StringComparer.Ordinal);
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
/// Represents the properties of a <c>Shmuelie.Dsc.PowerShell/PSResourceRepositoryList</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "PSResourceRepositoryList", Description = "Manages multiple Microsoft.PowerShell.PSResourceGet repository registrations in a single batch.")]
public sealed partial record PSResourceRepositoryListProperties
{
    /// <summary>
    /// Gets the ordered list of desired <c>PSResourceGet</c> repository declarations to reconcile.
    /// </summary>
    [JsonPropertyName("repositories")]
    [DscSchemaProperty(MinItems = 1)]
    public required IReadOnlyList<PSResourceRepositoryProperties> Repositories { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether all declared repositories are currently compliant.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <summary>
    /// Gets an ordered read-only list of declared repository names that are missing or out of compliance.
    /// </summary>
    [JsonPropertyName("driftedRepositories")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? DriftedRepositories { get; init; }

    /// <inheritdoc/>
    public bool Equals(PSResourceRepositoryListProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && RepoListsEqual(Repositories, other.Repositories)
            && InSync == other.InSync
            && StringListsEqual(DriftedRepositories, other.DriftedRepositories);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        if (Repositories is not null)
        {
            hash.Add(Repositories.Count);
            foreach (PSResourceRepositoryProperties repo in Repositories)
            {
                hash.Add(repo);
            }
        }

        hash.Add(InSync);
        if (DriftedRepositories is not null)
        {
            hash.Add(DriftedRepositories.Count);
            foreach (string name in DriftedRepositories)
            {
                hash.Add(name, StringComparer.Ordinal);
            }
        }

        return hash.ToHashCode();
    }

    private static bool RepoListsEqual(
        IReadOnlyList<PSResourceRepositoryProperties>? left,
        IReadOnlyList<PSResourceRepositoryProperties>? right)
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
            if (!EqualityComparer<PSResourceRepositoryProperties>.Default.Equals(left[i], right[i]))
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