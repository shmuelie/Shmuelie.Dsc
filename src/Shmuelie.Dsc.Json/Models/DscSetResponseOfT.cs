using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the strongly-typed leaf response payload returned by a <c>set</c> operation.
/// </summary>
/// <typeparam name="TState">The strongly-typed resource state POCO type.</typeparam>
public sealed record DscSetResponse<TState> : DscResponse
{
    /// <summary>
    /// Gets the strongly-typed resource state before <c>set</c> ran.
    /// </summary>
    [JsonPropertyName("beforeState")]
    public required TState BeforeState { get; init; }

    /// <summary>
    /// Gets the strongly-typed resource state after <c>set</c> ran.
    /// </summary>
    [JsonPropertyName("afterState")]
    public required TState AfterState { get; init; }

    /// <summary>
    /// Gets the optional list of property names modified by <c>set</c>, or <see langword="null"/> when omitted or null.
    /// </summary>
    [JsonPropertyName("changedProperties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? ChangedProperties { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscSetResponse<TState>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.ValueEquals(BeforeState, other.BeforeState)
            && DscEquality.ValueEquals(AfterState, other.AfterState)
            && DscEquality.SequenceEquals(ChangedProperties, other.ChangedProperties);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetValueHashCode(BeforeState),
            DscEquality.GetValueHashCode(AfterState),
            DscEquality.GetSequenceHashCode(ChangedProperties));
    }
}