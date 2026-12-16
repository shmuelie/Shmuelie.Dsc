using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.PSResourceGet;

/// <summary>
/// Represents a PowerShell module or script entry in <see cref="PSResourceListProperties.Resources"/>.
/// </summary>
public sealed record PSResourceEntry
{
    /// <summary>
    /// Gets the name of the PowerShell resource.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the version or NuGet version range of the resource, if specified.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets the installation scope of the resource, if specified.
    /// </summary>
    [JsonPropertyName("scope")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PSResourceScope? Scope { get; init; }

    /// <summary>
    /// Gets a value indicating whether prerelease versions may be installed.
    /// </summary>
    [JsonPropertyName("preRelease")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? PreRelease { get; init; }

    /// <summary>
    /// Gets a value indicating whether the resource should exist (<see langword="true"/>) or be removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }
}