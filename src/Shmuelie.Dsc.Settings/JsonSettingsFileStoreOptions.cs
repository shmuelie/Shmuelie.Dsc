using System.Text.Json.Nodes;

namespace Shmuelie.Dsc.Settings;

/// <summary>Controls recovery from an unavailable or invalid settings document.</summary>
public enum JsonSettingsCorruptFileBehavior
{
    /// <summary>Throw rather than replace the document with defaults.</summary>
    Throw,

    /// <summary>Use the configured default factory.</summary>
    UseDefault
}

/// <summary>Configures locked JSON settings file access.</summary>
public sealed class JsonSettingsFileStoreOptions
{
    /// <summary>Gets or sets the maximum time to acquire the cross-process lock.</summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets or sets whether writes are indented.</summary>
    public bool WriteIndented { get; set; }

    /// <summary>Gets or sets whether newly written files are accessible only to their owner.</summary>
    public bool OwnerOnlyPermissions { get; set; }

    /// <summary>Gets or sets how missing files are handled. Defaults to using defaults.</summary>
    public JsonSettingsCorruptFileBehavior MissingFileBehavior { get; set; } = JsonSettingsCorruptFileBehavior.UseDefault;

    /// <summary>Gets or sets how empty or whitespace-only files are handled. Defaults to using defaults.</summary>
    public JsonSettingsCorruptFileBehavior EmptyFileBehavior { get; set; } = JsonSettingsCorruptFileBehavior.UseDefault;

    /// <summary>Gets or sets how invalid JSON or non-object roots are handled. Defaults to throwing.</summary>
    public JsonSettingsCorruptFileBehavior CorruptFileBehavior { get; set; }

    /// <summary>Gets or sets a factory for fresh defaults, invoked while holding the lock.</summary>
    public Func<JsonObject> DefaultFactory { get; set; } = static () => new JsonObject();

    /// <summary>
    /// Gets or sets an optional migration factory for missing or empty files.
    /// Returning null falls back to the default factory. Reads do not persist the migrated document.
    /// </summary>
    public Func<JsonObject?>? Migration { get; set; }
}