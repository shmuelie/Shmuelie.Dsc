using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.WindowsDeveloper;

/// <summary>
/// Identifies whether a <c>Microsoft.Windows.Developer</c> toggle setting should be present or absent.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<WindowsDeveloperEnsure>))]
public enum WindowsDeveloperEnsure
{
    /// <summary>
    /// Enable the setting (<c>Present</c>).
    /// </summary>
    [JsonStringEnumMemberName("Present")]
    Present,

    /// <summary>
    /// Disable the setting (<c>Absent</c>).
    /// </summary>
    [JsonStringEnumMemberName("Absent")]
    Absent
}

/// <summary>
/// Identifies whether a Windows File Explorer visual option should be shown or hidden.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<WindowsExplorerVisibility>))]
public enum WindowsExplorerVisibility
{
    /// <summary>
    /// Show the option (<c>Show</c>).
    /// </summary>
    [JsonStringEnumMemberName("Show")]
    Show,

    /// <summary>
    /// Hide the option (<c>Hide</c>).
    /// </summary>
    [JsonStringEnumMemberName("Hide")]
    Hide
}

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows.Developer/DeveloperMode</c> resource instance.
/// </summary>
public sealed record DeveloperModeProperties
{
    /// <summary>
    /// Gets whether Windows Developer Mode should be <see cref="WindowsDeveloperEnsure.Present"/> or <see cref="WindowsDeveloperEnsure.Absent"/>.
    /// </summary>
    [JsonPropertyName("Ensure")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsDeveloperEnsure? Ensure { get; init; }
}

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows.Developer/EnableDarkMode</c> resource instance.
/// </summary>
public sealed record EnableDarkModeProperties
{
    /// <summary>
    /// Gets whether Windows Dark Mode should be <see cref="WindowsDeveloperEnsure.Present"/> or <see cref="WindowsDeveloperEnsure.Absent"/>.
    /// </summary>
    [JsonPropertyName("Ensure")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsDeveloperEnsure? Ensure { get; init; }

    /// <summary>
    /// Gets a value indicating whether to restart Windows Explorer after changing the theme, if specified.
    /// </summary>
    [JsonPropertyName("RestartExplorer")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? RestartExplorer { get; init; }
}

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows.Developer/ShowSecondsInClock</c> resource instance.
/// </summary>
public sealed record ShowSecondsInClockProperties
{
    /// <summary>
    /// Gets whether seconds in the taskbar clock should be <see cref="WindowsDeveloperEnsure.Present"/> or <see cref="WindowsDeveloperEnsure.Absent"/>.
    /// </summary>
    [JsonPropertyName("Ensure")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsDeveloperEnsure? Ensure { get; init; }
}

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows.Developer/WindowsExplorer</c> resource instance.
/// </summary>
public sealed record WindowsExplorerProperties
{
    /// <summary>
    /// Gets whether known file name extensions should be shown or hidden, if specified.
    /// </summary>
    [JsonPropertyName("FileExtensions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsExplorerVisibility? FileExtensions { get; init; }

    /// <summary>
    /// Gets whether hidden files and folders should be shown or hidden, if specified.
    /// </summary>
    [JsonPropertyName("HiddenFiles")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsExplorerVisibility? HiddenFiles { get; init; }

    /// <summary>
    /// Gets whether item selection check boxes should be shown or hidden, if specified.
    /// </summary>
    [JsonPropertyName("ItemCheckBoxes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsExplorerVisibility? ItemCheckBoxes { get; init; }

    /// <summary>
    /// Gets a value indicating whether to restart Windows Explorer after updating settings, if specified.
    /// </summary>
    [JsonPropertyName("RestartExplorer")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? RestartExplorer { get; init; }
}