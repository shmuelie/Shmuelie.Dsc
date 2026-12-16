using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.ResourceGen.Models;

/// <summary>
/// Controls how generated C# types are organized into files when writing to a directory or JSON stdout bundle.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<OutputLayout>))]
public enum OutputLayout
{
    /// <summary>
    /// Emits each generated class, record, enum, and converter into its own source file.
    /// </summary>
    [JsonStringEnumMemberName("per-type")]
    PerType,

    /// <summary>
    /// Groups all generated types for a resource into a single source file.
    /// </summary>
    [JsonStringEnumMemberName("per-resource")]
    PerResource
}
