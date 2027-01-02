using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Settings;

/// <summary>
/// Implements get, test, set and whatIf for JSON-file-backed settings resources with source-generated schema support.
/// </summary>
/// <typeparam name="TProperties">The source-generated resource properties and schema model.</typeparam>
public abstract class JsonSettingsResourceHandlerBase<TProperties> : DscSchemaResourceHandlerBase<TProperties>
    where TProperties : class, IDscJsonSchemaProvider
{
    private readonly JsonTypeInfo<TProperties> _typeInfo;
    private readonly AsyncLocal<IReadOnlySet<string>?> _suppliedNames = new();

    /// <summary>Initializes the handler with source-generated JSON metadata.</summary>
    protected JsonSettingsResourceHandlerBase(JsonTypeInfo<TProperties> propertiesTypeInfo)
        : base(propertiesTypeInfo)
    {
        _typeInfo = propertiesTypeInfo;
    }

    /// <inheritdoc/>
    public override DscResourceCapabilities Capabilities => base.Capabilities | DscResourceCapabilities.WhatIf;

    /// <summary>Resolves the settings store for the requested resource. Routing properties can select a file.</summary>
    protected abstract JsonSettingsFileStore GetFileStore(TProperties desired);

    /// <summary>
    /// Selects the settings object managed by this resource, optionally creating a nested object.
    /// The default implementation manages the document root.
    /// </summary>
    protected virtual JsonObject GetSettingsObject(JsonObject document, TProperties desired) => document;

    /// <summary>Gets managed JSON names, excluding any routing-only properties in an override.</summary>
    protected virtual IReadOnlySet<string> GetManagedPropertyNames(TProperties desired, IReadOnlySet<string> suppliedPropertyNames) =>
        suppliedPropertyNames;

    /// <summary>Projects current settings into the resource model. Override to supply routing-only values.</summary>
    protected virtual TProperties GetActualState(JsonObject settings, TProperties desired) =>
        settings.Deserialize(_typeInfo) ?? throw new JsonException("Settings projection deserialized to null.");

    /// <summary>Validates the patched settings before writing or returning a whatIf projection.</summary>
    protected virtual void ValidateSettings(JsonObject settings, TProperties desired)
    {
    }

    /// <inheritdoc/>
    protected override TProperties DeserializeRequired(JsonElement? properties)
    {
        if (properties is { ValueKind: JsonValueKind.Object } input)
        {
            _suppliedNames.Value = input.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        }

        return base.DeserializeRequired(properties);
    }

    /// <inheritdoc/>
    protected override async Task<TProperties> GetCoreAsync(
        TProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        JsonObject document = await GetFileStore(desired).ReadAsync(cancellationToken).ConfigureAwait(false);
        return GetActualState(GetSettingsObject(document, desired), desired);
    }

    /// <inheritdoc/>
    protected override async Task<DscResourceTestResult<TProperties>> TestCoreAsync(
        TProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        JsonObject document = await GetFileStore(desired).ReadAsync(cancellationToken).ConfigureAwait(false);
        JsonObject before = GetSettingsObject(document, desired);
        JsonObject after = Patch(before, desired);
        IReadOnlyList<string> differences = JsonSettingsPatcher.GetDifferingProperties(before, after);
        return new(GetActualState(before, desired), differences.Count == 0, differences);
    }

    /// <inheritdoc/>
    protected override async Task<DscResourceSetResult<TProperties>> SetCoreAsync(
        TProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        JsonSettingsFileStore store = GetFileStore(desired);
        DscResourceSetResult<TProperties>? result = null;
        JsonObject Apply(JsonObject document)
        {
            JsonObject before = GetSettingsObject(document, desired);
            JsonObject after = Patch(before, desired);
            ValidateSettings(after, desired);
            IReadOnlyList<string> differences = JsonSettingsPatcher.GetDifferingProperties(before, after);
            result = new(GetActualState(before, desired), GetActualState(after, desired), differences);
            before.Clear();
            foreach (KeyValuePair<string, JsonNode?> property in after)
            {
                before[property.Key] = property.Value?.DeepClone();
            }

            return document;
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            Apply(await store.ReadAsync(cancellationToken).ConfigureAwait(false));
        }
        else
        {
            await store.UpdateAsync(Apply, () => result!.ChangedProperties.Count != 0, cancellationToken).ConfigureAwait(false);
        }

        return result!;
    }

    private JsonObject Patch(JsonObject before, TProperties desired)
    {
        IReadOnlySet<string> supplied = _suppliedNames.Value ??
            throw new InvalidOperationException("Resource operations require deserialized input.");
        return JsonSettingsPatcher.Patch(before, desired, _typeInfo, GetManagedPropertyNames(desired, supplied));
    }
}