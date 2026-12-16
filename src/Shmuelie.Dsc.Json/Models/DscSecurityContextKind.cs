using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies the security context for a DSC configuration operation.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscSecurityContextKind>))]
public enum DscSecurityContextKind
{
    /// <summary>
    /// The caller's current security context (<c>current</c>).
    /// </summary>
    [JsonStringEnumMemberName("current")]
    Current,

    /// <summary>
    /// Elevated administrator context (<c>elevated</c>).
    /// </summary>
    [JsonStringEnumMemberName("elevated")]
    Elevated,

    /// <summary>
    /// Restricted non-elevated context (<c>restricted</c>).
    /// </summary>
    [JsonStringEnumMemberName("restricted")]
    Restricted
}