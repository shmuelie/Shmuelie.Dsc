using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Tools.DevTools;

internal static class GitHubCliUtilities
{
    public const string ExportDocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    public static string? ResolveGh(IDscToolProcessRunner runner)
    {
        return DevToolsHostFactory.ResolveWithRefresh(runner, "gh");
    }

    public static string? ResolveGit(IDscToolProcessRunner runner)
    {
        return DevToolsHostFactory.ResolveWithRefresh(runner, "git");
    }

    public static void ValidateIdentifier(string value, string parameterName, bool allowSpaces = false)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DscResourceInputException($"Parameter '{parameterName}' must be a non-empty string.");
        }

        string trimmed = value.Trim();
        if (trimmed.StartsWith('-'))
        {
            throw new DscResourceInputException($"Parameter '{parameterName}' cannot start with '-'.");
        }

        foreach (char c in value)
        {
            if (char.IsControl(c))
            {
                throw new DscResourceInputException($"Parameter '{parameterName}' contains disallowed control characters.");
            }

            if (!allowSpaces && char.IsWhiteSpace(c))
            {
                throw new DscResourceInputException($"Parameter '{parameterName}' cannot contain whitespace.");
            }
        }
    }

    public static void ValidateSingleLineValue(string value, string parameterName, bool allowEmpty)
    {
        if (!allowEmpty && string.IsNullOrWhiteSpace(value))
        {
            throw new DscResourceInputException($"Parameter '{parameterName}' must be a non-empty string.");
        }

        foreach (char c in value)
        {
            if (c is '\0' or '\r' or '\n')
            {
                throw new DscResourceInputException($"Parameter '{parameterName}' must be a single-line string without NUL or newline characters.");
            }
        }
    }

    public static DscConfigurationDocument CreateExportDocument<TResource>(
        IReadOnlyList<TResource> resources,
        JsonTypeInfo<TResource> typeInfo)
        where TResource : DscConfigurationResourceBase
    {
        List<DscConfigurationResource> converted = new(resources.Count);
        foreach (TResource resource in resources)
        {
            converted.Add(DscConfigurationResource.FromResource(resource, typeInfo));
        }

        return new DscConfigurationDocument
        {
            Schema = ExportDocumentSchemaUri,
            Resources = converted,
        };
    }

    public static DscConfigurationDocument EmptyExportDocument()
    {
        return new DscConfigurationDocument
        {
            Schema = ExportDocumentSchemaUri,
            Resources = [],
        };
    }
}
