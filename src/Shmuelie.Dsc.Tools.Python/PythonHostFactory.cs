using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Tools.Python;

internal static class PythonHostFactory
{
    public const string ExecutableName = "shmuelie-dsc-python";
    public const string ExportDocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    public static DscResourceHost Create(IDscToolProcessRunner? processRunner = null)
    {
        IDscToolProcessRunner runner = processRunner ?? DscToolProcessRunner.Shared;
        string version = typeof(PythonHostFactory).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new PythonRuntimeHandler(runner))
            .AddResource(new UvToolHandler(runner))
            .AddResource(new UvToolListHandler(runner))
            .AddResource(new PipPackageHandler(runner))
            .AddResource(new PipPackageListHandler(runner))
            .Build();
    }

    internal static string? ResolveWithRefresh(IDscToolProcessRunner runner, string executableName)
    {
        string? resolved = runner.ResolveExecutable(executableName);
        if (resolved is not null)
        {
            return resolved;
        }

        runner.RefreshProcessPath();
        return runner.ResolveExecutable(executableName);
    }

    internal static string CombineOutput(DscToolProcessResult result)
    {
        if (string.IsNullOrEmpty(result.StandardError))
        {
            return result.StandardOutput;
        }

        if (string.IsNullOrEmpty(result.StandardOutput))
        {
            return result.StandardError;
        }

        return string.Concat(result.StandardOutput, "\n", result.StandardError);
    }

    internal static void ValidateIdentifier(string value, string parameterName, bool allowSpaces = false)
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

    internal static void ValidateSingleLineValue(string value, string parameterName, bool allowEmpty)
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

    internal static DscConfigurationDocument CreateExportDocument<TResource>(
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

    internal static DscConfigurationDocument EmptyExportDocument()
    {
        return new DscConfigurationDocument
        {
            Schema = ExportDocumentSchemaUri,
            Resources = [],
        };
    }
}
