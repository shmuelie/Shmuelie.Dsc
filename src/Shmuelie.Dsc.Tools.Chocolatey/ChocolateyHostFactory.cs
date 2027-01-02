using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.Chocolatey;

internal interface IChocolateyPlatform
{
    bool IsWindows { get; }

    string? GetEnvironmentVariable(string name, EnvironmentVariableTarget target);

    void SetEnvironmentVariable(string name, string? value, EnvironmentVariableTarget target);

    bool FileExists(string path);

    void DeleteFile(string path);
}

internal sealed class DefaultChocolateyPlatform : IChocolateyPlatform
{
    public static DefaultChocolateyPlatform Shared { get; } = new();

    public bool IsWindows => OperatingSystem.IsWindows();

    public string? GetEnvironmentVariable(string name, EnvironmentVariableTarget target)
    {
        if (target != EnvironmentVariableTarget.Process && !OperatingSystem.IsWindows())
        {
            return null;
        }

        return Environment.GetEnvironmentVariable(name, target);
    }

    public void SetEnvironmentVariable(string name, string? value, EnvironmentVariableTarget target)
    {
        if (target != EnvironmentVariableTarget.Process && !OperatingSystem.IsWindows())
        {
            return;
        }

        Environment.SetEnvironmentVariable(name, value, target);
    }

    public bool FileExists(string path) => File.Exists(path);

    public void DeleteFile(string path) => File.Delete(path);
}

internal static class ChocolateyHostFactory
{
    public const string ExecutableName = "shmuelie-dsc-chocolatey";

    public static DscResourceHost Create(
        IChocolateyPlatform? platform = null,
        IDscToolProcessRunner? processRunner = null,
        HttpClient? httpClient = null)
    {
        IChocolateyPlatform effectivePlatform = platform ?? DefaultChocolateyPlatform.Shared;
        IDscToolProcessRunner effectiveRunner = processRunner ?? DscToolProcessRunner.Shared;
        string version = typeof(ChocolateyHostFactory).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new ChocoInstallerHandler(effectivePlatform, effectiveRunner, httpClient))
            .AddResource(new ChocoShimHandler(effectivePlatform, effectiveRunner))
            .Build();
    }

    internal static void EnsureWindows(IChocolateyPlatform platform, string resourceName)
    {
        if (!platform.IsWindows)
        {
            throw new DscResourceUnsupportedException(
                $"DSC resource '{resourceName}' is supported on Windows only.");
        }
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