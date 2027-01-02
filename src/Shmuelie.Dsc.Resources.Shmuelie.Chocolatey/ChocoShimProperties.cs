using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;

/// <summary>Represents the properties of a Chocolatey executable shim.</summary>
[DscResourceSchema(Title = "ChocoShim", Description = "Manage a Chocolatey executable shim on Windows using shimgen.exe.")]
public sealed partial record ChocoShimProperties
{
    /// <summary>Gets the shim name without the .exe extension.</summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>Gets the full target executable path, required when ensuring a shim exists.</summary>
    [JsonPropertyName("targetPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? TargetPath { get; init; }

    /// <summary>Gets whether to create a GUI shim instead of a console shim.</summary>
    [JsonPropertyName("gui")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? Gui { get; init; }

    /// <summary>Gets the optional default arguments embedded in the shim.</summary>
    [JsonPropertyName("command")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Command { get; init; }

    /// <summary>Gets an optional Chocolatey root overriding the ChocolateyInstall environment variable.</summary>
    [JsonPropertyName("installDirectory")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? InstallDirectory { get; init; }

    /// <summary>Gets whether the shim should exist (defaults to true).</summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <summary>Gets the read-only resolved shim path.</summary>
    [JsonPropertyName("shimPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? ShimPath { get; init; }

    /// <summary>Gets the read-only target path reported by shim metadata, when available.</summary>
    [JsonPropertyName("resolvedTargetPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? ResolvedTargetPath { get; init; }

    /// <inheritdoc/>
    public bool Equals(ChocoShimProperties? other) =>
        ReferenceEquals(this, other)
        || (other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(TargetPath, other.TargetPath)
            && Gui == other.Gui
            && StringComparer.Ordinal.Equals(Command, other.Command)
            && StringComparer.Ordinal.Equals(InstallDirectory, other.InstallDirectory)
            && Exist == other.Exist
            && StringComparer.Ordinal.Equals(ShimPath, other.ShimPath)
            && StringComparer.Ordinal.Equals(ResolvedTargetPath, other.ResolvedTargetPath));

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(Name, TargetPath, Gui, Command, InstallDirectory, Exist, ShimPath, ResolvedTargetPath);
}