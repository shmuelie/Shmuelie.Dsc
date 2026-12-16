using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a single firewall rule entry inside <see cref="FirewallRuleListProperties"/>.
/// </summary>
public sealed record FirewallRule
{
    /// <summary>
    /// Gets the Windows Firewall rule name (or wildcard filter during export), if specified.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>
    /// Gets a value indicating whether the firewall rule exists or should be removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the human-readable description of the firewall rule, if specified.
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    /// <summary>
    /// Gets the fully qualified application executable path, if specified.
    /// </summary>
    [JsonPropertyName("applicationName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ApplicationName { get; init; }

    /// <summary>
    /// Gets the Windows service short name, if specified.
    /// </summary>
    [JsonPropertyName("serviceName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ServiceName { get; init; }

    /// <summary>
    /// Gets the IANA IP protocol number (<c>0..256</c>), if specified.
    /// </summary>
    [JsonPropertyName("protocol")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Protocol { get; init; }

    /// <summary>
    /// Gets the comma-separated local port list or ranges, if specified.
    /// </summary>
    [JsonPropertyName("localPorts")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LocalPorts { get; init; }

    /// <summary>
    /// Gets the comma-separated remote port list or ranges, if specified.
    /// </summary>
    [JsonPropertyName("remotePorts")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RemotePorts { get; init; }

    /// <summary>
    /// Gets the comma-separated local IP addresses or CIDR subnets, if specified.
    /// </summary>
    [JsonPropertyName("localAddresses")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LocalAddresses { get; init; }

    /// <summary>
    /// Gets the comma-separated remote IP addresses or CIDR subnets, if specified.
    /// </summary>
    [JsonPropertyName("remoteAddresses")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RemoteAddresses { get; init; }

    /// <summary>
    /// Gets the network traffic direction, if specified.
    /// </summary>
    [JsonPropertyName("direction")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FirewallRuleDirection? Direction { get; init; }

    /// <summary>
    /// Gets the firewall action taken for matching traffic, if specified.
    /// </summary>
    [JsonPropertyName("action")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FirewallRuleAction? Action { get; init; }

    /// <summary>
    /// Gets a value indicating whether the firewall rule is enabled, if specified.
    /// </summary>
    [JsonPropertyName("enabled")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Enabled { get; init; }

    /// <summary>
    /// Gets the network location profiles for which the rule applies, if specified.
    /// </summary>
    [JsonPropertyName("profiles")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FirewallProfile>? Profiles { get; init; }

    /// <summary>
    /// Gets the grouping name associating the rule with an application or feature group, if specified.
    /// </summary>
    [JsonPropertyName("grouping")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Grouping { get; init; }

    /// <summary>
    /// Gets the network interface types for which the rule applies, if specified.
    /// </summary>
    [JsonPropertyName("interfaceTypes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FirewallInterfaceType>? InterfaceTypes { get; init; }

    /// <summary>
    /// Gets a value indicating whether edge traversal is enabled, if specified.
    /// </summary>
    [JsonPropertyName("edgeTraversal")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? EdgeTraversal { get; init; }

    /// <inheritdoc/>
    public bool Equals(FirewallRule? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(Name, other.Name, StringComparison.Ordinal)
            && Exist == other.Exist
            && string.Equals(Description, other.Description, StringComparison.Ordinal)
            && string.Equals(ApplicationName, other.ApplicationName, StringComparison.Ordinal)
            && string.Equals(ServiceName, other.ServiceName, StringComparison.Ordinal)
            && Protocol == other.Protocol
            && string.Equals(LocalPorts, other.LocalPorts, StringComparison.Ordinal)
            && string.Equals(RemotePorts, other.RemotePorts, StringComparison.Ordinal)
            && string.Equals(LocalAddresses, other.LocalAddresses, StringComparison.Ordinal)
            && string.Equals(RemoteAddresses, other.RemoteAddresses, StringComparison.Ordinal)
            && Direction == other.Direction
            && Action == other.Action
            && Enabled == other.Enabled
            && DscEquality.SequenceEquals(Profiles, other.Profiles)
            && string.Equals(Grouping, other.Grouping, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(InterfaceTypes, other.InterfaceTypes)
            && EdgeTraversal == other.EdgeTraversal;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(Exist);
        hash.Add(Description, StringComparer.Ordinal);
        hash.Add(ApplicationName, StringComparer.Ordinal);
        hash.Add(ServiceName, StringComparer.Ordinal);
        hash.Add(Protocol);
        hash.Add(LocalPorts, StringComparer.Ordinal);
        hash.Add(RemotePorts, StringComparer.Ordinal);
        hash.Add(LocalAddresses, StringComparer.Ordinal);
        hash.Add(RemoteAddresses, StringComparer.Ordinal);
        hash.Add(Direction);
        hash.Add(Action);
        hash.Add(Enabled);
        hash.Add(DscEquality.GetSequenceHashCode(Profiles));
        hash.Add(Grouping, StringComparer.Ordinal);
        hash.Add(DscEquality.GetSequenceHashCode(InterfaceTypes));
        hash.Add(EdgeTraversal);
        return hash.ToHashCode();
    }
}