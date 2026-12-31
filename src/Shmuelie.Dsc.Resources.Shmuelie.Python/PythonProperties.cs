using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Python;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Python/UvTool</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.Python/PythonRuntime</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.Python/PipPackage</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.Python/PipPackageList</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.Python/UvToolList</c> resource instance.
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
