using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.WinGet;

/// <summary>
/// Represents the properties of a <c>Microsoft.WinGet/Package</c> resource instance.
/// </summary>
public sealed record WinGetPackageProperties
{
    /// <summary>
    /// Gets the WinGet package identifier.
    /// </summary>
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    /// <summary>
    /// Gets the WinGet package source name, if specified.
    /// </summary>
    [JsonPropertyName("source")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Source { get; init; }

    /// <summary>
    /// Gets the target package version, if specified.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets a value indicating whether the latest available version should be installed.
    /// </summary>
    [JsonPropertyName("useLatest")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? UseLatest { get; init; }

    /// <summary>
    /// Gets the installer interaction mode, if specified.
    /// </summary>
    [JsonPropertyName("installMode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WinGetInstallMode? InstallMode { get; init; }

    /// <summary>
    /// Gets the package matching mode, if specified.
    /// </summary>
    [JsonPropertyName("matchOption")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WinGetMatchOption? MatchOption { get; init; }

    /// <summary>
    /// Gets a value indicating whether package and source agreements are accepted automatically.
    /// </summary>
    [JsonPropertyName("acceptAgreements")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AcceptAgreements { get; init; }

    /// <summary>
    /// Gets a value indicating whether the package should exist (<see langword="true"/>) or be uninstalled (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the observed desired-state flag returned by <c>test</c> operations, if present.
    /// </summary>
    [JsonPropertyName("_inDesiredState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? InDesiredState { get; init; }
}