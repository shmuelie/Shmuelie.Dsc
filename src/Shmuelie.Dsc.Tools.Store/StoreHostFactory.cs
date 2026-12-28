using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.Store;

internal interface IStorePlatform
{
    bool IsWindows { get; }
}

internal sealed class DefaultStorePlatform : IStorePlatform
{
    public static DefaultStorePlatform Shared { get; } = new();

    public bool IsWindows => OperatingSystem.IsWindows();
}

internal static class StoreHostFactory
{
    public const string ExecutableName = "shmuelie-dsc-store";
    public const string ExportDocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    public static DscResourceHost Create(
        IStorePlatform? platform = null,
        IDscToolProcessRunner? processRunner = null)
    {
        IStorePlatform effectivePlatform = platform ?? DefaultStorePlatform.Shared;
        IDscToolProcessRunner effectiveRunner = processRunner ?? DscToolProcessRunner.Shared;
        string version = typeof(StoreHostFactory).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new StoreAppHandler(effectivePlatform, effectiveRunner))
            .AddResource(new StoreAppUpdatesHandler(effectivePlatform, effectiveRunner))
            .Build();
    }

    internal static void EnsureWindows(IStorePlatform platform, string resourceName)
    {
        if (!platform.IsWindows)
        {
            throw new DscResourceUnsupportedException(
                $"DSC resource '{resourceName}' is supported on Windows only.");
        }
    }

    internal static string? ResolveStoreCli(IDscToolProcessRunner runner)
    {
        string? resolved = runner.ResolveExecutable("store.exe") ?? runner.ResolveExecutable("store");
        if (resolved is not null)
        {
            return resolved;
        }

        runner.RefreshProcessPath();
        return runner.ResolveExecutable("store.exe") ?? runner.ResolveExecutable("store");
    }

    internal static void ValidateParameter(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DscResourceInputException($"Parameter '{parameterName}' must be a non-empty string.");
        }

        if (value.TrimStart().StartsWith('-'))
        {
            throw new DscResourceInputException($"Parameter '{parameterName}' cannot start with '-'.");
        }

        foreach (char c in value)
        {
            if (char.IsControl(c))
            {
                throw new DscResourceInputException($"Parameter '{parameterName}' contains disallowed control characters.");
            }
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