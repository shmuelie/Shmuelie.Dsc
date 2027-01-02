using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.VisualStudio/VsSettings</c> resource instance.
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
/// Represents the properties of a <c>Shmuelie.Dsc.VisualStudio/VsExtension</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "VsExtension", Description = "Manages Visual Studio VSIX extensions via vswhere and VSIXInstaller.")]
public sealed partial record VsExtensionProperties
{
    /// <summary>
    /// Gets the VSIX manifest <c>Identity/@Id</c> or Visual Studio Marketplace <c>publisher.extensionName</c> identifier.
    /// </summary>
    [JsonPropertyName("extensionId")]
    [DscSchemaProperty(MinLength = 1)]
    public required string ExtensionId { get; init; }

    /// <summary>
    /// Gets an optional Marketplace item name (<c>publisher.extensionName</c>) when distinct from the VSIX manifest <c>Id</c>.
    /// </summary>
    [JsonPropertyName("marketplaceName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? MarketplaceName { get; init; }

    /// <summary>
    /// Gets an optional local <c>.vsix</c> file path or direct download URL (mutually exclusive with Marketplace resolution).
    /// </summary>
    [JsonPropertyName("vsixPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? VsixPath { get; init; }

    /// <summary>
    /// Gets an optional target Visual Studio product ID (for example <c>Microsoft.VisualStudio.Product.Enterprise</c>).
    /// </summary>
    [JsonPropertyName("productId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? ProductId { get; init; }

    /// <summary>
    /// Gets an optional Visual Studio major version or channel ID selector (for example <c>18</c> or <c>VisualStudio.18.Release</c>).
    /// </summary>
    [JsonPropertyName("channelId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? ChannelId { get; init; }

    /// <summary>
    /// Gets a value indicating whether the extension should be installed (<see langword="true"/>, default) or uninstalled (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets a read-only value reporting the currently installed VSIX version when present.
    /// </summary>
    [JsonPropertyName("installedVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? InstalledVersion { get; init; }

    /// <summary>Gets whether to target all matching instances instead of the single best instance.</summary>
    [JsonPropertyName("allInstances")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? AllInstances { get; init; }

    /// <summary>Gets the instance IDs where this extension is installed.</summary>
    [JsonPropertyName("installedInstances")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? InstalledInstances { get; init; }

    /// <inheritdoc/>
    public bool Equals(VsExtensionProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(ExtensionId, other.ExtensionId)
            && StringComparer.Ordinal.Equals(MarketplaceName, other.MarketplaceName)
            && StringComparer.Ordinal.Equals(VsixPath, other.VsixPath)
            && StringComparer.Ordinal.Equals(ProductId, other.ProductId)
            && StringComparer.Ordinal.Equals(ChannelId, other.ChannelId)
            && Exist == other.Exist
            && StringComparer.Ordinal.Equals(InstalledVersion, other.InstalledVersion)
            && AllInstances == other.AllInstances
            && VisualStudioListEquality.Equals(InstalledInstances, other.InstalledInstances);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(ExtensionId, StringComparer.Ordinal);
        hash.Add(MarketplaceName, StringComparer.Ordinal);
        hash.Add(VsixPath, StringComparer.Ordinal);
        hash.Add(ProductId, StringComparer.Ordinal);
        hash.Add(ChannelId, StringComparer.Ordinal);
        hash.Add(Exist);
        hash.Add(InstalledVersion, StringComparer.Ordinal);
        hash.Add(AllInstances);
        VisualStudioListEquality.Add(ref hash, InstalledInstances);
        return hash.ToHashCode();
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.VisualStudio/VsComponents</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "VsComponents", Description = "Manages Visual Studio workloads and individual components against a .vsconfig file or explicit component list.")]
public sealed partial record VsComponentsProperties
{
    /// <summary>
    /// Gets an optional target Visual Studio product ID (for example <c>Microsoft.VisualStudio.Product.Enterprise</c>).
    /// </summary>
    [JsonPropertyName("productId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? ProductId { get; init; }

    /// <summary>
    /// Gets an optional Visual Studio major version or channel ID selector (for example <c>18</c> or <c>VisualStudio.18.Release</c>).
    /// </summary>
    [JsonPropertyName("channelId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? ChannelId { get; init; }

    /// <summary>
    /// Gets an optional explicit Visual Studio installation directory path to target.
    /// </summary>
    [JsonPropertyName("installationPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? InstallationPath { get; init; }

    /// <summary>
    /// Gets an optional path to a Visual Studio <c>.vsconfig</c> JSON file listing desired component IDs.
    /// </summary>
    [JsonPropertyName("vsConfigFile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? VsConfigFile { get; init; }

    /// <summary>
    /// Gets an optional explicit list of Visual Studio workload or component IDs to ensure are installed.
    /// </summary>
    [JsonPropertyName("components")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinItems = 1)]
    public IReadOnlyList<string>? Components { get; init; }

    /// <summary>
    /// Gets a value indicating whether recommended components should be included when modifying the installation (default <see langword="true"/>).
    /// </summary>
    [JsonPropertyName("includeRecommended")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? IncludeRecommended { get; init; }

    /// <summary>
    /// Gets a value indicating whether optional components should be included when modifying the installation (default <see langword="false"/>).
    /// </summary>
    [JsonPropertyName("includeOptional")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? IncludeOptional { get; init; }

    /// <summary>
    /// Gets an optional timeout in seconds for <c>vs_installer.exe modify</c> (default <c>1800</c>).
    /// </summary>
    [JsonPropertyName("timeoutSeconds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Minimum = 1)]
    [DefaultValue(1800)]
    public int? TimeoutSeconds { get; init; }

    /// <summary>
    /// Gets a read-only value indicating whether all requested Visual Studio components are installed.
    /// </summary>
    [JsonPropertyName("configured")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Configured { get; init; }

    /// <summary>
    /// Gets a read-only list of requested component IDs that are not currently installed.
    /// </summary>
    [JsonPropertyName("missingComponents")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? MissingComponents { get; init; }

    /// <summary>
    /// Gets a read-only list of restart requirements reported by Visual Studio Installer (for example exit code <c>3010</c>).
    /// </summary>
    [JsonPropertyName("_restartRequired")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<DscRestartRequired>? RestartRequired { get; init; }

    /// <inheritdoc/>
    public bool Equals(VsComponentsProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(ProductId, other.ProductId)
            && StringComparer.Ordinal.Equals(ChannelId, other.ChannelId)
            && StringComparer.Ordinal.Equals(InstallationPath, other.InstallationPath)
            && StringComparer.Ordinal.Equals(VsConfigFile, other.VsConfigFile)
            && ListsEqual(Components, other.Components)
            && IncludeRecommended == other.IncludeRecommended
            && IncludeOptional == other.IncludeOptional
            && TimeoutSeconds == other.TimeoutSeconds
            && Configured == other.Configured
            && ListsEqual(MissingComponents, other.MissingComponents)
            && RestartListsEqual(RestartRequired, other.RestartRequired);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(ProductId, StringComparer.Ordinal);
        hash.Add(ChannelId, StringComparer.Ordinal);
        hash.Add(InstallationPath, StringComparer.Ordinal);
        hash.Add(VsConfigFile, StringComparer.Ordinal);
        AddList(ref hash, Components);
        hash.Add(IncludeRecommended);
        hash.Add(IncludeOptional);
        hash.Add(TimeoutSeconds);
        hash.Add(Configured);
        AddList(ref hash, MissingComponents);
        if (RestartRequired is not null)
        {
            hash.Add(RestartRequired.Count);
            foreach (DscRestartRequired item in RestartRequired)
            {
                hash.Add(item);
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

    private static bool RestartListsEqual(IReadOnlyList<DscRestartRequired>? left, IReadOnlyList<DscRestartRequired>? right)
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
            if (!EqualityComparer<DscRestartRequired>.Default.Equals(left[i], right[i]))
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