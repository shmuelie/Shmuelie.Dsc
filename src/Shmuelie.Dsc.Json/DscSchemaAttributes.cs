namespace Shmuelie.Dsc.Json;

/// <summary>
/// Implemented by DSC resource properties types that expose a compile-time generated JSON Schema document.
/// </summary>
public interface IDscJsonSchemaProvider
{
    /// <summary>
    /// Gets the JSON Schema (<c>draft/2020-12</c>) document describing this resource's properties.
    /// </summary>
    static abstract string JsonSchema { get; }
}

/// <summary>
/// Marks a <see langword="partial"/> DSC resource properties type for compile-time JSON Schema generation
/// by <c>Shmuelie.Dsc.SchemaGen</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class DscResourceSchemaAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the JSON Schema <c>title</c>. Defaults to the C# type name when omitted.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Gets or sets the JSON Schema <c>description</c>. Falls back to <c>[Description]</c> or the type's XML <c>&lt;summary&gt;</c>.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether unknown properties are allowed (<c>additionalProperties</c>). Defaults to <see langword="false"/>.
    /// </summary>
    public bool AdditionalProperties { get; set; }

    /// <summary>
    /// Gets or sets the <c>$schema</c> URI emitted at the root of the generated schema.
    /// Defaults to <c>https://json-schema.org/draft/2020-12/schema</c>.
    /// </summary>
    public string SchemaUri { get; set; } = "https://json-schema.org/draft/2020-12/schema";
}

/// <summary>
/// Specifies DSC JSON Schema metadata and validation constraints for a resource property.
/// Values set here take precedence over standard BCL and XML documentation metadata.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public sealed class DscSchemaPropertyAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the JSON Schema <c>description</c> for this property.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this property is read-only (<c>"readOnly": true</c>).
    /// Read-only properties are automatically excluded from the schema's <c>required</c> array.
    /// </summary>
    public bool ReadOnly { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this property is write-only (<c>"writeOnly": true</c>).
    /// </summary>
    public bool WriteOnly { get; set; }

    /// <summary>
    /// Gets or sets the minimum string length (<c>minLength</c>). Values less than 0 are ignored.
    /// </summary>
    public int MinLength { get; set; } = -1;

    /// <summary>
    /// Gets or sets the maximum string length (<c>maxLength</c>). Values less than 0 are ignored.
    /// </summary>
    public int MaxLength { get; set; } = -1;

    /// <summary>
    /// Gets or sets a regular expression constraint (<c>pattern</c>) for string properties.
    /// </summary>
    public string? Pattern { get; set; }

    /// <summary>
    /// Gets or sets the inclusive minimum value (<c>minimum</c>) for numeric properties. <see cref="double.NaN"/> is ignored.
    /// </summary>
    public double Minimum { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the inclusive maximum value (<c>maximum</c>) for numeric properties. <see cref="double.NaN"/> is ignored.
    /// </summary>
    public double Maximum { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the minimum array length (<c>minItems</c>). Values less than 0 are ignored.
    /// </summary>
    public int MinItems { get; set; } = -1;

    /// <summary>
    /// Gets or sets the maximum array length (<c>maxItems</c>). Values less than 0 are ignored.
    /// </summary>
    public int MaxItems { get; set; } = -1;

    /// <summary>
    /// Gets or sets a value indicating whether array items must be unique (<c>"uniqueItems": true</c>).
    /// </summary>
    public bool UniqueItems { get; set; }

    /// <summary>
    /// Gets or sets the JSON Schema <c>format</c> annotation (for example, <c>uri</c>, <c>uuid</c>, <c>date-time</c>).
    /// </summary>
    public string? Format { get; set; }

    /// <summary>
    /// Gets or sets a raw JSON literal emitted as the property's <c>default</c> value (for example, <c>"true"</c>, <c>"180"</c>, or <c>"\"Limited\""</c>).
    /// </summary>
    public string? DefaultJson { get; set; }

    /// <summary>
    /// Gets or sets an explicit list of allowed string values emitted as the property's <c>enum</c> array.
    /// </summary>
    public string[]? AllowedValues { get; set; }
}

/// <summary>
/// Registers an external or non-<see langword="partial"/> type for compile-time JSON Schema generation on a
/// <see langword="partial"/> schema context class.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
public sealed class DscSchemaForAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DscSchemaForAttribute"/> class.
    /// </summary>
    /// <param name="targetType">The resource properties type to generate a JSON Schema for.</param>
    public DscSchemaForAttribute(Type targetType)
    {
        ArgumentNullException.ThrowIfNull(targetType);
        TargetType = targetType;
    }

    /// <summary>
    /// Gets the resource properties type to generate a JSON Schema for.
    /// </summary>
    public Type TargetType { get; }

    /// <summary>
    /// Gets or sets the JSON Schema <c>title</c>. Defaults to <see cref="TargetType"/>'s name when omitted.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Gets or sets the JSON Schema <c>description</c>.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether unknown properties are allowed (<c>additionalProperties</c>). Defaults to <see langword="false"/>.
    /// </summary>
    public bool AdditionalProperties { get; set; }

    /// <summary>
    /// Gets or sets the <c>$schema</c> URI emitted at the root of the generated schema.
    /// Defaults to <c>https://json-schema.org/draft/2020-12/schema</c>.
    /// </summary>
    public string SchemaUri { get; set; } = "https://json-schema.org/draft/2020-12/schema";

    /// <summary>
    /// Gets or sets the generated <see langword="const"/> <see cref="string"/> field name on the context class.
    /// Defaults to <c>&lt;TargetType.Name&gt;Schema</c>.
    /// </summary>
    public string? PropertyName { get; set; }
}