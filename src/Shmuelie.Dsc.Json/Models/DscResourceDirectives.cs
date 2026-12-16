using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents resource-level <c>directives</c> controlling adapter selection and security context.
/// </summary>
public sealed record DscResourceDirectives
{
    /// <summary>
    /// Gets the required adapter resource type name, if specified.
    /// </summary>
    [JsonPropertyName("requireAdapter")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RequireAdapter { get; init; }

    /// <summary>
    /// Gets the required security context, if specified.
    /// </summary>
    [JsonPropertyName("securityContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscSecurityContextKind? SecurityContext { get; init; }
}