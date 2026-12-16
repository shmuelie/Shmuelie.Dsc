using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Identifies the start type of a Windows service managed by <c>Microsoft.Windows/Service</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ServiceStartType>))]
public enum ServiceStartType
{
    /// <summary>
    /// Starts automatically at system startup (<c>Automatic</c>).
    /// </summary>
    [JsonStringEnumMemberName("Automatic")]
    Automatic,

    /// <summary>
    /// Starts automatically after other auto-start services initialize (<c>AutomaticDelayedStart</c>).
    /// </summary>
    [JsonStringEnumMemberName("AutomaticDelayedStart")]
    AutomaticDelayedStart,

    /// <summary>
    /// Starts only when explicitly requested (<c>Manual</c>).
    /// </summary>
    [JsonStringEnumMemberName("Manual")]
    Manual,

    /// <summary>
    /// The service cannot be started (<c>Disabled</c>).
    /// </summary>
    [JsonStringEnumMemberName("Disabled")]
    Disabled
}