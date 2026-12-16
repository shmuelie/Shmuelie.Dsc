using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows/Registry</c> resource instance.
/// </summary>
public sealed record RegistryProperties
{
    /// <summary>
    /// Gets the registry key path (for example <c>HKLM\SOFTWARE\...</c>).
    /// </summary>
    [JsonPropertyName("keyPath")]
    public required string KeyPath { get; init; }

    /// <summary>
    /// Gets the optional registry value name.
    /// </summary>
    [JsonPropertyName("valueName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ValueName { get; init; }

    /// <summary>
    /// Gets the typed registry value data, if specified.
    /// </summary>
    [JsonPropertyName("valueData")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RegistryValueData? ValueData { get; init; }

    /// <summary>
    /// Gets the optional path to an offline registry hive file.
    /// </summary>
    [JsonPropertyName("registryFilePath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RegistryFilePath { get; init; }

    /// <summary>
    /// Gets a value indicating whether the registry key or value should or does exist.
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the read-only what-if metadata returned by the resource, if present.
    /// </summary>
    [JsonPropertyName("_metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RegistryWhatIfMetadata? ResourceMetadata { get; init; }
}