using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Hosting;

/// <summary>
/// Transport-agnostic contract implemented by a hosted DSC v3 resource.
/// </summary>
public interface IDscResourceHandler
{
    /// <summary>Gets the canonical DSC resource type identifier (for example, <c>Shmuelie.Dsc.FileSystem/Directory</c>).</summary>
    string ResourceType { get; }

    /// <summary>Gets the CLI subcommand name used to address this resource (for example, <c>directory</c>).</summary>
    string CommandName { get; }

    /// <summary>Gets a concise human-readable description of the resource.</summary>
    string Description { get; }

    /// <summary>Gets optional searchable tags included in generated manifests.</summary>
    IReadOnlyList<string> Tags { get; }

    /// <summary>Gets the set of operations implemented by this resource.</summary>
    DscResourceCapabilities Capabilities { get; }

    /// <summary>Gets a value indicating whether <c>set</c> performs its own pretest.</summary>
    bool ImplementsPretest { get; }

    /// <summary>Gets a value indicating whether <c>set</c> directly handles <c>_exist</c>.</summary>
    bool HandlesExist { get; }

    /// <summary>Gets the resource's JSON Schema document as UTF-8 JSON text.</summary>
    string JsonSchemaText { get; }

    /// <summary>Handles the <c>get</c> operation.</summary>
    Task<DscGetResponse> GetAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken);

    /// <summary>Handles the <c>test</c> operation.</summary>
    Task<DscTestResponse> TestAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken);

    /// <summary>Handles the <c>set</c> (and optionally <c>whatIf</c>) operation.</summary>
    Task<DscSetResponse> SetAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken);

    /// <summary>Handles the <c>delete</c> operation.</summary>
    Task DeleteAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken);

    /// <summary>Handles the <c>export</c> operation.</summary>
    Task<DscConfigurationDocument> ExportAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken);
}

/// <summary>
/// Strongly-typed, NativeAOT-compatible base class for implementing a dual-transport (CLI and JSON-RPC) DSC v3 resource.
/// </summary>
/// <typeparam name="TProperties">The source-generated properties model type.</typeparam>
public abstract class DscResourceHandlerBase<TProperties> : IDscResourceHandler
    where TProperties : class
{
    private readonly JsonTypeInfo<TProperties> _propertiesTypeInfo;

    /// <summary>
    /// Initializes a new instance of the <see cref="DscResourceHandlerBase{TProperties}"/> class.
    /// </summary>
    protected DscResourceHandlerBase(JsonTypeInfo<TProperties> propertiesTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(propertiesTypeInfo);
        _propertiesTypeInfo = propertiesTypeInfo;
    }

    /// <inheritdoc/>
    public abstract string ResourceType { get; }

    /// <inheritdoc/>
    public abstract string CommandName { get; }

    /// <inheritdoc/>
    public abstract string Description { get; }

    /// <inheritdoc/>
    public virtual IReadOnlyList<string> Tags => [];

    /// <inheritdoc/>
    public virtual DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set;

    /// <inheritdoc/>
    public virtual bool ImplementsPretest => true;

    /// <inheritdoc/>
    public virtual bool HandlesExist => false;

    /// <inheritdoc/>
    public abstract string JsonSchemaText { get; }

    /// <summary>
    /// Implements the strongly-typed <c>get</c> operation.
    /// </summary>
    protected abstract Task<TProperties> GetCoreAsync(
        TProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken);

    /// <summary>
    /// Implements the strongly-typed <c>test</c> operation.
    /// </summary>
    protected abstract Task<DscResourceTestResult<TProperties>> TestCoreAsync(
        TProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken);

    /// <summary>
    /// Implements the strongly-typed <c>set</c> (and optionally <c>whatIf</c>) operation.
    /// </summary>
    protected abstract Task<DscResourceSetResult<TProperties>> SetCoreAsync(
        TProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken);

    /// <summary>
    /// Implements the strongly-typed <c>delete</c> operation when <see cref="DscResourceCapabilities.Delete"/> is supported.
    /// </summary>
    protected virtual Task DeleteCoreAsync(
        TProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        throw new DscResourceUnsupportedException($"Operation 'delete' is not supported by '{ResourceType}'.");
    }

    /// <summary>
    /// Implements the strongly-typed <c>export</c> operation when <see cref="DscResourceCapabilities.Export"/> is supported.
    /// </summary>
    protected virtual Task<DscConfigurationDocument> ExportCoreAsync(
        TProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        throw new DscResourceUnsupportedException($"Operation 'export' is not supported by '{ResourceType}'.");
    }

    /// <inheritdoc/>
    public async Task<DscGetResponse> GetAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        TProperties desired = DeserializeRequired(properties);
        TProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscGetResponse
        {
            ActualState = SerializeProperties(actual)
        };
    }

    /// <inheritdoc/>
    public async Task<DscTestResponse> TestAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        TProperties desired = DeserializeRequired(properties);
        DscResourceTestResult<TProperties> result = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscTestResponse
        {
            DesiredState = SerializeProperties(desired),
            ActualState = SerializeProperties(result.ActualState),
            InDesiredState = result.InDesiredState,
            DifferingProperties = result.DifferingProperties
        };
    }

    /// <inheritdoc/>
    public async Task<DscSetResponse> SetAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        TProperties desired = DeserializeRequired(properties);
        DscResourceSetResult<TProperties> result = await SetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscSetResponse
        {
            BeforeState = SerializeProperties(result.BeforeState),
            AfterState = SerializeProperties(result.AfterState),
            ChangedProperties = result.ChangedProperties
        };
    }

    /// <inheritdoc/>
    public Task DeleteAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        TProperties desired = DeserializeRequired(properties);
        return DeleteCoreAsync(desired, context, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<DscConfigurationDocument> ExportAsync(JsonElement? properties, DscResourceContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        TProperties? filter = properties is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined }
            ? DeserializeRequired(properties)
            : null;
        return ExportCoreAsync(filter, context, cancellationToken);
    }

    /// <summary>
    /// Deserializes a required resource input object using the source-generated metadata.
    /// Override to capture explicitly supplied properties before deserialization.
    /// </summary>
    protected virtual TProperties DeserializeRequired(JsonElement? properties)
    {
        if (properties is not { ValueKind: JsonValueKind.Object } element)
        {
            throw new DscResourceInputException($"Resource '{ResourceType}' requires a JSON object input payload.");
        }

        try
        {
            TProperties? deserialized = element.Deserialize(_propertiesTypeInfo);
            return deserialized ?? throw new DscResourceInputException($"Resource '{ResourceType}' input payload deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new DscResourceInputException($"Invalid JSON input for '{ResourceType}': {ex.Message}", ex);
        }
    }

    private JsonElement SerializeProperties(TProperties properties)
    {
        return JsonSerializer.SerializeToElement(properties, _propertiesTypeInfo);
    }
}

/// <summary>
/// Convenience base class for <see cref="DscResourceHandlerBase{TProperties}"/> implementations whose properties type
/// implements <see cref="IDscJsonSchemaProvider"/> (for example, via <c>Shmuelie.Dsc.SchemaGen</c>).
/// </summary>
/// <typeparam name="TProperties">The source-generated properties model type implementing <see cref="IDscJsonSchemaProvider"/>.</typeparam>
public abstract class DscSchemaResourceHandlerBase<TProperties> : DscResourceHandlerBase<TProperties>
    where TProperties : class, IDscJsonSchemaProvider
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DscSchemaResourceHandlerBase{TProperties}"/> class.
    /// </summary>
    protected DscSchemaResourceHandlerBase(JsonTypeInfo<TProperties> propertiesTypeInfo)
        : base(propertiesTypeInfo)
    {
    }

    /// <inheritdoc/>
    public override string JsonSchemaText => TProperties.JsonSchema;
}