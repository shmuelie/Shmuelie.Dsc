using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.WinGet;

/// <summary>
/// Identifies the installer UI mode for <c>Microsoft.WinGet/Package</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<WinGetInstallMode>))]
public enum WinGetInstallMode
{
    /// <summary>
    /// Default installer behavior (<c>default</c>).
    /// </summary>
    [JsonStringEnumMemberName("default")]
    Default,

    /// <summary>
    /// Silent unattended installation (<c>silent</c>).
    /// </summary>
    [JsonStringEnumMemberName("silent")]
    Silent,

    /// <summary>
    /// Interactive installation (<c>interactive</c>).
    /// </summary>
    [JsonStringEnumMemberName("interactive")]
    Interactive
}