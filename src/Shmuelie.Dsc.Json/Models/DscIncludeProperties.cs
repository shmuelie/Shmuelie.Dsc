using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the input properties of a <c>Microsoft.DSC/Include</c> resource instance.
/// </summary>
public sealed record DscIncludeProperties
{
    /// <summary>
    /// Gets the path to the configuration file to include, if specified.
    /// </summary>
    [JsonPropertyName("configurationFile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConfigurationFile { get; init; }

    /// <summary>
    /// Gets the inline configuration content to include, if specified.
    /// </summary>
    [JsonPropertyName("configurationContent")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConfigurationContent { get; init; }

    /// <summary>
    /// Gets the path to the parameters file passed to the included configuration, if specified.
    /// </summary>
    [JsonPropertyName("parametersFile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ParametersFile { get; init; }

    /// <summary>
    /// Gets the inline parameters content passed to the included configuration, if specified.
    /// </summary>
    [JsonPropertyName("parametersContent")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ParametersContent { get; init; }
}