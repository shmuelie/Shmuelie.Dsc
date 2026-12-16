using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a DSC <c>copy</c> loop specification on a resource or output.
/// </summary>
public sealed record DscCopy
{
    /// <summary>
    /// Gets the copy loop name.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the iteration count as an integer or expression JSON value.
    /// </summary>
    [JsonPropertyName("count")]
    public required JsonElement Count { get; init; }

    /// <summary>
    /// Gets the optional execution mode (<c>serial</c> or <c>parallel</c>).
    /// </summary>
    [JsonPropertyName("mode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscCopyMode? Mode { get; init; }

    /// <summary>
    /// Gets the optional batch size for parallel copy execution as an integer or expression JSON value.
    /// </summary>
    [JsonPropertyName("batchSize")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? BatchSize { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscCopy? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(Name, other.Name, StringComparison.Ordinal)
            && DscEquality.JsonElementEquals(Count, other.Count)
            && Mode == other.Mode
            && DscEquality.NullableJsonElementEquals(BatchSize, other.BatchSize);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            DscEquality.GetJsonElementHashCode(Count),
            Mode,
            DscEquality.GetNullableJsonElementHashCode(BatchSize));
    }
}