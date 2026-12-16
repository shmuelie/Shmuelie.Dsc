using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.OS;

/// <summary>
/// Identifies the operating system family reported by <c>Microsoft/OSInfo</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<OSFamily>))]
public enum OSFamily
{
    /// <summary>
    /// Linux operating system (<c>Linux</c>).
    /// </summary>
    [JsonStringEnumMemberName("Linux")]
    Linux,

    /// <summary>
    /// macOS operating system (<c>macOS</c>).
    /// </summary>
    [JsonStringEnumMemberName("macOS")]
    MacOS,

    /// <summary>
    /// Windows operating system (<c>Windows</c>).
    /// </summary>
    [JsonStringEnumMemberName("Windows")]
    Windows
}