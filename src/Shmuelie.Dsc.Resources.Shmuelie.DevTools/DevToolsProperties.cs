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