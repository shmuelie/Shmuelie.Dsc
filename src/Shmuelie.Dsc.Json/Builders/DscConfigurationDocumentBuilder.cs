using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Fluent, NativeAOT-compatible builder for authoring <see cref="DscConfigurationDocument"/> graphs programmatically.
/// </summary>
public sealed class DscConfigurationDocumentBuilder
{
    /// <summary>
    /// The default canonical DSC v3 bundled configuration document schema URI.
    /// </summary>
    public const string DefaultSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    private string _schema;
    private string? _contentVersion;
    private DscConfigurationDirectives? _directives;
    private DscMetadata? _metadata;
    private Dictionary<string, DscParameter>? _parameters;
    private Dictionary<string, JsonElement>? _variables;
    private List<DscUserFunction>? _functions;
    private Dictionary<string, DscOutput>? _outputs;
    private readonly List<DscConfigurationResource> _resources = [];

    /// <summary>
    /// Initializes a new <see cref="DscConfigurationDocumentBuilder"/>.
    /// </summary>
    /// <param name="schema">The JSON schema URI for <c>$schema</c>. Defaults to <see cref="DefaultSchemaUri"/>.</param>
    public DscConfigurationDocumentBuilder(string schema = DefaultSchemaUri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        _schema = schema;
    }

    /// <summary>
    /// Sets the configuration document <c>$schema</c> URI.
    /// </summary>
    public DscConfigurationDocumentBuilder WithSchema(string schema)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        _schema = schema;
        return this;
    }

    /// <summary>
    /// Sets the optional <c>contentVersion</c> string.
    /// </summary>
    public DscConfigurationDocumentBuilder WithContentVersion(string contentVersion)
    {
        ArgumentNullException.ThrowIfNull(contentVersion);
        _contentVersion = contentVersion;
        return this;
    }

    /// <summary>
    /// Sets the configuration-level execution directives.
    /// </summary>
    public DscConfigurationDocumentBuilder WithDirectives(DscConfigurationDirectives directives)
    {
        ArgumentNullException.ThrowIfNull(directives);
        _directives = directives;
        return this;
    }

    /// <summary>
    /// Sets the document-level metadata object.
    /// </summary>
    public DscConfigurationDocumentBuilder WithMetadata(DscMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _metadata = metadata;
        return this;
    }

    /// <summary>
    /// Sets strongly-typed custom document metadata using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder WithMetadata<TMetadata>(TMetadata metadata, JsonTypeInfo<TMetadata> jsonTypeInfo)
        where TMetadata : DscMetadata
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        _metadata = DscMetadata.FromMetadata(metadata, jsonTypeInfo);
        return this;
    }

    /// <summary>
    /// Attaches a custom metadata property to the document using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder WithMetadataProperty<T>(string propertyName, T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        DscMetadata metadata = DscResourceBuilder.CloneMetadata(_metadata);
        metadata.SetProperty(propertyName, value, jsonTypeInfo);
        _metadata = metadata;
        return this;
    }

    /// <summary>
    /// Adds a parameter definition configured via <see cref="DscParameterBuilder"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddParameter(
        string name,
        DscDataType type,
        Action<DscParameterBuilder>? configure = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        DscParameterBuilder builder = new(type);
        configure?.Invoke(builder);
        return AddParameter(name, builder.Build());
    }

    /// <summary>
    /// Adds a pre-constructed <see cref="DscParameter"/> definition.
    /// </summary>
    public DscConfigurationDocumentBuilder AddParameter(string name, DscParameter parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(parameter);
        _parameters ??= new Dictionary<string, DscParameter>(StringComparer.Ordinal);
        _parameters[name] = parameter;
        return this;
    }

    /// <summary>
    /// Adds a variable with a raw <see cref="JsonElement"/> value.
    /// </summary>
    public DscConfigurationDocumentBuilder AddVariable(string name, JsonElement value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _variables ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        _variables[name] = value.Clone();
        return this;
    }

    /// <summary>
    /// Adds a string variable.
    /// </summary>
    public DscConfigurationDocumentBuilder AddVariable(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return AddVariable(name, DscBuilderJson.SerializeString(value));
    }

    /// <summary>
    /// Adds an integer variable.
    /// </summary>
    public DscConfigurationDocumentBuilder AddVariable(string name, long value)
    {
        return AddVariable(name, DscBuilderJson.SerializeInt64(value));
    }

    /// <summary>
    /// Adds a boolean variable.
    /// </summary>
    public DscConfigurationDocumentBuilder AddVariable(string name, bool value)
    {
        return AddVariable(name, DscBuilderJson.SerializeBoolean(value));
    }

    /// <summary>
    /// Adds a variable serialized via <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddVariable<T>(string name, T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        return AddVariable(name, JsonSerializer.SerializeToElement(value, jsonTypeInfo));
    }

    /// <summary>
    /// Adds a user-defined function namespace to the configuration document.
    /// </summary>
    public DscConfigurationDocumentBuilder AddFunction(DscUserFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        _functions ??= [];
        _functions.Add(function);
        return this;
    }

    /// <summary>
    /// Adds an output declaration configured via <see cref="DscOutputBuilder"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddOutput(
        string name,
        DscDataType type,
        string? valueExpression = null,
        Action<DscOutputBuilder>? configure = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        DscOutputBuilder builder = new(type, valueExpression);
        configure?.Invoke(builder);
        return AddOutput(name, builder.Build());
    }

    /// <summary>
    /// Adds a pre-constructed <see cref="DscOutput"/> declaration.
    /// </summary>
    public DscConfigurationDocumentBuilder AddOutput(string name, DscOutput output)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(output);
        _outputs ??= new Dictionary<string, DscOutput>(StringComparer.Ordinal);
        _outputs[name] = output;
        return this;
    }

    /// <summary>
    /// Adds an untyped <see cref="DscConfigurationResource"/> to the document.
    /// </summary>
    public DscConfigurationDocumentBuilder AddResource(DscConfigurationResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        _resources.Add(new DscResourceBuilder(resource).Build());
        return this;
    }

    /// <summary>
    /// Adds an untyped <see cref="DscConfigurationResource"/> to the document with additional resource configuration.
    /// </summary>
    public DscConfigurationDocumentBuilder AddResource(
        DscConfigurationResource resource,
        Action<DscResourceBuilder>? configure)
    {
        ArgumentNullException.ThrowIfNull(resource);
        DscResourceBuilder builder = new(resource);
        configure?.Invoke(builder);
        _resources.Add(builder.Build());
        return this;
    }

    /// <summary>
    /// Adds an untyped <see cref="DscConfigurationResource"/> to the document and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddResource(
        DscConfigurationResource resource,
        out DscResourceReference reference)
    {
        return AddResource(resource, out reference, configure: null);
    }

    /// <summary>
    /// Adds an untyped <see cref="DscConfigurationResource"/> to the document with additional configuration and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddResource(
        DscConfigurationResource resource,
        out DscResourceReference reference,
        Action<DscResourceBuilder>? configure)
    {
        ArgumentNullException.ThrowIfNull(resource);
        reference = DscResourceReference.From(resource);
        return AddResource(resource, configure);
    }

    /// <summary>
    /// Adds a strongly-typed resource (from <c>Shmuelie.Dsc.Resources</c> or any provider package) via <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddResource<TResource>(
        TResource resource,
        JsonTypeInfo<TResource> jsonTypeInfo)
        where TResource : DscConfigurationResourceBase
    {
        return AddResource(resource, jsonTypeInfo, configure: null);
    }

    /// <summary>
    /// Adds a strongly-typed resource (from <c>Shmuelie.Dsc.Resources</c> or any provider package) via <paramref name="jsonTypeInfo"/> with additional configuration.
    /// </summary>
    public DscConfigurationDocumentBuilder AddResource<TResource>(
        TResource resource,
        JsonTypeInfo<TResource> jsonTypeInfo,
        Action<DscResourceBuilder>? configure)
        where TResource : DscConfigurationResourceBase
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        DscConfigurationResource converted = DscConfigurationResource.FromResource(resource, jsonTypeInfo);
        return AddResource(converted, configure);
    }

    /// <summary>
    /// Adds a strongly-typed resource via <paramref name="jsonTypeInfo"/> and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddResource<TResource>(
        TResource resource,
        JsonTypeInfo<TResource> jsonTypeInfo,
        out DscResourceReference reference)
        where TResource : DscConfigurationResourceBase
    {
        return AddResource(resource, jsonTypeInfo, out reference, configure: null);
    }

    /// <summary>
    /// Adds a strongly-typed resource via <paramref name="jsonTypeInfo"/> with additional configuration and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddResource<TResource>(
        TResource resource,
        JsonTypeInfo<TResource> jsonTypeInfo,
        out DscResourceReference reference,
        Action<DscResourceBuilder>? configure)
        where TResource : DscConfigurationResourceBase
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        reference = DscResourceReference.From(resource);
        return AddResource(resource, jsonTypeInfo, configure);
    }

    /// <summary>
    /// Adds a <c>Microsoft.DSC/Group</c> resource configured via <see cref="DscGroupResourceBuilder"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddGroup(string name, Action<DscGroupResourceBuilder> configure)
    {
        return AddGroup(name, configure, out _);
    }

    /// <summary>
    /// Adds a <c>Microsoft.DSC/Group</c> resource configured via <see cref="DscGroupResourceBuilder"/>
    /// and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddGroup(
        string name,
        Action<DscGroupResourceBuilder> configure,
        out DscResourceReference reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(configure);

        DscGroupResourceBuilder builder = new(name, _schema);
        configure(builder);
        DscGroupResource group = builder.Build();
        reference = builder.Reference;
        _resources.Add(DscConfigurationResource.FromResource(group, DscJsonSerializerContext.Default.DscGroupResource));
        return this;
    }

    /// <summary>
    /// Adds a <c>Microsoft.DSC/Include</c> resource referencing <paramref name="configurationFile"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddInclude(string name, string configurationFile)
    {
        return AddInclude(name, configurationFile, out _, parametersFile: null, configure: null);
    }

    /// <summary>
    /// Adds a <c>Microsoft.DSC/Include</c> resource referencing <paramref name="configurationFile"/> with optional parameters file and resource configuration.
    /// </summary>
    public DscConfigurationDocumentBuilder AddInclude(
        string name,
        string configurationFile,
        string? parametersFile,
        Action<DscResourceBuilder>? configure)
    {
        return AddInclude(name, configurationFile, out _, parametersFile, configure);
    }

    /// <summary>
    /// Adds a <c>Microsoft.DSC/Include</c> resource referencing <paramref name="configurationFile"/>
    /// and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddInclude(
        string name,
        string configurationFile,
        out DscResourceReference reference)
    {
        return AddInclude(name, configurationFile, out reference, parametersFile: null, configure: null);
    }

    /// <summary>
    /// Adds a <c>Microsoft.DSC/Include</c> resource referencing <paramref name="configurationFile"/>
    /// with optional parameters file and resource configuration, and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscConfigurationDocumentBuilder AddInclude(
        string name,
        string configurationFile,
        out DscResourceReference reference,
        string? parametersFile,
        Action<DscResourceBuilder>? configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(configurationFile);

        DscIncludeResource include = new()
        {
            Name = name,
            Properties = new DscIncludeProperties
            {
                ConfigurationFile = configurationFile,
                ParametersFile = parametersFile
            }
        };

        return AddResource(include, DscJsonSerializerContext.Default.DscIncludeResource, out reference, configure);
    }

    /// <summary>
    /// Builds the configured <see cref="DscConfigurationDocument"/>.
    /// </summary>
    public DscConfigurationDocument Build()
    {
        return new DscConfigurationDocument
        {
            Schema = _schema,
            ContentVersion = _contentVersion,
            Directives = _directives,
            Metadata = _metadata,
            Parameters = _parameters is null ? null : new Dictionary<string, DscParameter>(_parameters, StringComparer.Ordinal),
            Variables = _variables is null ? null : new Dictionary<string, JsonElement>(_variables, StringComparer.Ordinal),
            Functions = _functions?.ToArray(),
            Outputs = _outputs is null ? null : new Dictionary<string, DscOutput>(_outputs, StringComparer.Ordinal),
            Resources = _resources.ToArray()
        };
    }
}