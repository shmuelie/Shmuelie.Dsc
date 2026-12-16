using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Identifies a Windows Firewall network interface type in <c>Microsoft.Windows/FirewallRuleList</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<FirewallInterfaceType>))]
public enum FirewallInterfaceType
{
    /// <summary>
    /// Remote access connections (<c>RemoteAccess</c>).
    /// </summary>
    [JsonStringEnumMemberName("RemoteAccess")]
    RemoteAccess,

    /// <summary>
    /// Wireless network connections (<c>Wireless</c>).
    /// </summary>
    [JsonStringEnumMemberName("Wireless")]
    Wireless,

    /// <summary>
    /// Local area network connections (<c>Lan</c>).
    /// </summary>
    [JsonStringEnumMemberName("Lan")]
    Lan,

    /// <summary>
    /// All interface types (<c>All</c>).
    /// </summary>
    [JsonStringEnumMemberName("All")]
    All
}