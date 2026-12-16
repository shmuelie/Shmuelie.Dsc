using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies the severity level of a diagnostic message emitted by a DSC resource.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscMessageLevel>))]
public enum DscMessageLevel
{
    /// <summary>
    /// Error severity (<c>error</c>).
    /// </summary>
    [JsonStringEnumMemberName("error")]
    Error,

    /// <summary>
    /// Warning severity (<c>warning</c>).
    /// </summary>
    [JsonStringEnumMemberName("warning")]
    Warning,

    /// <summary>
    /// Informational severity (<c>information</c>).
    /// </summary>
    [JsonStringEnumMemberName("information")]
    Information
}