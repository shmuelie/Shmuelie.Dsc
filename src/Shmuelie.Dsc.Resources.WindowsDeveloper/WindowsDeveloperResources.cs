using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.WindowsDeveloper;

/// <summary>
/// Represents a <c>Microsoft.Windows.Developer/DeveloperMode</c> resource instance.
/// </summary>
public sealed record DeveloperModeResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for Windows Developer Mode.
    /// </summary>
    public const string ResourceType = "Microsoft.Windows.Developer/DeveloperMode";

    /// <summary>
    /// Initializes a new instance of the <see cref="DeveloperModeResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public DeveloperModeResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the Developer Mode properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DeveloperModeProperties? Properties { get; init; }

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
            : JsonSerializer.SerializeToElement(Properties, WindowsDeveloperResourcesJsonSerializerContext.Default.DeveloperModeProperties);
    }
}

/// <summary>
/// Represents a <c>Microsoft.Windows.Developer/EnableDarkMode</c> resource instance.
/// </summary>
public sealed record EnableDarkModeResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for Windows Dark Mode.
    /// </summary>
    public const string ResourceType = "Microsoft.Windows.Developer/EnableDarkMode";

    /// <summary>
    /// Initializes a new instance of the <see cref="EnableDarkModeResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public EnableDarkModeResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the Dark Mode properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EnableDarkModeProperties? Properties { get; init; }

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
            : JsonSerializer.SerializeToElement(Properties, WindowsDeveloperResourcesJsonSerializerContext.Default.EnableDarkModeProperties);
    }
}

/// <summary>
/// Represents a <c>Microsoft.Windows.Developer/ShowSecondsInClock</c> resource instance.
/// </summary>
public sealed record ShowSecondsInClockResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for taskbar clock seconds.
    /// </summary>
    public const string ResourceType = "Microsoft.Windows.Developer/ShowSecondsInClock";

    /// <summary>
    /// Initializes a new instance of the <see cref="ShowSecondsInClockResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public ShowSecondsInClockResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the taskbar clock properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShowSecondsInClockProperties? Properties { get; init; }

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
            : JsonSerializer.SerializeToElement(Properties, WindowsDeveloperResourcesJsonSerializerContext.Default.ShowSecondsInClockProperties);
    }
}

/// <summary>
/// Represents a <c>Microsoft.Windows.Developer/WindowsExplorer</c> resource instance.
/// </summary>
public sealed record WindowsExplorerResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for Windows File Explorer settings.
    /// </summary>
    public const string ResourceType = "Microsoft.Windows.Developer/WindowsExplorer";

    /// <summary>
    /// Initializes a new instance of the <see cref="WindowsExplorerResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public WindowsExplorerResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the File Explorer properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsExplorerProperties? Properties { get; init; }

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
            : JsonSerializer.SerializeToElement(Properties, WindowsDeveloperResourcesJsonSerializerContext.Default.WindowsExplorerProperties);
    }
}