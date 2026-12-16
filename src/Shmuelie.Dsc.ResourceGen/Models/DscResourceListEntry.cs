using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.ResourceGen.Models;

/// <summary>
/// Represents a resource entry returned by <c>dsc resource list -o json</c>.
/// </summary>
internal sealed record DscResourceListEntry
{
    /// <summary>
    /// Gets the DSC resource type name.
    /// </summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>
    /// Gets the resource kind (for example, <c>resource</c>, <c>adapter</c>, or <c>importer</c>).
    /// </summary>
    [JsonPropertyName("kind")]
    public string? Kind { get; init; }
}
