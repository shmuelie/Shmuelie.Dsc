using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Identifies the traffic direction of a Windows Firewall rule in <c>Microsoft.Windows/FirewallRuleList</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<FirewallRuleDirection>))]
public enum FirewallRuleDirection
{
    /// <summary>
    /// Inbound network traffic (<c>Inbound</c>).
    /// </summary>
    [JsonStringEnumMemberName("Inbound")]
    Inbound,

    /// <summary>
    /// Outbound network traffic (<c>Outbound</c>).
    /// </summary>
    [JsonStringEnumMemberName("Outbound")]
    Outbound
}