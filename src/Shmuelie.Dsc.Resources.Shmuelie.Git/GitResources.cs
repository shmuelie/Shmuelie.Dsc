using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Git;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Git/GitRepository</c> resource instance.
/// </summary>
public sealed record GitRepositoryResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for declarative Git repository checkouts.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Git/GitRepository";

    /// <summary>Initializes a new instance of the <see cref="GitRepositoryResource"/> record.</summary>
    [SetsRequiredMembers]
    public GitRepositoryResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Git repository properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GitRepositoryProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieGitResourcesJsonSerializerContext.Default.GitRepositoryProperties);
    }
}