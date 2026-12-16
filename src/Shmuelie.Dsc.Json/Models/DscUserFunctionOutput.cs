using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the output contract of a user-defined configuration function.
/// </summary>
public sealed record DscUserFunctionOutput
{
    /// <summary>
    /// Gets the return data type.
    /// </summary>
    [JsonPropertyName("type")]
    public required DscDataType Type { get; init; }

    /// <summary>
    /// Gets the return expression string.
    /// </summary>
    [JsonPropertyName("value")]
    public required string Value { get; init; }
}