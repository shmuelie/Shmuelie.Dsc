using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.OS;

/// <summary>
/// Represents the properties of a <c>Microsoft/OSInfo</c> resource instance.
/// </summary>
public sealed record OSInfoProperties
{
    /// <summary>
    /// Gets the unique schema identifier returned for the OSInfo instance data type, if present.
    /// </summary>
    [JsonPropertyName("$id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SchemaId { get; init; }

    /// <summary>
    /// Gets the read-only OSInfo instance name, if returned.
    /// </summary>
    [JsonPropertyName("_name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InstanceName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the resource was in the desired state during a <c>test</c> operation.
    /// </summary>
    [JsonPropertyName("_inDesiredState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? InDesiredState { get; init; }

    /// <summary>
    /// Gets the processor architecture reported by the operating system, if present.
    /// </summary>
    [JsonPropertyName("architecture")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Architecture { get; init; }

    /// <summary>
    /// Gets the operating system bitness (<c>32</c> or <c>64</c>), if present.
    /// </summary>
    [JsonPropertyName("bitness")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Bitness { get; init; }

    /// <summary>
    /// Gets the Linux distribution codename, if present.
    /// </summary>
    [JsonPropertyName("codename")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Codename { get; init; }

    /// <summary>
    /// Gets the Windows edition string, if present.
    /// </summary>
    [JsonPropertyName("edition")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Edition { get; init; }

    /// <summary>
    /// Gets the operating system family, if present.
    /// </summary>
    [JsonPropertyName("family")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OSFamily? Family { get; init; }

    /// <summary>
    /// Gets the operating system version or test comparison constraint string, if present.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; init; }
}