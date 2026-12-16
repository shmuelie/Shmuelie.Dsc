using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Fluent builder for configuring dependencies, metadata, conditions, and directives on a resource instance.
/// </summary>
public sealed class DscResourceBuilder
{
    private DscConfigurationResource _resource;
    private readonly List<string> _dependsOn = [];
    private readonly HashSet<string> _dependsOnSet = new(StringComparer.Ordinal);
    private DscMetadata? _metadata;
    private string? _condition;
    private string? _requireVersion;
    private DscCopy? _copy;
    private DscResourceDirectives? _directives;

    internal DscResourceBuilder(DscConfigurationResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        _resource = resource;
        _metadata = resource.Metadata;
        _condition = resource.Condition;
        _requireVersion = resource.RequireVersion;
        _copy = resource.Copy;
        _directives = resource.Directives;

        if (resource.DependsOn is not null)
        {
            foreach (string dependency in resource.DependsOn)
            {
                AddDependencyExpressionCore(dependency);
            }
        }
    }

    /// <summary>
    /// Gets the <see cref="DscResourceReference"/> for this resource if it has a non-empty <see cref="DscConfigurationResourceBase.Name"/>.
    /// </summary>
    public DscResourceReference? Reference =>
        string.IsNullOrWhiteSpace(_resource.Name)
            ? null
            : new DscResourceReference(_resource.Type, _resource.Name);

    /// <summary>
    /// Adds a canonical <c>[resourceId('&lt;type&gt;', '&lt;name&gt;')]</c> dependency on <paramref name="reference"/>.
    /// </summary>
    public DscResourceBuilder DependsOn(DscResourceReference reference)
    {
        return DependsOnExpression(reference.ToResourceIdExpression());
    }

    /// <summary>
    /// Adds a canonical <c>[resourceId('&lt;type&gt;', '&lt;name&gt;')]</c> dependency on <paramref name="resource"/>.
    /// </summary>
    public DscResourceBuilder DependsOn(DscConfigurationResourceBase resource)
    {
        return DependsOn(DscResourceReference.From(resource));
    }

    /// <summary>
    /// Adds a canonical <c>[resourceId('&lt;type&gt;', '&lt;name&gt;')]</c> dependency on the resource identified by <paramref name="resourceType"/> and <paramref name="resourceName"/>.
    /// </summary>
    public DscResourceBuilder DependsOn(string resourceType, string resourceName)
    {
        return DependsOnExpression(DscResourceReference.ResourceId(resourceType, resourceName));
    }

    /// <summary>
    /// Adds a raw <c>dependsOn</c> expression string.
    /// </summary>
    public DscResourceBuilder DependsOnExpression(string expression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        AddDependencyExpressionCore(expression);
        return this;
    }

    /// <summary>
    /// Sets the resource metadata object.
    /// </summary>
    public DscResourceBuilder WithMetadata(DscMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _metadata = metadata;
        return this;
    }

    /// <summary>
    /// Sets strongly-typed custom metadata on the resource using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscResourceBuilder WithMetadata<TMetadata>(TMetadata metadata, JsonTypeInfo<TMetadata> jsonTypeInfo)
        where TMetadata : DscMetadata
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        _metadata = DscMetadata.FromMetadata(metadata, jsonTypeInfo);
        return this;
    }

    /// <summary>
    /// Attaches a custom metadata property to the resource using <paramref name="jsonTypeInfo"/>.
    /// </summary>
    public DscResourceBuilder WithMetadataProperty<T>(string propertyName, T value, JsonTypeInfo<T> jsonTypeInfo)
    {
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        DscMetadata metadata = CloneMetadata(_metadata);
        metadata.SetProperty(propertyName, value, jsonTypeInfo);
        _metadata = metadata;
        return this;
    }

    /// <summary>
    /// Sets the optional resource condition expression.
    /// </summary>
    public DscResourceBuilder WithCondition(string condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _condition = condition;
        return this;
    }

    /// <summary>
    /// Sets the optional semantic version requirement expression.
    /// </summary>
    public DscResourceBuilder WithRequireVersion(string requireVersion)
    {
        ArgumentNullException.ThrowIfNull(requireVersion);
        _requireVersion = requireVersion;
        return this;
    }

    /// <summary>
    /// Sets the optional copy-loop specification.
    /// </summary>
    public DscResourceBuilder WithCopy(DscCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        _copy = copy;
        return this;
    }

    /// <summary>
    /// Sets the resource-level execution directives.
    /// </summary>
    public DscResourceBuilder WithDirectives(DscResourceDirectives directives)
    {
        ArgumentNullException.ThrowIfNull(directives);
        _directives = directives;
        return this;
    }

    internal DscConfigurationResource Build()
    {
        _resource = _resource with
        {
            DependsOn = _dependsOn.Count > 0 ? _dependsOn.ToArray() : null,
            Metadata = _metadata,
            Condition = _condition,
            RequireVersion = _requireVersion,
            Copy = _copy,
            Directives = _directives
        };
        return _resource;
    }

    private void AddDependencyExpressionCore(string expression)
    {
        if (_dependsOnSet.Add(expression))
        {
            _dependsOn.Add(expression);
        }
    }

    internal static DscMetadata CloneMetadata(DscMetadata? existing)
    {
        if (existing is null)
        {
            return new DscMetadata();
        }

        Dictionary<string, JsonElement>? clonedExtensionData = null;
        if (existing.ExtensionData is not null)
        {
            clonedExtensionData = new Dictionary<string, JsonElement>(existing.ExtensionData.Count, StringComparer.Ordinal);
            foreach (KeyValuePair<string, JsonElement> kvp in existing.ExtensionData)
            {
                clonedExtensionData[kvp.Key] = kvp.Value.Clone();
            }
        }

        return new DscMetadata
        {
            MicrosoftDsc = existing.MicrosoftDsc,
            ExtensionData = clonedExtensionData
        };
    }
}