using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the leaf response payload returned by a <c>get</c> operation.
/// </summary>
public sealed record DscGetResponse : DscResponse
{
    /// <summary>
    /// Gets the observed resource state as JSON.
    /// </summary>
    [JsonPropertyName("actualState")]
    public required JsonElement ActualState { get; init; }

    /// <summary>
    /// Creates a <see cref="DscGetResponse"/> by serializing <paramref name="actualState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The strongly-typed observed resource state type.</typeparam>
    /// <param name="actualState">The observed resource state value.</param>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>A <see cref="DscGetResponse"/> containing the serialized <c>actualState</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public static DscGetResponse FromState<TState>(TState actualState, JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        return new DscGetResponse
        {
            ActualState = JsonSerializer.SerializeToElement(actualState, jsonTypeInfo)
        };
    }

    /// <summary>
    /// Deserializes <see cref="ActualState"/> into <typeparamref name="TState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>The deserialized state value, or <see langword="default"/> when <see cref="ActualState"/> is JSON <c>null</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public TState? GetActualState<TState>(JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        return ActualState.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
            ? default
            : JsonSerializer.Deserialize(ActualState, jsonTypeInfo);
    }

    /// <summary>
    /// Attempts to deserialize <see cref="ActualState"/> into <typeparamref name="TState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <param name="state">When this method returns <see langword="true"/>, contains the deserialized state value.</param>
    /// <returns><see langword="true"/> if <see cref="ActualState"/> was defined; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public bool TryGetActualState<TState>(JsonTypeInfo<TState> jsonTypeInfo, out TState? state)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (ActualState.ValueKind == JsonValueKind.Undefined)
        {
            state = default;
            return false;
        }

        state = JsonSerializer.Deserialize(ActualState, jsonTypeInfo);
        return true;
    }

    /// <summary>
    /// Converts this response into a strongly-typed <see cref="DscGetResponse{TState}"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>A strongly-typed <see cref="DscGetResponse{TState}"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public DscGetResponse<TState> ToTypedResponse<TState>(JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        TState? state = JsonSerializer.Deserialize(ActualState, jsonTypeInfo);
        return new DscGetResponse<TState>
        {
            ActualState = state!
        };
    }

    /// <inheritdoc/>
    public bool Equals(DscGetResponse? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.JsonElementEquals(ActualState, other.ActualState);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetJsonElementHashCode(ActualState));
    }
}