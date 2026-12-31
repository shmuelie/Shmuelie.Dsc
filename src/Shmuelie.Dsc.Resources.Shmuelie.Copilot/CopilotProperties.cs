using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Copilot;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Copilot/CopilotPlugin</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "CopilotPlugin")]
public sealed partial record CopilotPluginProperties
{
    /// <summary>
    /// Gets the plugin source (<c>owner/repo</c>, <c>plugin@marketplace</c>, <c>market:plugin@marketplace</c>, or URL).
    /// </summary>
    [JsonPropertyName("source")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Source { get; init; }

    /// <summary>
    /// Gets an optional explicit plugin name used for presence matching.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the plugin is currently installed.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Installed { get; init; }

    /// <inheritdoc/>
    public bool Equals(CopilotPluginProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Source, other.Source)
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && Installed == other.Installed;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Source is null ? 0 : StringComparer.Ordinal.GetHashCode(Source),
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Installed);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Copilot/CopilotMarketplace</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "CopilotMarketplace")]
public sealed partial record CopilotMarketplaceProperties
{
    /// <summary>
    /// Gets the marketplace name declared in its <c>marketplace.json</c>.
    /// </summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the marketplace source (<c>owner/repo</c>, URL, or local path).
    /// </summary>
    [JsonPropertyName("repository")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Repository { get; init; }

    /// <summary>
    /// Gets a read-only value reporting whether the marketplace is registered.
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Installed { get; init; }

    /// <inheritdoc/>
    public bool Equals(CopilotMarketplaceProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Name, other.Name)
            && StringComparer.Ordinal.Equals(Repository, other.Repository)
            && Installed == other.Installed;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name),
            Repository is null ? 0 : StringComparer.Ordinal.GetHashCode(Repository),
            Installed);
    }
}

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.Copilot/CopilotConfig</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "CopilotConfig", Description = "Manages a GitHub Copilot CLI configuration setting.")]
public sealed partial record CopilotConfigProperties
{
    /// <summary>
    /// Gets the dot-notation Copilot CLI setting key (for example <c>dynamicRetrieval.skills</c>, <c>theme</c>, or <c>footer.showQuota</c>).
    /// </summary>
    [JsonPropertyName("key")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Key { get; init; }

    /// <summary>
    /// Gets the desired or observed setting value, if set.
    /// </summary>
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Value { get; init; }

    /// <summary>
    /// Gets a value indicating whether the setting should be configured (<see langword="true"/>, default) or removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(CopilotConfigProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Key, other.Key)
            && StringComparer.Ordinal.Equals(Value, other.Value)
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Key is null ? 0 : StringComparer.Ordinal.GetHashCode(Key),
            Value is null ? 0 : StringComparer.Ordinal.GetHashCode(Value),
            Exist);
    }
}
