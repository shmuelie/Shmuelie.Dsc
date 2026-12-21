using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Shmuelie.DevTools;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DevTools/CopilotPlugin</c> resource instance.
/// </summary>
public sealed record CopilotPluginProperties
{
    /// <summary>
    /// Gets the plugin source (<c>owner/repo</c>, <c>plugin@marketplace</c>, <c>market:plugin@marketplace</c>, or URL).
    /// </summary>
    [JsonPropertyName("source")]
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
public sealed record CopilotMarketplaceProperties
{
    /// <summary>
    /// Gets the marketplace name declared in its <c>marketplace.json</c>.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the marketplace source (<c>owner/repo</c>, URL, or local path).
    /// </summary>
    [JsonPropertyName("repository")]
    public required string Repository { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the marketplace is registered.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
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
public sealed record UvToolProperties
{
    /// <summary>
    /// Gets the Python CLI tool package name managed via <c>uv tool install</c>.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the tool is currently installed.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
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
public sealed record NuGetSourceProperties
{
    /// <summary>
    /// Gets the NuGet package source name.
    /// </summary>
    [JsonPropertyName("name")]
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
public sealed record PythonRuntimeProperties
{
    /// <summary>
    /// Gets the target Python <c>major.minor</c> version tag (for example, <c>3.14</c>).
    /// </summary>
    [JsonPropertyName("version")]
    public required string Version { get; init; }

    /// <summary>
    /// Gets the read-only resolved path to the managed Python executable (empty when absent).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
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