using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.VisualStudio/VsInstance</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "VsInstance", Description = "Installs or uninstalls a Visual Studio instance by product and channel, with optional custom channel URIs.")]
public sealed partial record VsInstanceProperties
{
    /// <summary>Gets the Visual Studio product ID, such as <c>Microsoft.VisualStudio.Product.Enterprise</c>.</summary>
    [JsonPropertyName("productId")]
    [DscSchemaProperty(MinLength = 1)]
    public required string ProductId { get; init; }

    /// <summary>Gets the exact Visual Studio channel ID, such as <c>VisualStudio.18.Canary</c>.</summary>
    [JsonPropertyName("channelId")]
    [DscSchemaProperty(MinLength = 1)]
    public required string ChannelId { get; init; }

    /// <summary>Gets an optional custom channel URI.</summary>
    [JsonPropertyName("channelUri")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? ChannelUri { get; init; }

    /// <summary>Gets an optional initial installation channel URI, defaulting to <see cref="ChannelUri"/> when specified.</summary>
    [JsonPropertyName("installChannelUri")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? InstallChannelUri { get; init; }

    /// <summary>Gets an optional explicit installation path for side-by-side instances.</summary>
    [JsonPropertyName("installPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? InstallPath { get; init; }

    /// <summary>Gets an optional initial <c>.vsconfig</c> file passed to the installer.</summary>
    [JsonPropertyName("vsConfigFile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? VsConfigFile { get; init; }

    /// <summary>Gets whether to include recommended components (defaults to <see langword="true"/>).</summary>
    [JsonPropertyName("includeRecommended")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? IncludeRecommended { get; init; }

    /// <summary>Gets the installer and active-setup wait timeout in seconds (defaults to 3600).</summary>
    [JsonPropertyName("timeoutSeconds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(Minimum = 1)]
    [DefaultValue(3600)]
    public int? TimeoutSeconds { get; init; }

    /// <summary>Gets whether the instance should exist (defaults to <see langword="true"/>).</summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <summary>Gets the detected instance ID.</summary>
    [JsonPropertyName("instanceId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? InstanceId { get; init; }

    /// <summary>Gets the detected installation path.</summary>
    [JsonPropertyName("installationPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? InstallationPath { get; init; }

    /// <summary>Gets the detected installation version.</summary>
    [JsonPropertyName("installationVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public string? InstallationVersion { get; init; }

    /// <summary>Gets restart requirements reported by Visual Studio Installer.</summary>
    [JsonPropertyName("_restartRequired")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<DscRestartRequired>? RestartRequired { get; init; }

    /// <inheritdoc/>
    public bool Equals(VsInstanceProperties? other) =>
        ReferenceEquals(this, other)
        || (other is not null
            && StringComparer.Ordinal.Equals(ProductId, other.ProductId)
            && StringComparer.Ordinal.Equals(ChannelId, other.ChannelId)
            && StringComparer.Ordinal.Equals(ChannelUri, other.ChannelUri)
            && StringComparer.Ordinal.Equals(InstallChannelUri, other.InstallChannelUri)
            && StringComparer.Ordinal.Equals(InstallPath, other.InstallPath)
            && StringComparer.Ordinal.Equals(VsConfigFile, other.VsConfigFile)
            && IncludeRecommended == other.IncludeRecommended
            && TimeoutSeconds == other.TimeoutSeconds
            && Exist == other.Exist
            && StringComparer.Ordinal.Equals(InstanceId, other.InstanceId)
            && StringComparer.Ordinal.Equals(InstallationPath, other.InstallationPath)
            && StringComparer.Ordinal.Equals(InstallationVersion, other.InstallationVersion)
            && RestartListsEqual(RestartRequired, other.RestartRequired));

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(ProductId, StringComparer.Ordinal);
        hash.Add(ChannelId, StringComparer.Ordinal);
        hash.Add(ChannelUri, StringComparer.Ordinal);
        hash.Add(InstallChannelUri, StringComparer.Ordinal);
        hash.Add(InstallPath, StringComparer.Ordinal);
        hash.Add(VsConfigFile, StringComparer.Ordinal);
        hash.Add(IncludeRecommended);
        hash.Add(TimeoutSeconds);
        hash.Add(Exist);
        hash.Add(InstanceId, StringComparer.Ordinal);
        hash.Add(InstallationPath, StringComparer.Ordinal);
        hash.Add(InstallationVersion, StringComparer.Ordinal);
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
}