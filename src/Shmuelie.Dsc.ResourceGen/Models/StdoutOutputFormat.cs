using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.ResourceGen.Models;

/// <summary>
/// Controls the format written to standard output when generating code without a target directory.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<StdoutOutputFormat>))]
public enum StdoutOutputFormat
{
    /// <summary>
    /// Writes a single combined C# compilation unit directly to standard output.
    /// </summary>
    [JsonStringEnumMemberName("csharp")]
    CSharp,

    /// <summary>
    /// Writes a JSON document containing relative file paths and generated contents to standard output.
    /// </summary>
    [JsonStringEnumMemberName("json")]
    Json
}
