using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Identifies the DISM state of a Windows capability or optional feature.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DismFeatureState>))]
public enum DismFeatureState
{
    /// <summary>
    /// Not installed or disabled (<c>NotPresent</c>).
    /// </summary>
    [JsonStringEnumMemberName("NotPresent")]
    NotPresent,

    /// <summary>
    /// Removal is pending restart (<c>UninstallPending</c>).
    /// </summary>
    [JsonStringEnumMemberName("UninstallPending")]
    UninstallPending,

    /// <summary>
    /// Payload is staged on disk (<c>Staged</c>).
    /// </summary>
    [JsonStringEnumMemberName("Staged")]
    Staged,

    /// <summary>
    /// Feature has been removed (<c>Removed</c>).
    /// </summary>
    [JsonStringEnumMemberName("Removed")]
    Removed,

    /// <summary>
    /// Installed and operational (<c>Installed</c>).
    /// </summary>
    [JsonStringEnumMemberName("Installed")]
    Installed,

    /// <summary>
    /// Installation is pending restart (<c>InstallPending</c>).
    /// </summary>
    [JsonStringEnumMemberName("InstallPending")]
    InstallPending,

    /// <summary>
    /// Superseded by another component (<c>Superseded</c>).
    /// </summary>
    [JsonStringEnumMemberName("Superseded")]
    Superseded,

    /// <summary>
    /// Partially installed (<c>PartiallyInstalled</c>).
    /// </summary>
    [JsonStringEnumMemberName("PartiallyInstalled")]
    PartiallyInstalled
}