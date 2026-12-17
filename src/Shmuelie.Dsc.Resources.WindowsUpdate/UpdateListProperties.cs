using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.WindowsUpdate;

/// <summary>
/// Identifies the Microsoft Security Response Center (MSRC) severity rating for a Windows Update.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<WindowsUpdateSeverity>))]
public enum WindowsUpdateSeverity
{
    /// <summary>
    /// Critical severity (<c>Critical</c>).
    /// </summary>
    [JsonStringEnumMemberName("Critical")]
    Critical,

    /// <summary>
    /// Important severity (<c>Important</c>).
    /// </summary>
    [JsonStringEnumMemberName("Important")]
    Important,

    /// <summary>
    /// Moderate severity (<c>Moderate</c>).
    /// </summary>
    [JsonStringEnumMemberName("Moderate")]
    Moderate,

    /// <summary>
    /// Low severity (<c>Low</c>).
    /// </summary>
    [JsonStringEnumMemberName("Low")]
    Low
}

/// <summary>
/// Identifies the update category for a Windows Update entry.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<WindowsUpdateType>))]
public enum WindowsUpdateType
{
    /// <summary>
    /// Software update (<c>Software</c>).
    /// </summary>
    [JsonStringEnumMemberName("Software")]
    Software,

    /// <summary>
    /// Driver update (<c>Driver</c>).
    /// </summary>
    [JsonStringEnumMemberName("Driver")]
    Driver
}

/// <summary>
/// Identifies the reboot behavior expected when installing a Windows Update.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<WindowsUpdateInstallationBehavior>))]
public enum WindowsUpdateInstallationBehavior
{
    /// <summary>
    /// The update never requires a reboot (<c>NeverReboots</c>).
    /// </summary>
    [JsonStringEnumMemberName("NeverReboots")]
    NeverReboots,

    /// <summary>
    /// The update always requires a reboot (<c>AlwaysRequiresReboot</c>).
    /// </summary>
    [JsonStringEnumMemberName("AlwaysRequiresReboot")]
    AlwaysRequiresReboot,

    /// <summary>
    /// The update may request a reboot (<c>CanRequestReboot</c>).
    /// </summary>
    [JsonStringEnumMemberName("CanRequestReboot")]
    CanRequestReboot
}

/// <summary>
/// Represents diagnostic what-if metadata attached to a <see cref="WindowsUpdateEntry"/>.
/// </summary>
public sealed record WindowsUpdateEntryMetadata
{
    /// <summary>
    /// Gets the messages describing what a set operation would do, if present.
    /// </summary>
    [JsonPropertyName("whatIf")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? WhatIf { get; init; }

    /// <inheritdoc/>
    public bool Equals(WindowsUpdateEntryMetadata? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && DscEquality.SequenceEquals(WhatIf, other.WhatIf);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return DscEquality.GetSequenceHashCode(WhatIf);
    }
}

/// <summary>
/// Represents an individual update filter or update entry in <c>Microsoft.Windows/UpdateList</c>.
/// </summary>
public sealed record WindowsUpdateEntry
{
    /// <summary>
    /// Gets the exact title or wildcard title pattern of the Windows Update, if specified.
    /// </summary>
    [JsonPropertyName("title")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Title { get; init; }

    /// <summary>
    /// Gets the unique identifier (GUID) for the Windows Update, if specified.
    /// </summary>
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; init; }

    /// <summary>
    /// Gets a value indicating whether the update is currently installed on the system, if specified.
    /// </summary>
    [JsonPropertyName("isInstalled")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsInstalled { get; init; }

    /// <summary>
    /// Gets the detailed description of the Windows Update, if specified.
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    /// <summary>
    /// Gets a value indicating whether the update can be uninstalled from the system, if specified.
    /// </summary>
    [JsonPropertyName("isUninstallable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsUninstallable { get; init; }

    /// <summary>
    /// Gets the Knowledge Base (KB) article identifiers associated with the update, if specified.
    /// </summary>
    [JsonPropertyName("kbArticleIds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? KbArticleIds { get; init; }

    /// <summary>
    /// Gets the recommended free hard disk space in megabytes (MB) before installing the update, if specified.
    /// </summary>
    [JsonPropertyName("recommendedHardDiskSpace")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? RecommendedHardDiskSpace { get; init; }

    /// <summary>
    /// Gets the MSRC severity rating for the update, if specified.
    /// </summary>
    [JsonPropertyName("msrcSeverity")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsUpdateSeverity? MsrcSeverity { get; init; }

    /// <summary>
    /// Gets the security bulletin identifiers associated with the update, if specified.
    /// </summary>
    [JsonPropertyName("securityBulletinIds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? SecurityBulletinIds { get; init; }

    /// <summary>
    /// Gets the update type (<see cref="WindowsUpdateType.Software"/> or <see cref="WindowsUpdateType.Driver"/>), if specified.
    /// </summary>
    [JsonPropertyName("updateType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsUpdateType? UpdateType { get; init; }

    /// <summary>
    /// Gets the reboot behavior expected when installing this update, if specified.
    /// </summary>
    [JsonPropertyName("installationBehavior")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsUpdateInstallationBehavior? InstallationBehavior { get; init; }

    /// <summary>
    /// Gets diagnostic metadata populated during what-if operations, if present.
    /// </summary>
    [JsonPropertyName("_metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsUpdateEntryMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    public bool Equals(WindowsUpdateEntry? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Title, other.Title)
            && StringComparer.Ordinal.Equals(Id, other.Id)
            && IsInstalled == other.IsInstalled
            && StringComparer.Ordinal.Equals(Description, other.Description)
            && IsUninstallable == other.IsUninstallable
            && DscEquality.SequenceEquals(KbArticleIds, other.KbArticleIds)
            && RecommendedHardDiskSpace == other.RecommendedHardDiskSpace
            && MsrcSeverity == other.MsrcSeverity
            && DscEquality.SequenceEquals(SecurityBulletinIds, other.SecurityBulletinIds)
            && UpdateType == other.UpdateType
            && InstallationBehavior == other.InstallationBehavior
            && EqualityComparer<WindowsUpdateEntryMetadata?>.Default.Equals(Metadata, other.Metadata);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Title, StringComparer.Ordinal);
        hash.Add(Id, StringComparer.Ordinal);
        hash.Add(IsInstalled);
        hash.Add(Description, StringComparer.Ordinal);
        hash.Add(IsUninstallable);
        hash.Add(DscEquality.GetSequenceHashCode(KbArticleIds));
        hash.Add(RecommendedHardDiskSpace);
        hash.Add(MsrcSeverity);
        hash.Add(DscEquality.GetSequenceHashCode(SecurityBulletinIds));
        hash.Add(UpdateType);
        hash.Add(InstallationBehavior);
        hash.Add(Metadata);
        return hash.ToHashCode();
    }
}

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows/UpdateList</c> resource instance.
/// </summary>
public sealed record UpdateListProperties
{
    /// <summary>
    /// Gets the list of update filters or update information entries.
    /// </summary>
    [JsonPropertyName("updates")]
    public required IReadOnlyList<WindowsUpdateEntry> Updates { get; init; }

    /// <inheritdoc/>
    public bool Equals(UpdateListProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && DscEquality.SequenceEquals(Updates, other.Updates);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return DscEquality.GetSequenceHashCode(Updates);
    }
}