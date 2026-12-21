using Microsoft.CodeAnalysis;

namespace Shmuelie.Dsc.SchemaGen;

internal static class SchemaGenDiagnostics
{
    private const string Category = "Shmuelie.Dsc.SchemaGen";

    public static readonly DiagnosticDescriptor TypeMustBePartial = new(
        id: "DSCSG001",
        title: "Schema generation target type must be partial",
        messageFormat: "Type '{0}' (and any enclosing types) must be declared partial to generate a DSC JSON Schema",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedPropertyType = new(
        id: "DSCSG002",
        title: "Unsupported property type for DSC JSON Schema generation",
        messageFormat: "Property '{0}' on '{1}' has unsupported type '{2}' for JSON Schema generation",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidRegexPattern = new(
        id: "DSCSG003",
        title: "Invalid regular expression pattern in schema constraint",
        messageFormat: "Property '{0}' on '{1}' specifies an invalid regular expression pattern '{2}': {3}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ConflictingConstraints = new(
        id: "DSCSG004",
        title: "Conflicting schema validation constraints",
        messageFormat: "Property '{0}' on '{1}' has conflicting schema constraints: {2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidDefaultJson = new(
        id: "DSCSG005",
        title: "Invalid DefaultJson literal in schema property attribute",
        messageFormat: "Property '{0}' on '{1}' has invalid DefaultJson literal '{2}': {3}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DuplicateJsonPropertyName = new(
        id: "DSCSG006",
        title: "Duplicate JSON property name on schema type",
        messageFormat: "Type '{0}' maps multiple properties to the same JSON property name '{1}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);
}