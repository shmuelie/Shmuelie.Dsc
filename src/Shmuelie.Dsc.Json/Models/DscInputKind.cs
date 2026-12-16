using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Specifies how DSC passes input to a command-based resource method.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscInputKind>))]
public enum DscInputKind
{
    /// <summary>
    /// Input is passed via environment variables.
    /// </summary>
    [JsonStringEnumMemberName("env")]
    Env,

    /// <summary>
    /// Input is passed as JSON over standard input.
    /// </summary>
    [JsonStringEnumMemberName("stdin")]
    Stdin
}