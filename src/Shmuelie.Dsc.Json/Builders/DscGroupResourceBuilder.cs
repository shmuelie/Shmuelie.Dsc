using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Fluent builder for constructing <see cref="DscGroupResource"/> instances with nested resources,
/// dependencies, metadata, and configuration document properties.
/// </summary>
public sealed class DscGroupResourceBuilder
{
    private readonly string _name;
    private readonly DscConfigurationDocumentBuilder _documentBuilder;
    private readonly List<string> _dependsOn = [];
    private readonly HashSet<string> _dependsOnSet = new(StringComparer.Ordinal);
    private DscMetadata? _metadata;
    private string? _condition;
    private string? _requireVersion;
    private DscCopy? _copy;
    private DscResourceDirectives? _directives;

    /// <summary>
    /// Initializes a new <see cref="DscGroupResourceBuilder"/> with the specified instance <paramref name="name"/>.
    /// </summary>
    /// <param name="name">The friendly instance name of the group resource.</param>
    /// <param name="schema">The JSON schema URI for the nested configuration document.</param>
    public DscGroupResourceBuilder(string name, string schema = DscConfigurationDocumentBuilder.DefaultSchemaUri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _name = name;
        _documentBuilder = new DscConfigurationDocumentBuilder(schema);
    }

    /// <summary>
    /// Gets the <see cref="DscResourceReference"/> identifying this group resource.
    /// </summary>
    public DscResourceReference Reference => new(DscGroupResource.ResourceType, _name);

    /// <summary>
    /// Overrides the JSON schema URI of the nested configuration document.
    /// </summary>
    public DscGroupResourceBuilder WithSchema(string schema)
    {
        _documentBuilder.WithSchema(schema);
        return this;
    }

    /// <summary>
    /// Adds a canonical <c>[resourceId('&lt;type&gt;', '&lt;name&gt;')]</c> dependency on <paramref name="reference"/>.
    /// </summary>
    public DscGroupResourceBuilder DependsOn(DscResourceReference reference)
    {
        return DependsOnExpression(reference.ToResourceIdExpression());
    }

    /// <summary>
    /// Adds a canonical <c>[resourceId('&lt;type&gt;', '&lt;name&gt;')]</c> dependency on <paramref name="resource"/>.
    /// </summary>
    public DscGroupResourceBuilder DependsOn(DscConfigurationResourceBase resource)
    {
        return DependsOn(DscResourceReference.From(resource));
    }

    /// <summary>
    /// Adds a canonical <c>[resourceId('&lt;type&gt;', '&lt;name&gt;')]</c> dependency by type and name.
    /// </summary>
    public DscGroupResourceBuilder DependsOn(string resourceType, string resourceName)
    {
        return DependsOnExpression(DscResourceReference.ResourceId(resourceType, resourceName));
    }

    /// <summary>
    /// Adds a raw <c>dependsOn</c> expression string to the group resource.
    /// </summary>
    public DscGroupResourceBuilder DependsOnExpression(string expression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        if (_dependsOnSet.Add(expression))
        {
            _dependsOn.Add(expression);
        }

        return this;
    }

    /// <summary>
    /// Sets the metadata object on the group resource.
    /// </summary>
    public DscGroupResourceBuilder WithMetadata(DscMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _metadata = metadata;
        return this;
    }

    /// <summary>
    /// Sets strongly-typed custom metadata on the group resource using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscGroupResourceBuilder WithMetadata<TMetadata>(TMetadata metadata, JsonTypeInfo<TMetadata> jsonTypeInfo)
        where TMetadata : DscMetadata
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        _metadata = DscMetadata.FromMetadata(metadata, jsonTypeInfo);
        return this;
    }

    /// <summary>
    /// Attaches a custom metadata property to the group resource using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscGroupResourceBuilder WithMetadataProperty<T>(string propertyName, T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        DscMetadata metadata = DscResourceBuilder.CloneMetadata(_metadata);
        metadata.SetProperty(propertyName, value, jsonTypeInfo);
        _metadata = metadata;
        return this;
    }

    /// <summary>
    /// Sets the optional condition expression on the group resource.
    /// </summary>
    public DscGroupResourceBuilder WithCondition(string condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _condition = condition;
        return this;
    }

    /// <summary>
    /// Sets the optional semantic version requirement on the group resource.
    /// </summary>
    public DscGroupResourceBuilder WithRequireVersion(string requireVersion)
    {
        ArgumentNullException.ThrowIfNull(requireVersion);
        _requireVersion = requireVersion;
        return this;
    }

    /// <summary>
    /// Sets the optional copy-loop specification on the group resource.
    /// </summary>
    public DscGroupResourceBuilder WithCopy(DscCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        _copy = copy;
        return this;
    }

    /// <summary>
    /// Sets resource-level execution directives on the group resource.
    /// </summary>
    public DscGroupResourceBuilder WithDirectives(DscResourceDirectives directives)
    {
        ArgumentNullException.ThrowIfNull(directives);
        _directives = directives;
        return this;
    }

    /// <summary>
    /// Adds a parameter to the nested group configuration document.
    /// </summary>
    public DscGroupResourceBuilder AddParameter(string name, DscDataType type, Action<DscParameterBuilder>? configure = null)
    {
        _documentBuilder.AddParameter(name, type, configure);
        return this;
    }

    /// <summary>
    /// Adds a variable to the nested group configuration document.
    /// </summary>
    public DscGroupResourceBuilder AddVariable<T>(string name, T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        _documentBuilder.AddVariable(name, value, jsonTypeInfo);
        return this;
    }

    /// <summary>
    /// Adds a raw JSON variable to the nested group configuration document.
    /// </summary>
    public DscGroupResourceBuilder AddVariable(string name, JsonElement value)
    {
        _documentBuilder.AddVariable(name, value);
        return this;
    }

    /// <summary>
    /// Adds a string variable to the nested group configuration document.
    /// </summary>
    public DscGroupResourceBuilder AddVariable(string name, string value)
    {
        _documentBuilder.AddVariable(name, value);
        return this;
    }

    /// <summary>
    /// Adds an untyped resource to the nested group configuration document.
    /// </summary>
    public DscGroupResourceBuilder AddResource(DscConfigurationResource resource)
    {
        _documentBuilder.AddResource(resource);
        return this;
    }

    /// <summary>
    /// Adds an untyped resource to the nested group configuration document with additional resource configuration.
    /// </summary>
    public DscGroupResourceBuilder AddResource(
        DscConfigurationResource resource,
        Action<DscResourceBuilder>? configure)
    {
        _documentBuilder.AddResource(resource, configure);
        return this;
    }

    /// <summary>
    /// Adds an untyped resource to the nested group configuration document and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscGroupResourceBuilder AddResource(
        DscConfigurationResource resource,
        out DscResourceReference reference)
    {
        _documentBuilder.AddResource(resource, out reference);
        return this;
    }

    /// <summary>
    /// Adds an untyped resource to the nested group configuration document with additional configuration and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscGroupResourceBuilder AddResource(
        DscConfigurationResource resource,
        out DscResourceReference reference,
        Action<DscResourceBuilder>? configure)
    {
        _documentBuilder.AddResource(resource, out reference, configure);
        return this;
    }

    /// <summary>
    /// Adds a strongly-typed resource to the nested group configuration document via <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscGroupResourceBuilder AddResource<TResource>(
        TResource resource,
        JsonTypeInfo<TResource> jsonTypeInfo)
        where TResource : DscConfigurationResourceBase
    {
        _documentBuilder.AddResource(resource, jsonTypeInfo);
        return this;
    }

    /// <summary>
    /// Adds a strongly-typed resource to the nested group configuration document via <paramref name="jsonTypeInfo"/> with additional configuration.
    /// </summary>
    public DscGroupResourceBuilder AddResource<TResource>(
        TResource resource,
        JsonTypeInfo<TResource> jsonTypeInfo,
        Action<DscResourceBuilder>? configure)
        where TResource : DscConfigurationResourceBase
    {
        _documentBuilder.AddResource(resource, jsonTypeInfo, configure);
        return this;
    }

    /// <summary>
    /// Adds a strongly-typed resource to the nested group configuration document via <paramref name="jsonTypeInfo"/>
    /// and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscGroupResourceBuilder AddResource<TResource>(
        TResource resource,
        JsonTypeInfo<TResource> jsonTypeInfo,
        out DscResourceReference reference)
        where TResource : DscConfigurationResourceBase
    {
        _documentBuilder.AddResource(resource, jsonTypeInfo, out reference);
        return this;
    }

    /// <summary>
    /// Adds a strongly-typed resource to the nested group configuration document via <paramref name="jsonTypeInfo"/> with additional configuration
    /// and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscGroupResourceBuilder AddResource<TResource>(
        TResource resource,
        JsonTypeInfo<TResource> jsonTypeInfo,
        out DscResourceReference reference,
        Action<DscResourceBuilder>? configure)
        where TResource : DscConfigurationResourceBase
    {
        _documentBuilder.AddResource(resource, jsonTypeInfo, out reference, configure);
        return this;
    }

    /// <summary>
    /// Adds a nested <see cref="DscGroupResource"/> to this group's configuration document.
    /// </summary>
    public DscGroupResourceBuilder AddGroup(string name, Action<DscGroupResourceBuilder> configure)
    {
        _documentBuilder.AddGroup(name, configure);
        return this;
    }

    /// <summary>
    /// Adds a nested <see cref="DscGroupResource"/> to this group's configuration document and outputs its <see cref="DscResourceReference"/>.
    /// </summary>
    public DscGroupResourceBuilder AddGroup(string name, Action<DscGroupResourceBuilder> configure, out DscResourceReference reference)
    {
        _documentBuilder.AddGroup(name, configure, out reference);
        return this;
    }

    /// <summary>
    /// Builds the configured <see cref="DscGroupResource"/>.
    /// </summary>
    public DscGroupResource Build()
    {
        return new DscGroupResource
        {
            Name = _name,
            DependsOn = _dependsOn.Count > 0 ? _dependsOn.ToArray() : null,
            Metadata = _metadata,
            Condition = _condition,
            RequireVersion = _requireVersion,
            Copy = _copy,
            Directives = _directives,
            Properties = _documentBuilder.Build()
        };
    }
}