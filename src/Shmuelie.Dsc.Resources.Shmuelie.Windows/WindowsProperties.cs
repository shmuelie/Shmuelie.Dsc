using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Windows;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Windows/RegistryJsonString</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "RegistryJsonString")]
public sealed partial record RegistryJsonStringProperties
{
    /// <summary>
    /// Gets the Windows registry key path (for example, <c>HKCU:\Software\Example</c> or <c>HKCU\Software\Example</c>).
    /// </summary>
    [JsonPropertyName("keyPath")]
    [DscSchemaProperty(MinLength = 1)]
    public required string KeyPath { get; init; }

    /// <summary>
    /// Gets the registry value name under <see cref="KeyPath"/>.
    /// </summary>
    [JsonPropertyName("valueName")]
    [DscSchemaProperty(MinLength = 1)]
    public required string ValueName { get; init; }

    /// <summary>
    /// Gets the path to the source JSON file to minify and store as a <c>REG_SZ</c> string value.
    /// </summary>
    [JsonPropertyName("jsonFile")]
    [DscSchemaProperty(MinLength = 1)]
    public required string JsonFile { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the registry value currently matches the compressed JSON.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <inheritdoc/>
    public bool Equals(RegistryJsonStringProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(KeyPath, other.KeyPath)
            && StringComparer.Ordinal.Equals(ValueName, other.ValueName)
            && StringComparer.Ordinal.Equals(JsonFile, other.JsonFile)
            && InSync == other.InSync;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            KeyPath is null ? 0 : StringComparer.Ordinal.GetHashCode(KeyPath),
            ValueName is null ? 0 : StringComparer.Ordinal.GetHashCode(ValueName),
            JsonFile is null ? 0 : StringComparer.Ordinal.GetHashCode(JsonFile),
            InSync);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Windows/ScheduledTask</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "ScheduledTask")]
public sealed partial record ScheduledTaskProperties
{
    /// <summary>
    /// Gets the scheduled task name.
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets an optional path to an exported scheduled task XML file (mutually exclusive with <see cref="Execute"/>).
    /// </summary>
    [JsonPropertyName("xmlPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? XmlPath { get; init; }

    /// <summary>
    /// Gets the executable path or command for the task action when not using <see cref="XmlPath"/>.
    /// </summary>
    [JsonPropertyName("execute")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Execute { get; init; }

    /// <summary>
    /// Gets optional arguments passed to <see cref="Execute"/>.
    /// </summary>
    [JsonPropertyName("arguments")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Arguments { get; init; }

    /// <summary>
    /// Gets an optional group SID or name for the task principal (mutually exclusive with <see cref="UserId"/>).
    /// </summary>
    [JsonPropertyName("groupId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GroupId { get; init; }

    /// <summary>
    /// Gets an optional user account for the task principal (mutually exclusive with <see cref="GroupId"/>).
    /// </summary>
    [JsonPropertyName("userId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UserId { get; init; }

    /// <summary>
    /// Gets an optional privilege level (<c>Limited</c>/<c>LeastPrivilege</c> or <c>Highest</c>/<c>HighestAvailable</c>).
    /// </summary>
    [JsonPropertyName("runLevel")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(AllowedValues = ["Limited", "LeastPrivilege", "Highest", "HighestAvailable"])]
    public string? RunLevel { get; init; }

    /// <summary>
    /// Gets a value indicating whether to configure/verify a logon trigger.
    /// </summary>
    [JsonPropertyName("triggerAtLogOn")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? TriggerAtLogOn { get; init; }

    /// <summary>
    /// Gets a value indicating whether to allow starting on batteries and avoid stopping on battery switch.
    /// </summary>
    [JsonPropertyName("allowStartIfOnBatteries")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AllowStartIfOnBatteries { get; init; }

    /// <summary>
    /// Gets an optional execution time limit in hours.
    /// </summary>
    [JsonPropertyName("executionTimeLimitHours")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Minimum = 0)]
    public int? ExecutionTimeLimitHours { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the scheduled task is currently registered.
    /// </summary>
    [JsonPropertyName("registered")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Registered { get; init; }

    /// <inheritdoc/>
    public bool Equals(ScheduledTaskProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(XmlPath, other.XmlPath)
            && StringComparer.Ordinal.Equals(Execute, other.Execute)
            && StringComparer.Ordinal.Equals(Arguments, other.Arguments)
            && StringComparer.Ordinal.Equals(GroupId, other.GroupId)
            && StringComparer.Ordinal.Equals(UserId, other.UserId)
            && StringComparer.Ordinal.Equals(RunLevel, other.RunLevel)
            && TriggerAtLogOn == other.TriggerAtLogOn
            && AllowStartIfOnBatteries == other.AllowStartIfOnBatteries
            && ExecutionTimeLimitHours == other.ExecutionTimeLimitHours
            && Registered == other.Registered;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(XmlPath, StringComparer.Ordinal);
        hash.Add(Execute, StringComparer.Ordinal);
        hash.Add(Arguments, StringComparer.Ordinal);
        hash.Add(GroupId, StringComparer.Ordinal);
        hash.Add(UserId, StringComparer.Ordinal);
        hash.Add(RunLevel, StringComparer.Ordinal);
        hash.Add(TriggerAtLogOn);
        hash.Add(AllowStartIfOnBatteries);
        hash.Add(ExecutionTimeLimitHours);
        hash.Add(Registered);
        return hash.ToHashCode();
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Windows/LocalGroupMember</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "LocalGroupMember")]
public sealed partial record LocalGroupMemberProperties
{
    /// <summary>
    /// Gets the local Windows group name.
    /// </summary>
    [JsonPropertyName("groupName")]
    [DscSchemaProperty(MinLength = 1)]
    public required string GroupName { get; init; }

    /// <summary>
    /// Gets the principals to ensure are members of <see cref="GroupName"/> (additive).
    /// </summary>
    [JsonPropertyName("members")]
    [DscSchemaProperty(MinItems = 1)]
    public required IReadOnlyList<string> Members { get; init; }

    /// <summary>
    /// Gets the read-only list of current members in the local Windows group.
    /// </summary>
    [JsonPropertyName("currentMembers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? CurrentMembers { get; init; }

    /// <inheritdoc/>
    public bool Equals(LocalGroupMemberProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(GroupName, other.GroupName)
            && ListsEqual(Members, other.Members)
            && ListsEqual(CurrentMembers, other.CurrentMembers);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(GroupName, StringComparer.Ordinal);
        AddList(ref hash, Members);
        AddList(ref hash, CurrentMembers);
        return hash.ToHashCode();
    }

    private static bool ListsEqual(IReadOnlyList<string>? left, IReadOnlyList<string>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!StringComparer.Ordinal.Equals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static void AddList(ref HashCode hash, IReadOnlyList<string>? list)
    {
        if (list is null)
        {
            return;
        }

        hash.Add(list.Count);
        foreach (string item in list)
        {
            hash.Add(item, StringComparer.Ordinal);
        }
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Windows/VsSettings</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "VsSettings")]
public sealed partial record VsSettingsProperties
{
    /// <summary>
    /// Gets the Visual Studio product ID passed to <c>vswhere -products</c>.
    /// </summary>
    [JsonPropertyName("productId")]
    [DscSchemaProperty(MinLength = 1)]
    public required string ProductId { get; init; }

    /// <summary>
    /// Gets the Visual Studio channel ID or major-version prefix (for example, <c>VisualStudio.18.Release</c> or <c>18</c>).
    /// </summary>
    [JsonPropertyName("channelId")]
    [DscSchemaProperty(MinLength = 1)]
    public required string ChannelId { get; init; }

    /// <summary>
    /// Gets the path to the source <c>.vssettings</c> file to import.
    /// </summary>
    [JsonPropertyName("settingsFile")]
    [DscSchemaProperty(MinLength = 1)]
    public required string SettingsFile { get; init; }

    /// <summary>
    /// Gets the maximum number of seconds to wait for <c>devenv.exe</c> to exit (defaults to 180).
    /// </summary>
    [JsonPropertyName("timeoutSeconds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Minimum = 1)]
    [DefaultValue(180)]
    public int? TimeoutSeconds { get; init; }

    /// <summary>
    /// Gets an optional override for the <c>LOCALAPPDATA</c> directory used to locate the target instance's Settings folder.
    /// </summary>
    [JsonPropertyName("localAppDataDir")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LocalAppDataDir { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether <c>CurrentSettings.vssettings</c> and its SHA-256 stamp match <see cref="SettingsFile"/>.
    /// </summary>
    [JsonPropertyName("inSync")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? InSync { get; init; }

    /// <inheritdoc/>
    public bool Equals(VsSettingsProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(ProductId, other.ProductId)
            && StringComparer.Ordinal.Equals(ChannelId, other.ChannelId)
            && StringComparer.Ordinal.Equals(SettingsFile, other.SettingsFile)
            && TimeoutSeconds == other.TimeoutSeconds
            && StringComparer.Ordinal.Equals(LocalAppDataDir, other.LocalAppDataDir)
            && InSync == other.InSync;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            ProductId is null ? 0 : StringComparer.Ordinal.GetHashCode(ProductId),
            ChannelId is null ? 0 : StringComparer.Ordinal.GetHashCode(ChannelId),
            SettingsFile is null ? 0 : StringComparer.Ordinal.GetHashCode(SettingsFile),
            TimeoutSeconds,
            LocalAppDataDir is null ? 0 : StringComparer.Ordinal.GetHashCode(LocalAppDataDir),
            InSync);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Windows/EnvironmentPath</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "EnvironmentPath", Description = "Manages individual entries in the Windows Machine or User PATH environment variable while preserving REG_EXPAND_SZ tokens.")]
public sealed partial record EnvironmentPathProperties
{
    /// <summary>
    /// Gets the directory path entry to ensure in <c>PATH</c> (for example <c>C:\ProgramData\MyTools\bin</c> or <c>%LOCALAPPDATA%\MyTools</c>).
    /// </summary>
    [JsonPropertyName("entry")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Entry { get; init; }

    /// <summary>
    /// Gets the target Windows environment scope (<c>Machine</c> or <c>User</c>; defaults to <c>User</c>).
    /// </summary>
    [JsonPropertyName("scope")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(AllowedValues = ["Machine", "User"])]
    [DefaultValue("User")]
    public string? Scope { get; init; }

    /// <summary>
    /// Gets where to insert <see cref="Entry"/> when adding it (<c>Append</c> or <c>Prepend</c>; defaults to <c>Append</c>).
    /// </summary>
    [JsonPropertyName("position")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(AllowedValues = ["Append", "Prepend"])]
    [DefaultValue("Append")]
    public string? Position { get; init; }

    /// <summary>
    /// Gets a value indicating whether <see cref="Entry"/> should be present (<see langword="true"/>, default) or removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(EnvironmentPathProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Entry, other.Entry)
            && StringComparer.Ordinal.Equals(Scope, other.Scope)
            && StringComparer.Ordinal.Equals(Position, other.Position)
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Entry is null ? 0 : StringComparer.Ordinal.GetHashCode(Entry),
            Scope is null ? 0 : StringComparer.Ordinal.GetHashCode(Scope),
            Position is null ? 0 : StringComparer.Ordinal.GetHashCode(Position),
            Exist);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Windows/DevDriveFilters</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "DevDriveFilters", Description = "Manages filesystem minifilters allowed on Windows Dev Drives via fsutil devdrv.")]
public sealed partial record DevDriveFiltersProperties
{
    /// <summary>
    /// Gets the drive letter (for example <c>D</c> or <c>D:</c>; defaults to <c>D</c>) queried via <c>fsutil devdrv query</c>.
    /// </summary>
    [JsonPropertyName("driveLetter")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    [DefaultValue("D")]
    public string? DriveLetter { get; init; }

    /// <summary>
    /// Gets the filesystem minifilter names to ensure are allowed (for example <c>PrjFlt</c>, <c>DfmFlt</c>, <c>ProjFS</c>).
    /// </summary>
    [JsonPropertyName("filters")]
    [DscSchemaProperty(MinItems = 1)]
    public required IReadOnlyList<string> Filters { get; init; }

    /// <summary>
    /// Gets the reconciliation mode (<c>Merge</c> preserves additional already-allowed filters, default; <c>Exact</c> sets the allowlist to match <see cref="Filters"/>).
    /// </summary>
    [JsonPropertyName("mode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(AllowedValues = ["Merge", "Exact"])]
    [DefaultValue("Merge")]
    public string? Mode { get; init; }

    /// <summary>
    /// Gets the read-only list of currently allowed Dev Drive filesystem filters reported by <c>fsutil devdrv query</c>.
    /// </summary>
    [JsonPropertyName("allowedFilters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? AllowedFilters { get; init; }

    /// <inheritdoc/>
    public bool Equals(DevDriveFiltersProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(DriveLetter, other.DriveLetter)
            && ListsEqual(Filters, other.Filters)
            && StringComparer.Ordinal.Equals(Mode, other.Mode)
            && ListsEqual(AllowedFilters, other.AllowedFilters);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(DriveLetter, StringComparer.Ordinal);
        AddList(ref hash, Filters);
        hash.Add(Mode, StringComparer.Ordinal);
        AddList(ref hash, AllowedFilters);
        return hash.ToHashCode();
    }

    private static bool ListsEqual(IReadOnlyList<string>? left, IReadOnlyList<string>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!StringComparer.Ordinal.Equals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static void AddList(ref HashCode hash, IReadOnlyList<string>? list)
    {
        if (list is null)
        {
            return;
        }

        hash.Add(list.Count);
        foreach (string item in list)
        {
            hash.Add(item, StringComparer.Ordinal);
        }
    }
}