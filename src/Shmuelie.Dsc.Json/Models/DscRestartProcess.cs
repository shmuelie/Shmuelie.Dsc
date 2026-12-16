using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies a process that must be restarted after a DSC configuration operation.
/// </summary>
public sealed record DscRestartProcess
{
    /// <summary>
    /// Gets the process name.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the unsigned 32-bit process ID.
    /// </summary>
    [JsonPropertyName("id")]
    public required uint Id { get; init; }
}