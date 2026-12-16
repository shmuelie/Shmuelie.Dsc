using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the leaf response payload returned by a <c>set</c> operation.
/// </summary>
public sealed record DscSetResponse : DscResponse
{
    /// <summary>
    /// Gets the resource state before <c>set</c> ran as JSON.
    /// </summary>
    [JsonPropertyName("beforeState")]
    public required JsonElement BeforeState { get; init; }

    /// <summary>
    /// Gets the resource state after <c>set</c> ran as JSON.
    /// </summary>
    [JsonPropertyName("afterState")]
    public required JsonElement AfterState { get; init; }

    /// <summary>
    /// Gets the optional list of property names modified by <c>set</c>, or <see langword="null"/> when omitted or null.
    /// </summary>
    [JsonPropertyName("changedProperties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? ChangedProperties { get; init; }

    /// <summary>
    /// Creates a <see cref="DscSetResponse"/> by serializing <paramref name="beforeState"/> and <paramref name="afterState"/>.
    /// </summary>
    /// <typeparam name="TState">The strongly-typed resource state type.</typeparam>
    /// <param name="beforeState">The resource state before <c>set</c> ran.</param>
    /// <param name="afterState">The resource state after <c>set</c> ran.</param>
    /// <param name="changedProperties">The optional list of changed property names.</param>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>A <see cref="DscSetResponse"/> containing the serialized states.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public static DscSetResponse FromState<TState>(
        TState beforeState,
        TState afterState,
        IReadOnlyList<string>? changedProperties,
        JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        return new DscSetResponse
        {
            BeforeState = JsonSerializer.SerializeToElement(beforeState, jsonTypeInfo),
            AfterState = JsonSerializer.SerializeToElement(afterState, jsonTypeInfo),
            ChangedProperties = changedProperties
        };
    }

    /// <summary>
    /// Deserializes <see cref="BeforeState"/> into <typeparamref name="TState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>The deserialized before-state, or <see langword="default"/> when <see cref="BeforeState"/> is JSON <c>null</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public TState? GetBeforeState<TState>(JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        return BeforeState.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
            ? default
            : JsonSerializer.Deserialize(BeforeState, jsonTypeInfo);
    }

    /// <summary>
    /// Attempts to deserialize <see cref="BeforeState"/> into <typeparamref name="TState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <param name="state">When this method returns <see langword="true"/>, contains the deserialized before-state.</param>
    /// <returns><see langword="true"/> if <see cref="BeforeState"/> was defined; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public bool TryGetBeforeState<TState>(JsonTypeInfo<TState> jsonTypeInfo, out TState? state)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (BeforeState.ValueKind == JsonValueKind.Undefined)
        {
            state = default;
            return false;
        }

        state = JsonSerializer.Deserialize(BeforeState, jsonTypeInfo);
        return true;
    }

    /// <summary>
    /// Deserializes <see cref="AfterState"/> into <typeparamref name="TState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>The deserialized after-state, or <see langword="default"/> when <see cref="AfterState"/> is JSON <c>null</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public TState? GetAfterState<TState>(JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        return AfterState.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
            ? default
            : JsonSerializer.Deserialize(AfterState, jsonTypeInfo);
    }

    /// <summary>
    /// Attempts to deserialize <see cref="AfterState"/> into <typeparamref name="TState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <param name="state">When this method returns <see langword="true"/>, contains the deserialized after-state.</param>
    /// <returns><see langword="true"/> if <see cref="AfterState"/> was defined; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public bool TryGetAfterState<TState>(JsonTypeInfo<TState> jsonTypeInfo, out TState? state)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (AfterState.ValueKind == JsonValueKind.Undefined)
        {
            state = default;
            return false;
        }

        state = JsonSerializer.Deserialize(AfterState, jsonTypeInfo);
        return true;
    }

    /// <summary>
    /// Converts this response into a strongly-typed <see cref="DscSetResponse{TState}"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>A strongly-typed <see cref="DscSetResponse{TState}"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public DscSetResponse<TState> ToTypedResponse<TState>(JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        TState? beforeState = JsonSerializer.Deserialize(BeforeState, jsonTypeInfo);
        TState? afterState = JsonSerializer.Deserialize(AfterState, jsonTypeInfo);
        return new DscSetResponse<TState>
        {
            BeforeState = beforeState!,
            AfterState = afterState!,
            ChangedProperties = ChangedProperties
        };
    }

    /// <inheritdoc/>
    public bool Equals(DscSetResponse? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.JsonElementEquals(BeforeState, other.BeforeState)
            && DscEquality.JsonElementEquals(AfterState, other.AfterState)
            && DscEquality.SequenceEquals(ChangedProperties, other.ChangedProperties);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetJsonElementHashCode(BeforeState),
            DscEquality.GetJsonElementHashCode(AfterState),
            DscEquality.GetSequenceHashCode(ChangedProperties));
    }
}