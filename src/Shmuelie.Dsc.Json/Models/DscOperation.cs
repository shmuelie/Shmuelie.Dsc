using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies the DSC configuration operation.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscOperation>))]
public enum DscOperation
{
    /// <summary>
    /// The <c>get</c> operation.
    /// </summary>
    [JsonStringEnumMemberName("get")]
    Get,

    /// <summary>
    /// The <c>set</c> operation.
    /// </summary>
    [JsonStringEnumMemberName("set")]
    Set,

    /// <summary>
    /// The <c>test</c> operation.
    /// </summary>
    [JsonStringEnumMemberName("test")]
    Test,

    /// <summary>
    /// The <c>export</c> operation.
    /// </summary>
    [JsonStringEnumMemberName("export")]
    Export
}