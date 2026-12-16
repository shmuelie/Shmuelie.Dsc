using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.ResourceGen.Models;

/// <summary>
/// Represents a batch configuration manifest listing DSC resource schemas and generation settings.
/// </summary>
public sealed record GeneratorManifest
{
    /// <summary>
    /// Gets the default root C# namespace used when CLI options do not override it.
    /// </summary>
    [JsonPropertyName("rootNamespace")]
    public string? RootNamespace { get; init; }

    /// <summary>
    /// Gets the optional <c>JsonSerializerContext</c> class name to emit.
    /// </summary>
    [JsonPropertyName("contextName")]
    public string? ContextName { get; init; }

    /// <summary>
    /// Gets the default metadata type name used for generated resource classes.
    /// </summary>
    [JsonPropertyName("metadataType")]
    public string? MetadataType { get; init; }

    /// <summary>
    /// Gets the default file output layout.
    /// </summary>
    [JsonPropertyName("layout")]
    public OutputLayout? Layout { get; init; }

    /// <summary>
    /// Gets a value indicating whether generated resources target a friend assembly of <c>Shmuelie.Dsc.Json</c>.
    /// </summary>
    [JsonPropertyName("friendAssembly")]
    public bool? FriendAssembly { get; init; }

    /// <summary>
    /// Gets the ordered list of resource entries to generate.
    /// </summary>
    [JsonPropertyName("resources")]
    public required IReadOnlyList<ManifestResourceEntry> Resources { get; init; }
}
