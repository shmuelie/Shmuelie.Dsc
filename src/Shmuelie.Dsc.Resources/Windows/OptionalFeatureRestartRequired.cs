using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Identifies whether a restart is required for an optional feature change in <c>Microsoft.Windows/OptionalFeatureList</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<OptionalFeatureRestartRequired>))]
public enum OptionalFeatureRestartRequired
{
    /// <summary>
    /// No restart is required (<c>No</c>).
    /// </summary>
    [JsonStringEnumMemberName("No")]
    No,

    /// <summary>
    /// A restart may be required (<c>Possible</c>).
    /// </summary>
    [JsonStringEnumMemberName("Possible")]
    Possible,

    /// <summary>
    /// A restart is required (<c>Required</c>).
    /// </summary>
    [JsonStringEnumMemberName("Required")]
    Required
}