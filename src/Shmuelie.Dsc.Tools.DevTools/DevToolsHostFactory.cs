using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.DevTools;

internal static class DevToolsHostFactory
{
    public const string ExecutableName = "shmuelie-dsc-devtools";

    public static DscResourceHost Create(
        IDscToolProcessRunner? processRunner = null,
        HttpClient? httpClient = null)
    {
        IDscToolProcessRunner runner = processRunner ?? DscToolProcessRunner.Shared;
        string version = typeof(DevToolsHostFactory).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new CopilotPluginHandler(runner))
            .AddResource(new CopilotMarketplaceHandler(runner))
            .AddResource(new UvToolHandler(runner))
            .AddResource(new UvToolListHandler(runner))
            .AddResource(new NuGetSourceHandler(runner))
            .AddResource(new PythonRuntimeHandler(runner))
            .AddResource(new ClaudeMcpServersHandler(runner))
            .AddResource(new VsCodeUserProfileHandler())
            .AddResource(new EdgeLocalStateFlagsHandler())
            .AddResource(new NpmUserConfigHandler())
            .AddResource(new GitHubCliConfigHandler(runner))
            .AddResource(new GitHubCliExtensionHandler(runner))
            .AddResource(new GitHubCliAliasHandler(runner))
            .AddResource(new GitHubCliGitCredentialHandler(runner))
            .AddResource(new NpmPackageHandler(runner))
            .AddResource(new NpmPackageListHandler(runner))
            .AddResource(new PipPackageHandler(runner))
            .AddResource(new PipPackageListHandler(runner))
            .AddResource(new CopilotConfigHandler(runner))
            .AddResource(new GitHubReleaseAssetHandler(runner, httpClient))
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
}