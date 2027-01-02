using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.FileSystem;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.FileSystem/TextFile</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "TextFile", Description = "Manages inline UTF-8 text files with known-folder resolution, safe link replacement, and optional drift backups.")]
public sealed partial record TextFileProperties
{
    /// <summary>
    /// Gets the file path, relative to <see cref="KnownFolder"/> when specified.
    /// </summary>
    [JsonPropertyName("path")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Path { get; init; }

    /// <summary>
    /// Gets the optional Windows Known Folder used to resolve a relative path.
    /// </summary>
    [JsonPropertyName("knownFolder")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(AllowedValues = ["MyDocuments", "Desktop", "LocalApplicationData", "ApplicationData", "CommonApplicationData", "UserProfile", "Startup", "CommonStartup", "ProgramFiles", "ProgramFilesX86"])]
    public string? KnownFolder { get; init; }

    /// <summary>
    /// Gets the desired UTF-8 text content, required when the file should exist.
    /// </summary>
    [JsonPropertyName("content")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Content { get; init; }

    /// <summary>
    /// Gets a value indicating whether CRLF and LF are equivalent during content comparison.
    /// </summary>
    [JsonPropertyName("ignoreLineEndings")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? IgnoreLineEndings { get; init; }

    /// <summary>
    /// Gets the optional line-ending normalization applied to desired content when writing.
    /// </summary>
    [JsonPropertyName("lineEnding")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(AllowedValues = ["Preserve", "Lf", "CrLf"])]
    public string? LineEnding { get; init; }

    /// <summary>
    /// Gets a value indicating whether a drifted regular file is moved to a timestamped backup before writing.
    /// </summary>
    [JsonPropertyName("backupExisting")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? BackupExisting { get; init; }

    /// <summary>
    /// Gets a value indicating whether an existing symbolic link or reparse point may be unlinked before writing.
    /// </summary>
    [JsonPropertyName("replaceSymlink")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? ReplaceSymlink { get; init; }

    /// <summary>
    /// Gets a value indicating whether the file should exist (default) or be absent.
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the read-only resolved absolute file path.
    /// </summary>
    [JsonPropertyName("resolvedPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? ResolvedPath { get; init; }

    /// <summary>
    /// Gets a read-only value indicating whether a symbolic link or reparse point occupies the path.
    /// </summary>
    [JsonPropertyName("isSymbolicLink")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? IsSymbolicLink { get; init; }

    /// <summary>
    /// Gets the read-only lowercase SHA-256 hash of the existing regular file's bytes.
    /// </summary>
    [JsonPropertyName("contentSha256")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? ContentSha256 { get; init; }

    /// <summary>
    /// Gets a read-only value indicating whether the path satisfies the desired state.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <inheritdoc/>
    public bool Equals(TextFileProperties? other) =>
        ReferenceEquals(this, other)
        || (other is not null
            && StringComparer.Ordinal.Equals(Path, other.Path)
            && StringComparer.Ordinal.Equals(KnownFolder, other.KnownFolder)
            && StringComparer.Ordinal.Equals(Content, other.Content)
            && IgnoreLineEndings == other.IgnoreLineEndings
            && StringComparer.Ordinal.Equals(LineEnding, other.LineEnding)
            && BackupExisting == other.BackupExisting
            && ReplaceSymlink == other.ReplaceSymlink
            && Exist == other.Exist
            && StringComparer.Ordinal.Equals(ResolvedPath, other.ResolvedPath)
            && IsSymbolicLink == other.IsSymbolicLink
            && StringComparer.Ordinal.Equals(ContentSha256, other.ContentSha256)
            && InSync == other.InSync);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Path, StringComparer.Ordinal);
        hash.Add(KnownFolder, StringComparer.Ordinal);
        hash.Add(Content, StringComparer.Ordinal);
        hash.Add(IgnoreLineEndings);
        hash.Add(LineEnding, StringComparer.Ordinal);
        hash.Add(BackupExisting);
        hash.Add(ReplaceSymlink);
        hash.Add(Exist);
        hash.Add(ResolvedPath, StringComparer.Ordinal);
        hash.Add(IsSymbolicLink);
        hash.Add(ContentSha256, StringComparer.Ordinal);
        hash.Add(InSync);
        return hash.ToHashCode();
    }
}