using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies the DSC execution mode.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscExecutionKind>))]
public enum DscExecutionKind
{
    /// <summary>
    /// Live execution (<c>actual</c>).
    /// </summary>
    [JsonStringEnumMemberName("actual")]
    Actual,

    /// <summary>
    /// Simulated execution (<c>whatIf</c>).
    /// </summary>
    [JsonStringEnumMemberName("whatIf")]
    WhatIf
}