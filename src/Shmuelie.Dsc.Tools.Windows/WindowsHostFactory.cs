using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.Windows;

internal interface IWindowsPlatform
{
    bool IsWindows { get; }
}

internal sealed class DefaultWindowsPlatform : IWindowsPlatform
{
    public static DefaultWindowsPlatform Shared { get; } = new();

    public bool IsWindows => OperatingSystem.IsWindows();
}

internal interface IWindowsRegistryStore
{
    string? GetStringValue(string keyPath, string valueName);

    void SetStringValue(string keyPath, string valueName, string value);
}

internal interface ILocalGroupStore
{
    IReadOnlyList<string> GetMembers(string groupName);

    void AddMembers(string groupName, IReadOnlyList<string> members);
}

internal sealed record ScheduledTaskActionInfo(string Execute, string Arguments);

internal sealed record ScheduledTaskInfo(
    string Name,
    IReadOnlyList<ScheduledTaskActionInfo> Actions,
    string UserId,
    string GroupId,
    string RunLevel,
    bool HasLogonTrigger,
    bool AllowStartIfOnBatteries,
    TimeSpan? ExecutionTimeLimit);

internal interface IScheduledTaskStore
{
    Task<ScheduledTaskInfo?> GetTaskAsync(string name, CancellationToken cancellationToken);

    Task RegisterTaskXmlAsync(string name, string xmlContent, CancellationToken cancellationToken);
}

internal interface IWindowsPrincipalResolver
{
    string? TryResolveToSid(string principal);
}

internal interface IVsEnvironment
{
    string? ResolveVsWherePath();

    string? ResolveVsInstallerPath();

    string GetVsInstancesRootPath();

    bool IsDevenvRunning(string devenvPath);

    string GetDefaultLocalAppDataDir();
}

internal interface IEnvironmentPathStore
{
    string? GetRawPath(string scope);

    void SetRawExpandPath(string scope, string rawPath);

    void BroadcastEnvironmentChange();
}

internal static class WindowsHostFactory
{
    public const string ExecutableName = "shmuelie-dsc-windows";
    public const string ExportDocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    public static DscResourceHost Create(
        IWindowsPlatform? platform = null,
        IWindowsRegistryStore? registryStore = null,
        ILocalGroupStore? localGroupStore = null,
        IScheduledTaskStore? scheduledTaskStore = null,
        IDscToolProcessRunner? processRunner = null,
        IVsEnvironment? vsEnvironment = null,
        IWindowsPrincipalResolver? principalResolver = null,
        IEnvironmentPathStore? environmentPathStore = null,
        HttpClient? httpClient = null)
    {
        IWindowsPlatform effectivePlatform = platform ?? DefaultWindowsPlatform.Shared;
        IDscToolProcessRunner effectiveRunner = processRunner ?? DscToolProcessRunner.Shared;
        IWindowsRegistryStore effectiveRegistry = registryStore ?? NativeWindowsRegistryStore.Shared;
        ILocalGroupStore effectiveGroups = localGroupStore ?? NativeLocalGroupStore.Shared;
        IScheduledTaskStore effectiveTasks = scheduledTaskStore ?? new SchtasksScheduledTaskStore(effectiveRunner);
        IVsEnvironment effectiveVsEnv = vsEnvironment ?? new DefaultVsEnvironment(effectiveRunner);
        IWindowsPrincipalResolver effectivePrincipals = principalResolver ?? NativeWindowsPrincipalResolver.Shared;
        IEnvironmentPathStore effectiveEnvPath = environmentPathStore ?? NativeEnvironmentPathStore.Shared;

        string version = typeof(WindowsHostFactory).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new RegistryJsonStringHandler(effectivePlatform, effectiveRegistry))
            .AddResource(new ScheduledTaskHandler(effectivePlatform, effectiveTasks, effectivePrincipals))
            .AddResource(new LocalGroupMemberHandler(effectivePlatform, effectiveGroups))
            .AddResource(new VsSettingsHandler(effectivePlatform, effectiveRunner, effectiveVsEnv))
            .AddResource(new EnvironmentPathHandler(effectivePlatform, effectiveEnvPath))
            .AddResource(new DevDriveFiltersHandler(effectivePlatform, effectiveRunner))
            .AddResource(new VsExtensionHandler(effectivePlatform, effectiveRunner, effectiveVsEnv, httpClient))
            .AddResource(new VsComponentsHandler(effectivePlatform, effectiveRunner, effectiveVsEnv))
            .Build();
    }

    internal static void EnsureWindows(IWindowsPlatform platform, string resourceName)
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