using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.WinGet;

internal interface IWinGetPlatform
{
    bool IsWindows { get; }
}

internal sealed class DefaultWinGetPlatform : IWinGetPlatform
{
    public static DefaultWinGetPlatform Shared { get; } = new();

    public bool IsWindows => OperatingSystem.IsWindows();
}

internal static class WinGetHostFactory
{
    public const string ExecutableName = "shmuelie-dsc-winget";
    public const string ExportDocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    public static DscResourceHost Create(
        IWinGetPlatform? platform = null,
        IDscToolProcessRunner? processRunner = null)
    {
        IWinGetPlatform effectivePlatform = platform ?? DefaultWinGetPlatform.Shared;
        IDscToolProcessRunner effectiveRunner = processRunner ?? DscToolProcessRunner.Shared;
        string version = typeof(WinGetHostFactory).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new WinGetPinHandler(effectivePlatform, effectiveRunner))
            .Build();
    }

    internal static void EnsureWindows(IWinGetPlatform platform, string resourceName)
    {
        if (!platform.IsWindows)
        {
            throw new DscResourceUnsupportedException(
                $"DSC resource '{resourceName}' is supported on Windows only.");
        }
    }

    internal static string? ResolveWinGet(IDscToolProcessRunner runner)
    {
        string? resolved = runner.ResolveExecutable("winget.exe") ?? runner.ResolveExecutable("winget");
        if (resolved is not null)
        {
            return resolved;
        }

        runner.RefreshProcessPath();
        return runner.ResolveExecutable("winget.exe") ?? runner.ResolveExecutable("winget");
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