using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Git;

/// <summary>
/// Represents a <c>Microsoft.Git/Clone</c> resource instance.
/// </summary>
public sealed record GitCloneResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for Git repository clones.
    /// </summary>
    public const string ResourceType = "Microsoft.Git/Clone";

    /// <summary>
    /// Initializes a new instance of the <see cref="GitCloneResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public GitCloneResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the Git clone properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GitCloneProperties? Properties { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, GitResourcesJsonSerializerContext.Default.GitCloneProperties);
    }
}