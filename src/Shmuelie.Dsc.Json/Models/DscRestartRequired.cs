using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a restart requirement emitted by a DSC resource operation.
/// </summary>
public sealed record DscRestartRequired
{
    /// <summary>
    /// Gets the system reboot target or reason, if a system restart is required.
    /// </summary>
    [JsonPropertyName("system")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? System { get; init; }

    /// <summary>
    /// Gets the service name requiring restart, if applicable.
    /// </summary>
    [JsonPropertyName("service")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Service { get; init; }

    /// <summary>
    /// Gets the process requiring restart, if applicable.
    /// </summary>
    [JsonPropertyName("process")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscRestartProcess? Process { get; init; }
}