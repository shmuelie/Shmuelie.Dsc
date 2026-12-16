using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents configuration-level <c>directives</c> controlling discovery, security context, and DSC version.
/// </summary>
public sealed record DscConfigurationDirectives
{
    /// <summary>
    /// Gets the resource discovery mode, if specified.
    /// </summary>
    [JsonPropertyName("resourceDiscovery")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceDiscoveryMode? ResourceDiscovery { get; init; }

    /// <summary>
    /// Gets the required security context, if specified.
    /// </summary>
    [JsonPropertyName("securityContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscSecurityContextKind? SecurityContext { get; init; }

    /// <summary>
    /// Gets the required DSC semantic version constraint, if specified.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; init; }
}