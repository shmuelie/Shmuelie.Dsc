using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Base record for resource instances inside a DSC configuration document.
/// </summary>
public abstract record DscConfigurationResourceBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DscConfigurationResourceBase"/> record.
    /// </summary>
    protected DscConfigurationResourceBase()
    {
    }

    /// <summary>
    /// Gets the fully qualified DSC resource type name.
    /// </summary>
    [JsonPropertyName("type")]
    [JsonRequired]
    public required string Type { get; init; }

    /// <summary>
    /// Gets the friendly instance name of the resource, if present.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>
    /// Gets the optional resource version requirement expression.
    /// </summary>
    [JsonPropertyName("requireVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RequireVersion { get; init; }

    /// <summary>
    /// Gets the optional condition expression controlling whether the resource executes.
    /// </summary>
    [JsonPropertyName("condition")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Condition { get; init; }

    /// <summary>
    /// Gets the optional list of resource dependencies declared via <c>dependsOn</c>.
    /// </summary>
    [JsonPropertyName("dependsOn")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? DependsOn { get; init; }

    /// <summary>
    /// Gets the resource-level execution directives, if present.
    /// </summary>
    [JsonPropertyName("directives")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceDirectives? Directives { get; init; }

    /// <summary>
    /// Gets top-level execution information emitted for this resource, if present.
    /// </summary>
    [JsonPropertyName("executionInformation")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscExecutionInformation? ExecutionInformation { get; init; }

    /// <summary>
    /// Gets the copy-loop specification, if present.
    /// </summary>
    [JsonPropertyName("copy")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscCopy? Copy { get; init; }

    /// <summary>
    /// Deserializes the resource <c>properties</c> payload into <typeparamref name="TProperties"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TProperties">The target strongly-typed resource properties type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TProperties"/>.</param>
    /// <returns>The deserialized properties object, or <see langword="default"/> when <c>properties</c> is absent or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public TProperties? GetProperties<TProperties>(JsonTypeInfo<TProperties> jsonTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (GetProperties() is not { } element || element.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return default;
        }

        return JsonSerializer.Deserialize(element, jsonTypeInfo);
    }

    /// <summary>
    /// Attempts to deserialize the resource <c>properties</c> payload into <typeparamref name="TProperties"/> using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    /// <typeparam name="TProperties">The target strongly-typed resource properties type.</typeparam>
    /// <param name="jsonTypeInfo">The source-generated <see cref="JsonTypeInfo{T}"/> for <typeparamref name="TProperties"/>.</param>
    /// <param name="properties">When this method returns <see langword="true"/>, contains the deserialized properties payload.</param>
    /// <returns><see langword="true"/> if <c>properties</c> was present; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    public bool TryGetProperties<TProperties>(JsonTypeInfo<TProperties> jsonTypeInfo, out TProperties? properties)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        if (GetProperties() is not { } element || element.ValueKind == JsonValueKind.Undefined)
        {
            properties = default;
            return false;
        }

        properties = JsonSerializer.Deserialize(element, jsonTypeInfo);
        return true;
    }

    /// <summary>
    /// Returns the resource <c>properties</c> payload as a <see cref="JsonElement"/> for inspection, if available.
    /// </summary>
    protected internal virtual JsonElement? GetProperties()
    {
        return null;
    }

    /// <summary>
    /// Gets the nested child resources as base resource nodes for inspection.
    /// </summary>
    protected internal virtual IReadOnlyList<DscConfigurationResourceBase>? GetResources()
    {
        return null;
    }

    /// <inheritdoc/>
    public virtual bool Equals(DscConfigurationResourceBase? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || EqualityContract != other.EqualityContract)
        {
            return false;
        }

        return string.Equals(Type, other.Type, StringComparison.Ordinal)
            && string.Equals(Name, other.Name, StringComparison.Ordinal)
            && string.Equals(RequireVersion, other.RequireVersion, StringComparison.Ordinal)
            && string.Equals(Condition, other.Condition, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(DependsOn, other.DependsOn)
            && EqualityComparer<DscResourceDirectives?>.Default.Equals(Directives, other.Directives)
            && EqualityComparer<DscExecutionInformation?>.Default.Equals(ExecutionInformation, other.ExecutionInformation)
            && EqualityComparer<DscCopy?>.Default.Equals(Copy, other.Copy);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(EqualityContract);
        hash.Add(Type, StringComparer.Ordinal);
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(RequireVersion, StringComparer.Ordinal);
        hash.Add(Condition, StringComparer.Ordinal);
        hash.Add(DscEquality.GetSequenceHashCode(DependsOn));
        hash.Add(Directives);
        hash.Add(ExecutionInformation);
        hash.Add(Copy);
        return hash.ToHashCode();
    }
}