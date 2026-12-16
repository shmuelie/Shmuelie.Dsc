using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Specifies the return payload format emitted by a resource <c>set</c> or <c>test</c> method.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscReturnKind>))]
public enum DscReturnKind
{
    /// <summary>
    /// The resource returns only its state JSON.
    /// </summary>
    [JsonStringEnumMemberName("state")]
    State,

    /// <summary>
    /// The resource returns its state JSON followed by a diff array of property names.
    /// </summary>
    [JsonStringEnumMemberName("stateAndDiff")]
    StateAndDiff
}