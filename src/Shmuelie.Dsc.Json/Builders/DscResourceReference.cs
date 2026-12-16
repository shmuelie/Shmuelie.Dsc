namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies a DSC resource instance by its type and instance name for generating canonical <c>dependsOn</c> expressions.
/// </summary>
public readonly record struct DscResourceReference
{
    /// <summary>
    /// Initializes a new <see cref="DscResourceReference"/>.
    /// </summary>
    /// <param name="type">The fully qualified DSC resource type name.</param>
    /// <param name="name">The resource instance name.</param>
    /// <exception cref="ArgumentException"><paramref name="type"/> or <paramref name="name"/> is null or whitespace.</exception>
    public DscResourceReference(string type, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Type = type;
        Name = name;
    }

    /// <summary>
    /// Gets the fully qualified DSC resource type name.
    /// </summary>
    public string Type { get; }

    /// <summary>
    /// Gets the resource instance name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Creates a <see cref="DscResourceReference"/> from an existing <see cref="DscConfigurationResourceBase"/> instance.
    /// </summary>
    /// <param name="resource">The resource instance to reference.</param>
    /// <returns>A <see cref="DscResourceReference"/> identifying <paramref name="resource"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resource"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="resource"/> has a null or whitespace <see cref="DscConfigurationResourceBase.Name"/>.</exception>
    public static DscResourceReference From(DscConfigurationResourceBase resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        if (string.IsNullOrWhiteSpace(resource.Name))
        {
            throw new ArgumentException("A resource must have a non-empty Name to be referenced in dependsOn.", nameof(resource));
        }

        return new DscResourceReference(resource.Type, resource.Name);
    }

    /// <summary>
    /// Formats the canonical DSC <c>resourceId</c> dependency expression: <c>[resourceId('&lt;type&gt;', '&lt;name&gt;')]</c>.
    /// </summary>
    /// <returns>The canonical <c>[resourceId(...)]</c> expression string.</returns>
    public string ToResourceIdExpression()
    {
        return ResourceId(Type, Name);
    }

    /// <summary>
    /// Formats a canonical DSC <c>resourceId</c> expression for <paramref name="type"/> and <paramref name="name"/>.
    /// </summary>
    /// <param name="type">The fully qualified DSC resource type name.</param>
    /// <param name="name">The resource instance name.</param>
    /// <returns>The canonical <c>[resourceId(...)]</c> expression string.</returns>
    public static string ResourceId(string type, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return $"[resourceId('{EscapeSingleQuotes(type)}', '{EscapeSingleQuotes(name)}')]";
    }

    private static string EscapeSingleQuotes(string value)
    {
        return value.Replace("'", "''", StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return ToResourceIdExpression();
    }
}