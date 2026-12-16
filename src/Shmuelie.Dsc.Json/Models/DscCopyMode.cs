using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies the execution mode for a DSC <c>copy</c> loop.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscCopyMode>))]
public enum DscCopyMode
{
    /// <summary>
    /// Sequential execution (<c>serial</c>).
    /// </summary>
    [JsonStringEnumMemberName("serial")]
    Serial,

    /// <summary>
    /// Concurrent execution (<c>parallel</c>).
    /// </summary>
    [JsonStringEnumMemberName("parallel")]
    Parallel
}