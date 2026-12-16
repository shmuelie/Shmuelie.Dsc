using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a structured message emitted by a DSC resource during an operation.
/// </summary>
public sealed record DscResourceMessage
{
    /// <summary>
    /// Gets the resource instance name that emitted the message.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the fully qualified DSC resource type name.
    /// </summary>
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    /// <summary>
    /// Gets the message text.
    /// </summary>
    [JsonPropertyName("message")]
    public required string Message { get; init; }

    /// <summary>
    /// Gets the message severity level.
    /// </summary>
    [JsonPropertyName("level")]
    public required DscMessageLevel Level { get; init; }
}