using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Identifies a Windows Firewall network location profile in <c>Microsoft.Windows/FirewallRuleList</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<FirewallProfile>))]
public enum FirewallProfile
{
    /// <summary>
    /// Domain network profile (<c>Domain</c>).
    /// </summary>
    [JsonStringEnumMemberName("Domain")]
    Domain,

    /// <summary>
    /// Private network profile (<c>Private</c>).
    /// </summary>
    [JsonStringEnumMemberName("Private")]
    Private,

    /// <summary>
    /// Public network profile (<c>Public</c>).
    /// </summary>
    [JsonStringEnumMemberName("Public")]
    Public,

    /// <summary>
    /// All network profiles (<c>All</c>).
    /// </summary>
    [JsonStringEnumMemberName("All")]
    All
}