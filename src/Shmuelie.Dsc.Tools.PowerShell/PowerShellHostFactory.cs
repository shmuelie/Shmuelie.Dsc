using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Tools.PowerShell;

internal static class PowerShellHostFactory
{
    public const string ExecutableName = "shmuelie-dsc-powershell";
    public const string ExportDocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    public static DscResourceHost Create(
        IDscToolProcessRunner? processRunner = null,
        string? repositoryStorePath = null)
    {
        IDscToolProcessRunner runner = processRunner ?? DscToolProcessRunner.Shared;
        PSResourceRepositoryStore store = new(repositoryStorePath ?? PSResourceRepositoryStore.GetDefaultStorePath());
        string version = typeof(PowerShellHostFactory).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new PSResourceRepositoryHandler(store))
            .AddResource(new PSResourceRepositoryListHandler(store))
            .AddResource(new SavePSResourceHandler(runner, store))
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

    internal static DscConfigurationDocument EmptyExportDocument() =>
        new()
        {
            Schema = ExportDocumentSchemaUri,
            Resources = [],
        };
}