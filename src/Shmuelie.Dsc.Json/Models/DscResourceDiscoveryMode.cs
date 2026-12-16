using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies when DSC discovers resources during configuration processing.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscResourceDiscoveryMode>))]
public enum DscResourceDiscoveryMode
{
    /// <summary>
    /// Discover resources before deployment (<c>preDeployment</c>).
    /// </summary>
    [JsonStringEnumMemberName("preDeployment")]
    PreDeployment,

    /// <summary>
    /// Discover resources during deployment (<c>duringDeployment</c>).
    /// </summary>
    [JsonStringEnumMemberName("duringDeployment")]
    DuringDeployment
}