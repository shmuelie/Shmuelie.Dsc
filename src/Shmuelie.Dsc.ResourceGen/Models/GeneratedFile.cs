using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.ResourceGen.Models;

/// <summary>
/// Represents a single generated C# file path and its source text.
/// </summary>
/// <param name="RelativePath">The relative path using forward slashes or OS path separators.</param>
/// <param name="Content">The generated C# source text.</param>
public sealed record GeneratedFile(
    [property: JsonPropertyName("relativePath")] string RelativePath,
    [property: JsonPropertyName("content")] string Content);

/// <summary>
/// Represents the JSON stdout payload produced when <see cref="StdoutOutputFormat.Json"/> is selected.
/// </summary>
/// <param name="Files">The generated files.</param>
public sealed record StdoutJsonBundle(
    [property: JsonPropertyName("files")] IReadOnlyList<GeneratedFile> Files);
