namespace Shmuelie.Dsc.ResourceGen.Models;

/// <summary>
/// Resolved options controlling C# code generation for one or more DSC resource schemas.
/// </summary>
public sealed record GeneratorOptions
{
    /// <summary>
    /// Gets the root C# namespace for generated types.
    /// </summary>
    public string RootNamespace { get; init; } = "Shmuelie.Dsc.GeneratedResources";

    /// <summary>
    /// Gets the optional <c>JsonSerializerContext</c> class name; when <see langword="null"/>, no context class is emitted.
    /// </summary>
    public string? ContextName { get; init; }

    /// <summary>
    /// Gets the metadata type name attached to generated resource classes.
    /// </summary>
    public string MetadataType { get; init; } = "DscMetadata";

    /// <summary>
    /// Gets the output file organization layout.
    /// </summary>
    public OutputLayout Layout { get; init; } = OutputLayout.PerType;

    /// <summary>
    /// Gets a value indicating whether generated resource classes use <c>protected internal override</c> for <c>Shmuelie.Dsc.Json</c> friend assemblies.
    /// </summary>
    public bool FriendAssembly { get; init; }
}
