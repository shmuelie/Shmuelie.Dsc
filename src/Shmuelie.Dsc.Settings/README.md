# Shmuelie.Dsc.Settings

Trim-safe, NativeAOT-compatible JSON settings storage and partial DSC v3 resource updates for .NET 10 and .NET 11.

## Atomic settings transactions

```csharp
using System.Text.Json.Nodes;
using Shmuelie.Dsc.Settings;

var store = new JsonSettingsFileStore("settings.json", new()
{
    WriteIndented = true,
    OwnerOnlyPermissions = true,
    LockTimeout = TimeSpan.FromSeconds(10),
    DefaultFactory = () => new JsonObject { ["theme"] = "system" }
});

await store.UpdateAsync(settings =>
{
    settings["theme"] = "dark";
    return settings;
});
```

`Read`, `Write`, and `Update` hold a cross-process lock for the whole operation. Async counterparts run the complete synchronous transaction on one worker thread, preserving Windows mutex ownership. Updaters must not recursively access the same store.

Windows uses a SHA-256-keyed `Local\Shmuelie.Dsc.JsonSettings.<hash>` mutex, recovers abandoned ownership, and normalizes full-path casing. Unix and macOS use an exclusive `<path>.lock` stream with retries. The lock file remains on disk to prevent inode replacement races. All cooperating processes must use the same full path; symlink and hard-link aliases are not resolved. Windows locks are session-local.

Writes use a same-directory temporary file, UTF-8 without BOM, a disk flush, then atomic replacement. Optional owner-only permissions use protected Windows ACLs or Unix mode `0600`. These permissions apply to written settings files, not their parent directory.

Missing and empty files use `DefaultFactory` by default; corrupted JSON and non-object roots throw. Configure `MissingFileBehavior`, `EmptyFileBehavior`, and `CorruptFileBehavior` independently. `Migration` runs for missing or empty files, with a null result falling back to defaults. Reads never persist recovered or migrated settings; a successful update does.

## Non-destructive projections

`JsonSettingsPatcher.Patch` uses caller-supplied `JsonTypeInfo<TResource>`, returns a copy, and preserves unmanaged root and nested sibling keys. Objects merge recursively; arrays and scalars replace. Supply the explicitly present top-level JSON property names to distinguish omitted values from explicit null or default resets, including values suppressed by serializer ignore conditions. Without that set, only serialized properties are patched.

`GetDifferingProperties` returns sorted top-level differences using canonical JSON comparison.

## Settings resources

Derive from `JsonSettingsResourceHandlerBase<TProperties>`, where the model implements `IDscJsonSchemaProvider`, and pass a source-generated JSON context's type information. Implement `ResourceType`, `CommandName`, `Description`, and `GetFileStore`; get/test/set/whatIf and schema support are provided.

Override `GetManagedPropertyNames` to exclude routing properties such as a configuration path, `GetSettingsObject` to select a nested section, `GetActualState` to populate routing values in results, and `ValidateSettings` to reject candidates before persistence. Raw top-level property names are captured before deserialization and isolated per asynchronous invocation. WhatIf predicts state without writing the settings file.
