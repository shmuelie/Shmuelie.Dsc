using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the leaf response payload returned by a <c>test</c> operation.
/// </summary>
public sealed record DscTestResponse : DscResponse
{
    /// <summary>
    /// Gets the desired resource state as JSON.
    /// </summary>
    [JsonPropertyName("desiredState")]
    public required JsonElement DesiredState { get; init; }

    /// <summary>
    /// Gets the observed resource state as JSON.
    /// </summary>
    [JsonPropertyName("actualState")]
    public required JsonElement ActualState { get; init; }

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

    /// <summary>
    /// Creates a <see cref="DscTestResponse"/> by serializing <paramref name="desiredState"/> and <paramref name="actualState"/>.
    /// </summary>
    /// <typeparam name="TState">The strongly-typed resource state type.</typeparam>
    /// <param name="desiredState">The desired resource state.</param>
    /// <param name="actualState">The observed resource state.</param>
    /// <param name="inDesiredState">Whether the observed state matches the desired state.</param>
    /// <param name="differingProperties">The property names that differed.</param>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>A <see cref="DscTestResponse"/> containing the serialized states.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="differingProperties"/> or <paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public static DscTestResponse FromState<TState>(
        TState desiredState,
        TState actualState,
        bool inDesiredState,
        IReadOnlyList<string> differingProperties,
        JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(differingProperties);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        return new DscTestResponse
        {
            DesiredState = JsonSerializer.SerializeToElement(desiredState, jsonTypeInfo),
            ActualState = JsonSerializer.SerializeToElement(actualState, jsonTypeInfo),
            InDesiredState = inDesiredState,
            DifferingProperties = differingProperties
        };
    }

    /// <summary>
    /// Deserializes <see cref="DesiredState"/> into <typeparamref name="TState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>The deserialized desired state, or <see langword="default"/> when <see cref="DesiredState"/> is JSON <c>null</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public TState? GetDesiredState<TState>(JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        return DesiredState.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
            ? default
            : JsonSerializer.Deserialize(DesiredState, jsonTypeInfo);
    }

    /// <summary>
    /// Attempts to deserialize <see cref="DesiredState"/> into <typeparamref name="TState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <param name="state">When this method returns <see langword="true"/>, contains the deserialized desired state.</param>
    /// <returns><see langword="true"/> if <see cref="DesiredState"/> was defined; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public bool TryGetDesiredState<TState>(JsonTypeInfo<TState> jsonTypeInfo, out TState? state)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (DesiredState.ValueKind == JsonValueKind.Undefined)
        {
            state = default;
            return false;
        }

        state = JsonSerializer.Deserialize(DesiredState, jsonTypeInfo);
        return true;
    }

    /// <summary>
    /// Deserializes <see cref="ActualState"/> into <typeparamref name="TState"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>The deserialized observed state, or <see langword="default"/> when <see cref="ActualState"/> is JSON <c>null</c>.</returns>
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
    /// <param name="state">When this method returns <see langword="true"/>, contains the deserialized observed state.</param>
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
    /// Converts this response into a strongly-typed <see cref="DscTestResponse{TState}"/>.
    /// </summary>
    /// <typeparam name="TState">The target resource state type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TState"/>.</param>
    /// <returns>A strongly-typed <see cref="DscTestResponse{TState}"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public DscTestResponse<TState> ToTypedResponse<TState>(JsonTypeInfo<TState> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        TState? desiredState = JsonSerializer.Deserialize(DesiredState, jsonTypeInfo);
        TState? actualState = JsonSerializer.Deserialize(ActualState, jsonTypeInfo);
        return new DscTestResponse<TState>
        {
            DesiredState = desiredState!,
            ActualState = actualState!,
            InDesiredState = InDesiredState,
            DifferingProperties = DifferingProperties
        };
    }

    /// <inheritdoc/>
    public bool Equals(DscTestResponse? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && DscEquality.JsonElementEquals(DesiredState, other.DesiredState)
            && DscEquality.JsonElementEquals(ActualState, other.ActualState)
            && InDesiredState == other.InDesiredState
            && DscEquality.SequenceEquals(DifferingProperties, other.DifferingProperties);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            DscEquality.GetJsonElementHashCode(DesiredState),
            DscEquality.GetJsonElementHashCode(ActualState),
            InDesiredState,
            DscEquality.GetSequenceHashCode(DifferingProperties));
    }
}