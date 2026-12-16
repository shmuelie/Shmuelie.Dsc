using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a typed output declaration in a DSC configuration document.
/// </summary>
public sealed record DscOutput
{
    /// <summary>
    /// Gets the optional condition controlling whether this output is evaluated.
    /// </summary>
    [JsonPropertyName("condition")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Condition { get; init; }

    /// <summary>
    /// Gets the output data type.
    /// </summary>
    [JsonPropertyName("type")]
    public required DscDataType Type { get; init; }

    /// <summary>
    /// Gets the output expression string when not generated via <see cref="Copy"/>.
    /// </summary>
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Value { get; init; }

    /// <summary>
    /// Gets the optional copy-loop specification for generating array outputs.
    /// </summary>
    [JsonPropertyName("copy")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscCopy? Copy { get; init; }
}