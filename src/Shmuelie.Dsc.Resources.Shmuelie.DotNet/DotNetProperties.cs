using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.DotNet;

/// <summary>
/// Represents a single .NET tool entry inside a batched <see cref="DotNetToolProperties"/> declaration.
/// </summary>
public sealed record DotNetToolEntry
{
    /// <summary>
    /// Gets the NuGet package ID of the .NET tool (matched case-insensitively).
    /// </summary>
    [JsonPropertyName("packageId")]
    [DscSchemaProperty(MinLength = 1)]
    public required string PackageId { get; init; }

    /// <summary>
    /// Gets an optional exact version pin (for example <c>9.0.1</c>). When omitted, any installed version satisfies presence.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets an optional per-tool prerelease opt-in (<c>--prerelease</c>); falls back to the parent <see cref="DotNetToolProperties.Prerelease"/> setting.
    /// </summary>
    [JsonPropertyName("prerelease")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Prerelease { get; init; }

    /// <summary>
    /// Gets a value indicating whether the tool should be installed (<see langword="true"/>, default) or uninstalled (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(DotNetToolEntry? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(PackageId, other.PackageId)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && Prerelease == other.Prerelease
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            PackageId is null ? 0 : StringComparer.Ordinal.GetHashCode(PackageId),
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            Prerelease,
            Exist);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.DotNet/DotNetTool</c> resource instance.
/// Supports either a single tool (<see cref="PackageId"/>) or a batch of tools (<see cref="Tools"/>) using a single <c>dotnet tool list</c> probe.
/// </summary>
[DscResourceSchema(Title = "DotNetTool", Description = "Manages one or more .NET global or tool-path CLI tools via dotnet tool.")]
public sealed partial record DotNetToolProperties
{
    /// <summary>
    /// Gets the NuGet package ID for a single .NET tool (mutually exclusive with <see cref="Tools"/>).
    /// </summary>
    [JsonPropertyName("packageId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? PackageId { get; init; }

    /// <summary>
    /// Gets an ordered batch of .NET tool declarations to reconcile with a single <c>dotnet tool list</c> probe (mutually exclusive with <see cref="PackageId"/>).
    /// </summary>
    [JsonPropertyName("tools")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinItems = 1)]
    public IReadOnlyList<DotNetToolEntry>? Tools { get; init; }

    /// <summary>
    /// Gets an optional exact version pin for a single-tool declaration (<see cref="PackageId"/>).
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets a value indicating whether prerelease tool versions are allowed (<c>--prerelease</c>).
    /// </summary>
    [JsonPropertyName("prerelease")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? Prerelease { get; init; }

    /// <summary>
    /// Gets optional additional NuGet feed URLs or paths passed via <c>--add-source</c>.
    /// </summary>
    [JsonPropertyName("addSource")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinItems = 1)]
    public IReadOnlyList<string>? AddSource { get; init; }

    /// <summary>
    /// Gets an optional explicit <c>NuGet.Config</c> path passed via <c>--configfile</c>.
    /// </summary>
    [JsonPropertyName("configFile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? ConfigFile { get; init; }

    /// <summary>
    /// Gets an optional custom tool installation directory (<c>--tool-path</c>). When omitted, manages <c>--global</c> tools.
    /// </summary>
    [JsonPropertyName("toolPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? ToolPath { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>--interactive</c> credential prompting is enabled during install/update.
    /// </summary>
    [JsonPropertyName("interactive")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? Interactive { get; init; }

    /// <summary>
    /// Gets the maximum concurrent <c>dotnet tool install/update</c> operations for batched declarations (1–16; defaults to 1).
    /// </summary>
    [JsonPropertyName("maxConcurrency")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Minimum = 1, Maximum = 16)]
    [DefaultValue(1)]
    public int? MaxConcurrency { get; init; }

    /// <summary>
    /// Gets a value indicating whether a single tool (<see cref="PackageId"/>) should be installed (<see langword="true"/>, default) or uninstalled (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the currently installed version for single-tool declarations when present.
    /// </summary>
    [JsonPropertyName("installedVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? InstalledVersion { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether all declared tools are currently compliant.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <summary>
    /// Gets an ordered read-only list of missing or drifted tool package IDs.
    /// </summary>
    [JsonPropertyName("missingTools")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? MissingTools { get; init; }

    /// <inheritdoc/>
    public bool Equals(DotNetToolProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(PackageId, other.PackageId)
            && ToolListsEqual(Tools, other.Tools)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && Prerelease == other.Prerelease
            && StringListsEqual(AddSource, other.AddSource)
            && StringComparer.Ordinal.Equals(ConfigFile, other.ConfigFile)
            && StringComparer.Ordinal.Equals(ToolPath, other.ToolPath)
            && Interactive == other.Interactive
            && MaxConcurrency == other.MaxConcurrency
            && Exist == other.Exist
            && StringComparer.Ordinal.Equals(InstalledVersion, other.InstalledVersion)
            && InSync == other.InSync
            && StringListsEqual(MissingTools, other.MissingTools);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(PackageId, StringComparer.Ordinal);
        if (Tools is not null)
        {
            hash.Add(Tools.Count);
            foreach (DotNetToolEntry entry in Tools)
            {
                hash.Add(entry);
            }
        }

        hash.Add(Version, StringComparer.Ordinal);
        hash.Add(Prerelease);
        if (AddSource is not null)
        {
            hash.Add(AddSource.Count);
            foreach (string src in AddSource)
            {
                hash.Add(src, StringComparer.Ordinal);
            }
        }

        hash.Add(ConfigFile, StringComparer.Ordinal);
        hash.Add(ToolPath, StringComparer.Ordinal);
        hash.Add(Interactive);
        hash.Add(MaxConcurrency);
        hash.Add(Exist);
        hash.Add(InstalledVersion, StringComparer.Ordinal);
        hash.Add(InSync);
        if (MissingTools is not null)
        {
            hash.Add(MissingTools.Count);
            foreach (string id in MissingTools)
            {
                hash.Add(id, StringComparer.Ordinal);
            }
        }

        return hash.ToHashCode();
    }

    private static bool ToolListsEqual(IReadOnlyList<DotNetToolEntry>? left, IReadOnlyList<DotNetToolEntry>? right)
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
            if (!EqualityComparer<DotNetToolEntry>.Default.Equals(left[i], right[i]))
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