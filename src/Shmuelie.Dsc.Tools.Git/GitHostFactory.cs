using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.Git;

internal static class GitHostFactory
{
    public const string ExecutableName = "shmuelie-dsc-git";

    public static DscResourceHost Create(IDscToolProcessRunner? processRunner = null)
    {
        IDscToolProcessRunner runner = processRunner ?? DscToolProcessRunner.Shared;
        string version = typeof(GitHostFactory).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new GitRepositoryHandler(runner))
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