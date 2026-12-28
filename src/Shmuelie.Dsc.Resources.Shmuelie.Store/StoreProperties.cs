using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Store;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Store/App</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "StoreApp")]
public sealed partial record StoreAppProperties
{
    /// <summary>
    /// Gets the Microsoft Store product ID (for example <c>9N0DX20HK701</c>) or display name passed to <c>store install</c> and <c>store update</c>.
    /// </summary>
    [JsonPropertyName("product")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Product { get; init; }

    /// <summary>
    /// Gets an optional Package Family Name (for example <c>Microsoft.WindowsTerminal_8wekyb3d8bbwe</c>) used for deterministic installed-app matching.
    /// </summary>
    [JsonPropertyName("packageId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? PackageId { get; init; }

    /// <summary>
    /// Gets a value indicating whether pending Store updates for this app should also be checked and applied.
    /// </summary>
    [JsonPropertyName("ensureLatest")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? EnsureLatest { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the app is currently installed.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Installed { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the currently installed package version.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether a Store update is available for this app.
    /// </summary>
    [JsonPropertyName("updateAvailable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? UpdateAvailable { get; init; }

    /// <inheritdoc/>
    public bool Equals(StoreAppProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Product, other.Product)
            && StringComparer.Ordinal.Equals(PackageId, other.PackageId)
            && EnsureLatest == other.EnsureLatest
            && Installed == other.Installed
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && UpdateAvailable == other.UpdateAvailable;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Product is null ? 0 : StringComparer.Ordinal.GetHashCode(Product),
            PackageId is null ? 0 : StringComparer.Ordinal.GetHashCode(PackageId),
            EnsureLatest,
            Installed,
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            UpdateAvailable);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Store/AppUpdates</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "StoreAppUpdates")]
public sealed partial record StoreAppUpdatesProperties
{
    /// <summary>
    /// Gets an optional filter passed to <c>store updates --filter</c> to scope update checks and installs by app name or publisher.
    /// </summary>
    [JsonPropertyName("filter")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Filter { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>set</c> should apply available updates (<see langword="true"/>, default) or act as an audit check only (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("apply")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Apply { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether zero matching Store app updates are pending.
    /// </summary>
    [JsonPropertyName("upToDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? UpToDate { get; init; }

    /// <summary>
    /// Gets a read-only count of matching apps with pending Store updates.
    /// </summary>
    [JsonPropertyName("pendingCount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public int? PendingCount { get; init; }

    /// <summary>
    /// Gets a read-only list of package IDs (or display names) for apps with pending Store updates.
    /// </summary>
    [JsonPropertyName("pendingApps")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? PendingApps { get; init; }

    /// <inheritdoc/>
    public bool Equals(StoreAppUpdatesProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Filter, other.Filter)
            && Apply == other.Apply
            && UpToDate == other.UpToDate
            && PendingCount == other.PendingCount
            && ListsEqual(PendingApps, other.PendingApps);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Filter, StringComparer.Ordinal);
        hash.Add(Apply);
        hash.Add(UpToDate);
        hash.Add(PendingCount);
        if (PendingApps is not null)
        {
            hash.Add(PendingApps.Count);
            foreach (string app in PendingApps)
            {
                hash.Add(app, StringComparer.Ordinal);
            }
        }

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
}