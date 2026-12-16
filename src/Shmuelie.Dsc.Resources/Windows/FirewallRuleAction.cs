using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Identifies the action taken by a Windows Firewall rule in <c>Microsoft.Windows/FirewallRuleList</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<FirewallRuleAction>))]
public enum FirewallRuleAction
{
    /// <summary>
    /// Allow matching traffic (<c>Allow</c>).
    /// </summary>
    [JsonStringEnumMemberName("Allow")]
    Allow,

    /// <summary>
    /// Block matching traffic (<c>Block</c>).
    /// </summary>
    [JsonStringEnumMemberName("Block")]
    Block
}