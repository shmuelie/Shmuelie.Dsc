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

internal interface IEnvironmentPathStore
{
    string? GetRawPath(string scope);

    void SetRawExpandPath(string scope, string rawPath);

    void BroadcastEnvironmentChange();
}

internal sealed record DevDriveVolumeInfo(long SizeBytes, string? FileSystem, bool IsDevDrive, string? Label);

internal sealed record DevDriveDiskInfo(int DiskCount, int DiskNumber, long LargestFreeExtentBytes);

internal sealed record DevDriveSourceInfo(int DiskNumber, long SizeBytes, long FreeBytes, long MinimumSizeBytes);

internal interface IDevDriveStore
{
    Task<DevDriveVolumeInfo?> GetVolumeAsync(string driveLetter, CancellationToken cancellationToken);

    Task<DevDriveDiskInfo> GetDiskAsync(CancellationToken cancellationToken);

    Task<DevDriveSourceInfo> GetSourceAsync(string driveLetter, CancellationToken cancellationToken);

    Task ResizeSourceAsync(string driveLetter, long sizeBytes, long minimumFreeSpaceBytes, CancellationToken cancellationToken);

    Task CreatePartitionAsync(int diskNumber, string driveLetter, long sizeBytes, CancellationToken cancellationToken);

    Task FormatAsync(string driveLetter, string? label, CancellationToken cancellationToken);

    Task SetLabelAsync(string driveLetter, string label, CancellationToken cancellationToken);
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
        IWindowsPrincipalResolver? principalResolver = null,
        IEnvironmentPathStore? environmentPathStore = null,
        IDevDriveStore? devDriveStore = null)
    {
        IWindowsPlatform effectivePlatform = platform ?? DefaultWindowsPlatform.Shared;
        IDscToolProcessRunner effectiveRunner = processRunner ?? DscToolProcessRunner.Shared;
        IWindowsRegistryStore effectiveRegistry = registryStore ?? NativeWindowsRegistryStore.Shared;
        ILocalGroupStore effectiveGroups = localGroupStore ?? NativeLocalGroupStore.Shared;
        IScheduledTaskStore effectiveTasks = scheduledTaskStore ?? new SchtasksScheduledTaskStore(effectiveRunner);
        IWindowsPrincipalResolver effectivePrincipals = principalResolver ?? NativeWindowsPrincipalResolver.Shared;
        IEnvironmentPathStore effectiveEnvPath = environmentPathStore ?? NativeEnvironmentPathStore.Shared;
        IDevDriveStore effectiveDevDrive = devDriveStore ?? new NativeDevDriveStore(effectiveRunner);

        string version = typeof(WindowsHostFactory).Assembly.GetName().Version?.ToString(3) ?? "2.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new RegistryJsonStringHandler(effectivePlatform, effectiveRegistry))
            .AddResource(new ScheduledTaskHandler(effectivePlatform, effectiveTasks, effectivePrincipals))
            .AddResource(new LocalGroupMemberHandler(effectivePlatform, effectiveGroups))
            .AddResource(new EnvironmentPathHandler(effectivePlatform, effectiveEnvPath))
            .AddResource(new DevDriveFiltersHandler(effectivePlatform, effectiveRunner))
            .AddResource(new DevDriveHandler(effectivePlatform, effectiveDevDrive))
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