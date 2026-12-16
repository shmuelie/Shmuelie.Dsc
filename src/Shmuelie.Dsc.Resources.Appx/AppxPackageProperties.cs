using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Appx;

/// <summary>
/// Represents the properties of a <c>Microsoft.Appx/Package</c> resource instance.
/// </summary>
public sealed record AppxPackageProperties
{
    /// <summary>
    /// Gets the MSIX/Appx package family name, if specified.
    /// </summary>
    [JsonPropertyName("packageFamilyName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PackageFamilyName { get; init; }

    /// <summary>
    /// Gets the MSIX/Appx package name, if specified.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>
    /// Gets the file path or URI of the package to install, if specified.
    /// </summary>
    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Path { get; init; }

    /// <summary>
    /// Gets the package version string, if specified.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets a value indicating whether running package apps should be closed forcefully during deployment.
    /// </summary>
    [JsonPropertyName("forceApplicationShutdown")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ForceApplicationShutdown { get; init; }

    /// <summary>
    /// Gets a value indicating whether unsigned packages may be registered.
    /// </summary>
    [JsonPropertyName("allowUnsigned")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AllowUnsigned { get; init; }

    /// <summary>
    /// Gets a value indicating whether the package is currently installed.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Installed { get; init; }

    /// <summary>
    /// Gets a value indicating whether the package should exist (<see langword="true"/>) or be removed (<see langword="false"/>).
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

    /// <summary>
    /// Gets diagnostic metadata returned inside the resource properties, if present.
    /// </summary>
    [JsonPropertyName("_metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Metadata { get; init; }

    /// <inheritdoc/>
    public bool Equals(AppxPackageProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(PackageFamilyName, other.PackageFamilyName)
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Path, other.Path)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && ForceApplicationShutdown == other.ForceApplicationShutdown
            && AllowUnsigned == other.AllowUnsigned
            && Installed == other.Installed
            && Exist == other.Exist
            && InDesiredState == other.InDesiredState
            && DscEquality.NullableJsonElementEquals(Metadata, other.Metadata);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(PackageFamilyName is null ? 0 : StringComparer.Ordinal.GetHashCode(PackageFamilyName));
        hash.Add(Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name));
        hash.Add(Path is null ? 0 : StringComparer.Ordinal.GetHashCode(Path));
        hash.Add(Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version));
        hash.Add(ForceApplicationShutdown);
        hash.Add(AllowUnsigned);
        hash.Add(Installed);
        hash.Add(Exist);
        hash.Add(InDesiredState);
        hash.Add(DscEquality.GetNullableJsonElementHashCode(Metadata));
        return hash.ToHashCode();
    }
}