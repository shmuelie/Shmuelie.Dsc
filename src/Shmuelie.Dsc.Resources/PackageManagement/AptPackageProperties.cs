using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.PackageManagement;

/// <summary>
/// Represents the properties of a <c>DSC.PackageManagement/Apt</c> resource instance.
/// </summary>
public sealed record AptPackageProperties
{
    /// <summary>
    /// Gets the name of the APT package to query or install.
    /// </summary>
    [JsonPropertyName("packageName")]
    public required string PackageName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the package should or does exist.
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the package version string, if specified.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets the read-only package source returned by <c>get</c>, if present.
    /// </summary>
    [JsonPropertyName("source")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Source { get; init; }
}