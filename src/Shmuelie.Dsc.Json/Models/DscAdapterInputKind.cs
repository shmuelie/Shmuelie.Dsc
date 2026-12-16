using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Specifies how an adapter resource accepts configuration input from DSC.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscAdapterInputKind>))]
public enum DscAdapterInputKind
{
    /// <summary>
    /// The adapter accepts the full unprocessed configuration.
    /// </summary>
    [JsonStringEnumMemberName("full")]
    Full,

    /// <summary>
    /// The adapter accepts a sequence of adapted resources.
    /// </summary>
    [JsonStringEnumMemberName("sequence")]
    Sequence,

    /// <summary>
    /// The adapter accepts a single adapted resource at a time.
    /// </summary>
    [JsonStringEnumMemberName("single")]
    Single
}