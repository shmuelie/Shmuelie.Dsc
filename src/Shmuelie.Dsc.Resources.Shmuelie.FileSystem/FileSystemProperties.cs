using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Shmuelie.FileSystem;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.FileSystem/Directory</c> resource instance.
/// </summary>
public sealed record DirectoryProperties
{
    /// <summary>
    /// Gets the filesystem path of the directory.
    /// </summary>
    [JsonPropertyName("path")]
    public required string Path { get; init; }

    /// <summary>
    /// Gets a value indicating whether the directory should exist (<see langword="true"/>, default) or be absent (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("ensure")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Ensure { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the directory currently exists.
    /// </summary>
    [JsonPropertyName("exists")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exists { get; init; }

    /// <inheritdoc/>
    public bool Equals(DirectoryProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Path, other.Path)
            && Ensure == other.Ensure
            && Exists == other.Exists;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Path is null ? 0 : StringComparer.Ordinal.GetHashCode(Path),
            Ensure,
            Exists);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.FileSystem/FileCopy</c> resource instance.
/// </summary>
public sealed record FileCopyProperties
{
    /// <summary>
    /// Gets the target file path.
    /// </summary>
    [JsonPropertyName("destination")]
    public required string Destination { get; init; }

    /// <summary>
    /// Gets the source file path to copy from.
    /// </summary>
    [JsonPropertyName("source")]
    public required string Source { get; init; }

    /// <summary>
    /// Gets a value indicating whether an existing drifted destination file should be moved to a timestamped backup before overwriting.
    /// </summary>
    [JsonPropertyName("backupExisting")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? BackupExisting { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the destination exists and matches the source SHA-256 hash.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? InSync { get; init; }

    /// <inheritdoc/>
    public bool Equals(FileCopyProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Destination, other.Destination)
            && StringComparer.Ordinal.Equals(Source, other.Source)
            && BackupExisting == other.BackupExisting
            && InSync == other.InSync;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Destination is null ? 0 : StringComparer.Ordinal.GetHashCode(Destination),
            Source is null ? 0 : StringComparer.Ordinal.GetHashCode(Source),
            BackupExisting,
            InSync);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.FileSystem/SymbolicLink</c> resource instance.
/// </summary>
public sealed record SymbolicLinkProperties
{
    /// <summary>
    /// Gets the filesystem path where the symbolic link should exist.
    /// </summary>
    [JsonPropertyName("path")]
    public required string Path { get; init; }

    /// <summary>
    /// Gets the target file or directory path for the symbolic link.
    /// </summary>
    [JsonPropertyName("target")]
    public required string Target { get; init; }

    /// <inheritdoc/>
    public bool Equals(SymbolicLinkProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Path, other.Path)
            && StringComparer.Ordinal.Equals(Target, other.Target);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Path is null ? 0 : StringComparer.Ordinal.GetHashCode(Path),
            Target is null ? 0 : StringComparer.Ordinal.GetHashCode(Target));
    }
}