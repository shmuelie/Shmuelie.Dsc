using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Identifies the runtime state of a Windows service managed by <c>Microsoft.Windows/Service</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ServiceStatus>))]
public enum ServiceStatus
{
    /// <summary>
    /// The service is running (<c>Running</c>).
    /// </summary>
    [JsonStringEnumMemberName("Running")]
    Running,

    /// <summary>
    /// The service is stopped (<c>Stopped</c>).
    /// </summary>
    [JsonStringEnumMemberName("Stopped")]
    Stopped,

    /// <summary>
    /// The service is paused (<c>Paused</c>).
    /// </summary>
    [JsonStringEnumMemberName("Paused")]
    Paused,

    /// <summary>
    /// The service is starting (<c>StartPending</c>).
    /// </summary>
    [JsonStringEnumMemberName("StartPending")]
    StartPending,

    /// <summary>
    /// The service is stopping (<c>StopPending</c>).
    /// </summary>
    [JsonStringEnumMemberName("StopPending")]
    StopPending,

    /// <summary>
    /// The service pause is pending (<c>PausePending</c>).
    /// </summary>
    [JsonStringEnumMemberName("PausePending")]
    PausePending,

    /// <summary>
    /// The service continue is pending (<c>ContinuePending</c>).
    /// </summary>
    [JsonStringEnumMemberName("ContinuePending")]
    ContinuePending
}