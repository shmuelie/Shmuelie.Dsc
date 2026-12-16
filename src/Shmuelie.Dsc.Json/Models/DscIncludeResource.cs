using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a built-in <c>Microsoft.DSC/Include</c> resource instance with typed <see cref="DscIncludeProperties"/>.
/// </summary>
public sealed record DscIncludeResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for an include resource.
    /// </summary>
    public const string ResourceType = "Microsoft.DSC/Include";

    /// <summary>
    /// Initializes a new instance of the <see cref="DscIncludeResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public DscIncludeResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the include properties specifying the referenced configuration and optional parameters.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscIncludeProperties? Properties { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this include resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected internal override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, DscJsonSerializerContext.Default.DscIncludeProperties);
    }
}