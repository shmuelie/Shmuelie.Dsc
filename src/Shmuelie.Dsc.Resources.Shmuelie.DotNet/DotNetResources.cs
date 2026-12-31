using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.DotNet;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DotNet/DotNetTool</c> resource instance.
/// </summary>
public sealed record DotNetToolResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for .NET CLI tools.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DotNet/DotNetTool";

    /// <summary>Initializes a new instance of the <see cref="DotNetToolResource"/> record.</summary>
    [SetsRequiredMembers]
    public DotNetToolResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the .NET tool properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DotNetToolProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDotNetResourcesJsonSerializerContext.Default.DotNetToolProperties);
    }
}