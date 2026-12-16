using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a namespace of user-defined functions declared in a DSC configuration.
/// </summary>
public sealed record DscUserFunction
{
    /// <summary>
    /// Gets the user function namespace identifier.
    /// </summary>
    [JsonPropertyName("namespace")]
    public required string Namespace { get; init; }

    /// <summary>
    /// Gets the member functions in this namespace keyed by function name.
    /// </summary>
    [JsonPropertyName("members")]
    public required IReadOnlyDictionary<string, DscUserFunctionDefinition> Members { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscUserFunction? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(Namespace, other.Namespace, StringComparison.Ordinal)
            && DscEquality.DictionaryEquals(Members, other.Members);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Namespace is null ? 0 : StringComparer.Ordinal.GetHashCode(Namespace),
            DscEquality.GetDictionaryHashCode(Members));
    }
}