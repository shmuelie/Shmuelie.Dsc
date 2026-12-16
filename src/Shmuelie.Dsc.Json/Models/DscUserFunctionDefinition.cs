using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the signature and expression body of a user-defined configuration function.
/// </summary>
public sealed record DscUserFunctionDefinition
{
    /// <summary>
    /// Gets the ordered formal parameters accepted by the function, if any.
    /// </summary>
    [JsonPropertyName("parameters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscUserFunctionParameter>? Parameters { get; init; }

    /// <summary>
    /// Gets the output type and expression of the function.
    /// </summary>
    [JsonPropertyName("output")]
    public required DscUserFunctionOutput Output { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscUserFunctionDefinition? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return DscEquality.SequenceEquals(Parameters, other.Parameters)
            && EqualityComparer<DscUserFunctionOutput>.Default.Equals(Output, other.Output);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            DscEquality.GetSequenceHashCode(Parameters),
            Output);
    }
}