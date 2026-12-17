using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.FileSystem;

/// <summary>
/// Represents the properties of a <c>Microsoft.Filesystem.File/Content</c> resource instance.
/// </summary>
public sealed record FileContentProperties
{
    /// <summary>
    /// Gets the path to the local file.
    /// </summary>
    [JsonPropertyName("path")]
    public required string Path { get; init; }

    /// <summary>
    /// Gets the UTF-8 content of the file, if specified.
    /// </summary>
    [JsonPropertyName("content")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Content { get; init; }

    /// <summary>
    /// Gets the 64-character hexadecimal SHA-256 hash of the file content, if specified.
    /// </summary>
    [JsonPropertyName("sha256")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Sha256 { get; init; }

    /// <summary>
    /// Gets the 128-character hexadecimal SHA-512 hash of the file content, if specified.
    /// </summary>
    [JsonPropertyName("sha512")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Sha512 { get; init; }

    /// <summary>
    /// Gets a value indicating whether the file should exist (<see langword="true"/>) or be removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the observed desired-state flag returned by <c>test</c> operations, if present.
    /// </summary>
    [JsonPropertyName("_inDesiredState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? InDesiredState { get; init; }

    /// <inheritdoc/>
    public bool Equals(FileContentProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Path, other.Path)
            && StringComparer.Ordinal.Equals(Content, other.Content)
            && StringComparer.Ordinal.Equals(Sha256, other.Sha256)
            && StringComparer.Ordinal.Equals(Sha512, other.Sha512)
            && Exist == other.Exist
            && InDesiredState == other.InDesiredState;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Path is null ? 0 : StringComparer.Ordinal.GetHashCode(Path),
            Content is null ? 0 : StringComparer.Ordinal.GetHashCode(Content),
            Sha256 is null ? 0 : StringComparer.Ordinal.GetHashCode(Sha256),
            Sha512 is null ? 0 : StringComparer.Ordinal.GetHashCode(Sha512),
            Exist,
            InDesiredState);
    }
}