using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the strongly-typed leaf response payload returned by a <c>test</c> operation.
/// </summary>
/// <typeparam name="TState">The strongly-typed resource state POCO type.</typeparam>
public sealed record DscTestResponse<TState> : DscResponse
{
    /// <summary>
    /// Gets the strongly-typed desired resource state.
    /// </summary>
    [JsonPropertyName("desiredState")]
    public required TState DesiredState { get; init; }

    /// <summary>
    /// Gets the strongly-typed observed resource state.
    /// </summary>
    [JsonPropertyName("actualState")]
    public required TState ActualState { get; init; }

    /// <summary>
    /// Gets a value indicating whether the resource was in the desired state.
    /// </summary>
    [JsonPropertyName("inDesiredState")]
    public required bool InDesiredState { get; init; }

    /// <summary>
    /// Gets the list of property names that differed from the desired state.
    /// </summary>
    [JsonPropertyName("differingProperties")]
    public required IReadOnlyList<string> DifferingProperties { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscTestResponse<TState>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.ValueEquals(DesiredState, other.DesiredState)
            && DscEquality.ValueEquals(ActualState, other.ActualState)
            && InDesiredState == other.InDesiredState
            && DscEquality.SequenceEquals(DifferingProperties, other.DifferingProperties);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetValueHashCode(DesiredState),
            DscEquality.GetValueHashCode(ActualState),
            InDesiredState,
            DscEquality.GetSequenceHashCode(DifferingProperties));
    }
}