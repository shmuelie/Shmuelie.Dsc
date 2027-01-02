using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Windows;

/// <summary>Represents the desired and observed state of a Windows Dev Drive.</summary>
[DscResourceSchema(Title = "DevDrive", Description = "Provisions a ReFS Dev Drive without reformatting existing formatted volumes.")]
public sealed partial record DevDriveProperties
{
    /// <summary>Gets the target ASCII drive letter, optionally followed by a colon.</summary>
    [JsonPropertyName("driveLetter")]
    [DscSchemaProperty(Pattern = "^[A-Za-z]:?$")]
    public required string DriveLetter { get; init; }

    /// <summary>Gets the minimum volume size in GiB (defaults to 50).</summary>
    [JsonPropertyName("minimumSizeGb")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Minimum = 50)]
    [DefaultValue(50)]
    public int? MinimumSizeGb { get; init; }

    /// <summary>Gets the source partition drive letter to shrink (defaults to C).</summary>
    [JsonPropertyName("sourceDriveLetter")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Pattern = "^[A-Za-z]:?$")]
    [DefaultValue("C")]
    public string? SourceDriveLetter { get; init; }

    /// <summary>Gets the minimum source free space to preserve in GiB (defaults to 100).</summary>
    [JsonPropertyName("sourceMinFreeSpaceGb")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Minimum = 0)]
    [DefaultValue(100)]
    public int? SourceMinFreeSpaceGb { get; init; }

    /// <summary>Gets whether single-disk partition creation and automatic shrinking are allowed (defaults to true).</summary>
    [JsonPropertyName("autoShrinkSingleDisk")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? AutoShrinkSingleDisk { get; init; }

    /// <summary>Gets the optional volume label.</summary>
    [JsonPropertyName("label")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Label { get; init; }

    /// <summary>Gets whether a partition occupies the target drive letter.</summary>
    [JsonPropertyName("exists")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Exists { get; init; }

    /// <summary>Gets whether the volume has Dev Drive optimization.</summary>
    [JsonPropertyName("isDevDrive")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? IsDevDrive { get; init; }

    /// <summary>Gets the observed filesystem.</summary>
    [JsonPropertyName("fileSystem")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? FileSystem { get; init; }

    /// <summary>Gets the observed partition size in whole GiB.</summary>
    [JsonPropertyName("sizeGb")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public long? SizeGb { get; init; }

    /// <inheritdoc/>
    public bool Equals(DevDriveProperties? other) =>
        ReferenceEquals(this, other) || (other is not null
            && StringComparer.Ordinal.Equals(DriveLetter, other.DriveLetter)
            && MinimumSizeGb == other.MinimumSizeGb
            && StringComparer.Ordinal.Equals(SourceDriveLetter, other.SourceDriveLetter)
            && SourceMinFreeSpaceGb == other.SourceMinFreeSpaceGb
            && AutoShrinkSingleDisk == other.AutoShrinkSingleDisk
            && StringComparer.Ordinal.Equals(Label, other.Label)
            && Exists == other.Exists
            && IsDevDrive == other.IsDevDrive
            && StringComparer.Ordinal.Equals(FileSystem, other.FileSystem)
            && SizeGb == other.SizeGb);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(DriveLetter, StringComparer.Ordinal);
        hash.Add(MinimumSizeGb);
        hash.Add(SourceDriveLetter, StringComparer.Ordinal);
        hash.Add(SourceMinFreeSpaceGb);
        hash.Add(AutoShrinkSingleDisk);
        hash.Add(Label, StringComparer.Ordinal);
        hash.Add(Exists);
        hash.Add(IsDevDrive);
        hash.Add(FileSystem, StringComparer.Ordinal);
        hash.Add(SizeGb);
        return hash.ToHashCode();
    }
}