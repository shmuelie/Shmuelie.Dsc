using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.VisualStudio/VsSettings</c> resource instance.
/// </summary>
public sealed record VsSettingsResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Visual Studio settings import.</summary>
    public const string ResourceType = "Shmuelie.Dsc.VisualStudio/VsSettings";

    /// <summary>Initializes a new instance of the <see cref="VsSettingsResource"/> record.</summary>
    [SetsRequiredMembers]
    public VsSettingsResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Visual Studio settings properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VsSettingsProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsSettingsProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.VisualStudio/VsExtension</c> resource instance.
/// </summary>
public sealed record VsExtensionResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Visual Studio VSIX extensions.</summary>
    public const string ResourceType = "Shmuelie.Dsc.VisualStudio/VsExtension";

    /// <summary>Initializes a new instance of the <see cref="VsExtensionResource"/> record.</summary>
    [SetsRequiredMembers]
    public VsExtensionResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Visual Studio extension properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VsExtensionProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.VisualStudio/VsComponents</c> resource instance.
/// </summary>
public sealed record VsComponentsResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Visual Studio components.</summary>
    public const string ResourceType = "Shmuelie.Dsc.VisualStudio/VsComponents";

    /// <summary>Initializes a new instance of the <see cref="VsComponentsResource"/> record.</summary>
    [SetsRequiredMembers]
    public VsComponentsResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Visual Studio components properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VsComponentsProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsComponentsProperties);
    }
}