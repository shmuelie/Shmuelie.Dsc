using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.PSResourceGet;

/// <summary>
/// Represents the properties of a <c>Microsoft.PowerShell.PSResourceGet/PSResourceList</c> resource instance.
/// </summary>
public sealed record PSResourceListProperties
{
    /// <summary>
    /// Gets the PSResourceGet repository name.
    /// </summary>
    [JsonPropertyName("repositoryName")]
    public required string RepositoryName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the repository should be marked trusted.
    /// </summary>
    [JsonPropertyName("trustedRepository")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? TrustedRepository { get; init; }

    /// <summary>
    /// Gets the ordered list of PowerShell resources to manage from the repository, if specified.
    /// </summary>
    [JsonPropertyName("resources")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PSResourceEntry>? Resources { get; init; }

    /// <summary>
    /// Gets the observed desired-state flag returned by <c>test</c> operations, if present.
    /// </summary>
    [JsonPropertyName("_inDesiredState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? InDesiredState { get; init; }

    /// <inheritdoc/>
    public bool Equals(PSResourceListProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(RepositoryName, other.RepositoryName)
            && TrustedRepository == other.TrustedRepository
            && DscEquality.SequenceEquals(Resources, other.Resources)
            && InDesiredState == other.InDesiredState;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            RepositoryName is null ? 0 : StringComparer.Ordinal.GetHashCode(RepositoryName),
            TrustedRepository,
            DscEquality.GetSequenceHashCode(Resources),
            InDesiredState);
    }
}