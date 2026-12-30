using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Git;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Git/GitRepository</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "GitRepository", Description = "Ensures a Git repository checkout exists at a target directory without discarding local changes.")]
public sealed partial record GitRepositoryProperties
{
    /// <summary>
    /// Gets the local filesystem path for the repository working tree.
    /// </summary>
    [JsonPropertyName("path")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Path { get; init; }

    /// <summary>
    /// Gets the remote <c>origin</c> repository URL to clone and verify.
    /// </summary>
    [JsonPropertyName("url")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Url { get; init; }

    /// <summary>
    /// Gets an optional branch to check out on clone and verify when <see cref="StrictBranch"/> is enabled.
    /// </summary>
    [JsonPropertyName("branch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Branch { get; init; }

    /// <summary>
    /// Gets a value indicating whether an existing checkout on a different branch than <see cref="Branch"/> is treated as non-compliant and fails during <c>set</c>.
    /// </summary>
    [JsonPropertyName("strictBranch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? StrictBranch { get; init; }

    /// <summary>
    /// Gets a value indicating whether to compare local <c>HEAD</c> against <c>origin</c> and fast-forward when the working tree is clean.
    /// </summary>
    [JsonPropertyName("syncToRemote")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? SyncToRemote { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>-c core.symlinks=true</c> should be passed during <c>git clone</c>.
    /// </summary>
    [JsonPropertyName("symlinks")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Symlinks { get; init; }

    /// <summary>
    /// Gets an optional shallow clone depth passed via <c>--depth</c>.
    /// </summary>
    [JsonPropertyName("depth")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Minimum = 1)]
    public int? Depth { get; init; }

    /// <summary>
    /// Gets a value indicating whether an absent repository should be skipped with a warning when authentication is unavailable.
    /// </summary>
    [JsonPropertyName("skipIfUnauthenticated")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? SkipIfUnauthenticated { get; init; }

    /// <summary>
    /// Gets an optional GitHub CLI user account used to check authentication via <c>gh auth token</c>.
    /// </summary>
    [JsonPropertyName("gitHubAuthUser")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? GitHubAuthUser { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the currently checked-out branch name when present.
    /// </summary>
    [JsonPropertyName("currentBranch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? CurrentBranch { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the current <c>HEAD</c> commit SHA when present.
    /// </summary>
    [JsonPropertyName("headCommit")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? HeadCommit { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether a valid Git checkout exists at <see cref="Path"/>.
    /// </summary>
    [JsonPropertyName("present")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Present { get; init; }

    /// <inheritdoc/>
    public bool Equals(GitRepositoryProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Path, other.Path)
            && StringComparer.Ordinal.Equals(Url, other.Url)
            && StringComparer.Ordinal.Equals(Branch, other.Branch)
            && StrictBranch == other.StrictBranch
            && SyncToRemote == other.SyncToRemote
            && Symlinks == other.Symlinks
            && Depth == other.Depth
            && SkipIfUnauthenticated == other.SkipIfUnauthenticated
            && StringComparer.Ordinal.Equals(GitHubAuthUser, other.GitHubAuthUser)
            && StringComparer.Ordinal.Equals(CurrentBranch, other.CurrentBranch)
            && StringComparer.Ordinal.Equals(HeadCommit, other.HeadCommit)
            && Present == other.Present;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Path, StringComparer.Ordinal);
        hash.Add(Url, StringComparer.Ordinal);
        hash.Add(Branch, StringComparer.Ordinal);
        hash.Add(StrictBranch);
        hash.Add(SyncToRemote);
        hash.Add(Symlinks);
        hash.Add(Depth);
        hash.Add(SkipIfUnauthenticated);
        hash.Add(GitHubAuthUser, StringComparer.Ordinal);
        hash.Add(CurrentBranch, StringComparer.Ordinal);
        hash.Add(HeadCommit, StringComparer.Ordinal);
        hash.Add(Present);
        return hash.ToHashCode();
    }
}