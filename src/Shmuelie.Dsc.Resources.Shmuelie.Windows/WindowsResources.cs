using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Windows;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Windows/RegistryJsonString</c> resource instance.
/// </summary>
public sealed record RegistryJsonStringResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Windows registry JSON strings.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Windows/RegistryJsonString";

    /// <summary>Initializes a new instance of the <see cref="RegistryJsonStringResource"/> record.</summary>
    [SetsRequiredMembers]
    public RegistryJsonStringResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the registry JSON string properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RegistryJsonStringProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Windows/ScheduledTask</c> resource instance.
/// </summary>
public sealed record ScheduledTaskResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Windows scheduled tasks.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Windows/ScheduledTask";

    /// <summary>Initializes a new instance of the <see cref="ScheduledTaskResource"/> record.</summary>
    [SetsRequiredMembers]
    public ScheduledTaskResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the scheduled task properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScheduledTaskProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Windows/LocalGroupMember</c> resource instance.
/// </summary>
public sealed record LocalGroupMemberResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for local Windows group members.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Windows/LocalGroupMember";

    /// <summary>Initializes a new instance of the <see cref="LocalGroupMemberResource"/> record.</summary>
    [SetsRequiredMembers]
    public LocalGroupMemberResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the local group member properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LocalGroupMemberProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Windows/VsSettings</c> resource instance.
/// </summary>
public sealed record VsSettingsResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Visual Studio settings import.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Windows/VsSettings";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieWindowsResourcesJsonSerializerContext.Default.VsSettingsProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Windows/EnvironmentPath</c> resource instance.
/// </summary>
public sealed record EnvironmentPathResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Windows Machine/User PATH entries.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Windows/EnvironmentPath";

    /// <summary>Initializes a new instance of the <see cref="EnvironmentPathResource"/> record.</summary>
    [SetsRequiredMembers]
    public EnvironmentPathResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the environment PATH entry properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EnvironmentPathProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Windows/DevDriveFilters</c> resource instance.
/// </summary>
public sealed record DevDriveFiltersResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Windows Dev Drive filesystem filters.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Windows/DevDriveFilters";

    /// <summary>Initializes a new instance of the <see cref="DevDriveFiltersResource"/> record.</summary>
    [SetsRequiredMembers]
    public DevDriveFiltersResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Dev Drive filter properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DevDriveFiltersProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveFiltersProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Windows/VsExtension</c> resource instance.
/// </summary>
public sealed record VsExtensionResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Visual Studio VSIX extensions.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Windows/VsExtension";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieWindowsResourcesJsonSerializerContext.Default.VsExtensionProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Windows/VsComponents</c> resource instance.
/// </summary>
public sealed record VsComponentsResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Visual Studio components.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Windows/VsComponents";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieWindowsResourcesJsonSerializerContext.Default.VsComponentsProperties);
    }
}