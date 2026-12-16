using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Identifies the boot error-control policy of a Windows service managed by <c>Microsoft.Windows/Service</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ServiceErrorControl>))]
public enum ServiceErrorControl
{
    /// <summary>
    /// Errors are ignored and startup continues (<c>Ignore</c>).
    /// </summary>
    [JsonStringEnumMemberName("Ignore")]
    Ignore,

    /// <summary>
    /// Errors are logged and startup continues (<c>Normal</c>).
    /// </summary>
    [JsonStringEnumMemberName("Normal")]
    Normal,

    /// <summary>
    /// Errors trigger a restart with last-known-good configuration if not already active (<c>Severe</c>).
    /// </summary>
    [JsonStringEnumMemberName("Severe")]
    Severe,

    /// <summary>
    /// Errors fail startup if last-known-good configuration is already active (<c>Critical</c>).
    /// </summary>
    [JsonStringEnumMemberName("Critical")]
    Critical
}