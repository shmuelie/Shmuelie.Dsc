using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.PSResourceGet;

/// <summary>
/// Identifies the installation scope for a PowerShell resource entry in <c>Microsoft.PowerShell.PSResourceGet/PSResourceList</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PSResourceScope>))]
public enum PSResourceScope
{
    /// <summary>
    /// Install for the current user (<c>CurrentUser</c>).
    /// </summary>
    [JsonStringEnumMemberName("CurrentUser")]
    CurrentUser,

    /// <summary>
    /// Install for all users (<c>AllUsers</c>).
    /// </summary>
    [JsonStringEnumMemberName("AllUsers")]
    AllUsers
}