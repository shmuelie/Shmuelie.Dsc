using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the strongly-typed leaf response payload returned by a <c>get</c> operation.
/// </summary>
/// <typeparam name="TState">The strongly-typed resource state POCO type.</typeparam>
public sealed record DscGetResponse<TState> : DscResponse
{
    /// <summary>
    /// Gets the strongly-typed observed resource state.
    /// </summary>
    [JsonPropertyName("actualState")]
    public required TState ActualState { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscGetResponse<TState>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.ValueEquals(ActualState, other.ActualState);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetValueHashCode(ActualState));
    }
}