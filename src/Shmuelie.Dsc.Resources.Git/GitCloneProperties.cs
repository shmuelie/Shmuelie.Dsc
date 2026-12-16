using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Git;

/// <summary>
/// Represents the properties of a <c>Microsoft.Git/Clone</c> resource instance.
/// </summary>
public sealed record GitCloneProperties
{
    /// <summary>
    /// Gets the Git repository URL to clone.
    /// </summary>
    [JsonPropertyName("url")]
    public required string Url { get; init; }

    /// <summary>
    /// Gets the target local directory path for the cloned repository, if specified.
    /// </summary>
    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Path { get; init; }

    /// <summary>
    /// Gets the branch name to check out, if specified.
    /// </summary>
    [JsonPropertyName("branch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Branch { get; init; }

    /// <summary>
    /// Gets the shallow clone depth, if specified.
    /// </summary>
    [JsonPropertyName("depth")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Depth { get; init; }

    /// <summary>
    /// Gets a value indicating whether the repository should exist (<see langword="true"/>) or be removed (<see langword="false"/>).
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

    /// <summary>
    /// Gets diagnostic metadata returned inside the resource properties, if present.
    /// </summary>
    [JsonPropertyName("_metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Metadata { get; init; }

    /// <inheritdoc/>
    public bool Equals(GitCloneProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Url, other.Url)
            && StringComparer.Ordinal.Equals(Path, other.Path)
            && StringComparer.Ordinal.Equals(Branch, other.Branch)
            && Depth == other.Depth
            && Exist == other.Exist
            && InDesiredState == other.InDesiredState
            && DscEquality.NullableJsonElementEquals(Metadata, other.Metadata);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Url is null ? 0 : StringComparer.Ordinal.GetHashCode(Url),
            Path is null ? 0 : StringComparer.Ordinal.GetHashCode(Path),
            Branch is null ? 0 : StringComparer.Ordinal.GetHashCode(Branch),
            Depth,
            Exist,
            InDesiredState,
            DscEquality.GetNullableJsonElementHashCode(Metadata));
    }
}