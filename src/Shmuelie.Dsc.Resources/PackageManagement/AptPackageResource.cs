using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.PackageManagement;

/// <summary>
/// Represents a built-in <c>DSC.PackageManagement/Apt</c> resource instance.
/// </summary>
public sealed record AptPackageResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for the APT package resource.
    /// </summary>
    public const string ResourceType = "DSC.PackageManagement/Apt";

    /// <summary>
    /// Initializes a new instance of the <see cref="AptPackageResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public AptPackageResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the APT package properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AptPackageProperties? Properties { get; init; }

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
            : JsonSerializer.SerializeToElement(Properties, DscBuiltinResourcesJsonSerializerContext.Default.AptPackageProperties);
    }
}