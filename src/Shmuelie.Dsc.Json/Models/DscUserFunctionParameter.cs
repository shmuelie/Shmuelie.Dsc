using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a single parameter of a user-defined configuration function.
/// </summary>
public sealed record DscUserFunctionParameter
{
    /// <summary>
    /// Gets the parameter name.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the parameter data type.
    /// </summary>
    [JsonPropertyName("type")]
    public required DscDataType Type { get; init; }
}