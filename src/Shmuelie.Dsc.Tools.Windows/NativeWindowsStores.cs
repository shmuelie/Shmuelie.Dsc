using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.Windows;

internal sealed class NativeDevDriveStore(IDscToolProcessRunner processRunner) : IDevDriveStore
{
    public async Task<DevDriveVolumeInfo?> GetVolumeAsync(string driveLetter, CancellationToken cancellationToken)
    {
        string drive = DevDriveHandler.NormalizeDriveLetter(driveLetter, "driveLetter");
        string output = await RunStorageAsync($$"""
            $partitions = @(Get-Partition | Where-Object { $_.DriveLetter -eq '{{drive}}' })
            $volumes = @(Get-Volume | Where-Object { $_.DriveLetter -eq '{{drive}}' })
            if ($partitions.Count -eq 0) {
                if ($volumes.Count -ne 0 -or (Get-PSDrive -Name '{{drive}}' -ErrorAction SilentlyContinue)) {
                    throw 'Target drive letter is occupied without a manageable partition. Choose an unused drive letter.'
                }
                'null'
            } else {
                if ($partitions.Count -ne 1 -or $volumes.Count -gt 1) { throw 'Target drive letter is ambiguous.' }
                if ($volumes.Count -eq 0) { throw 'Cannot determine the target filesystem safely. Inspect it in Disk Management.' }
                @{ sizeBytes = [long]$partitions[0].Size; fileSystem = [string]$volumes[0].FileSystemType; label = [string]$volumes[0].FileSystemLabel } | ConvertTo-Json -Compress
            }
            """, cancellationToken).ConfigureAwait(false);
        using JsonDocument document = JsonDocument.Parse(output);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        string? fileSystem = root.GetProperty("fileSystem").GetString();
        // Storage reports an unformatted partition as Unknown on some Windows versions.
        if (string.Equals(fileSystem, "Unknown", StringComparison.OrdinalIgnoreCase))
        {
            fileSystem = "RAW";
        }

        bool isDevDrive = false;
        if (string.Equals(fileSystem, "ReFS", StringComparison.OrdinalIgnoreCase))
        {
            string fsutil = ResolveExecutable("fsutil.exe");
            DscToolProcessResult query = await processRunner.RunAsync(fsutil, ["devdrv", "query", $"{drive}:"],
                TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
            string text = WindowsHostFactory.CombineOutput(query).Trim();
            if (!query.Found)
            {
                throw new InvalidOperationException("fsutil.exe is required to determine Dev Drive optimization.");
            }

            if (query.ExitCode != 0)
            {
                throw new InvalidOperationException($"fsutil devdrv query {drive}: failed (exit {query.ExitCode}); run elevated on a Dev Drive-capable Windows version. Inspect the volume or choose an unused drive letter; it will never be reformatted: {text}");
            }

            isDevDrive = ParseDevDriveQuery(text);
        }

        return new(root.GetProperty("sizeBytes").GetInt64(), fileSystem, isDevDrive, root.GetProperty("label").GetString());
    }

    internal static bool ParseDevDriveQuery(string text)
    {
        string clean = DscToolProcessRunner.StripAnsiSequences(text);
        foreach (string rawLine in clean.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim().TrimEnd('.');
            if (line.Equals("This is a trusted developer volume", StringComparison.OrdinalIgnoreCase)
                || line.Equals("This is an untrusted developer volume", StringComparison.OrdinalIgnoreCase)
                || line.Equals("This is a developer volume", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (line.Equals("This is not a developer volume", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        throw new InvalidOperationException("Cannot determine Dev Drive optimization from fsutil devdrv query output. Inspect the volume manually; no formatting is permitted.");
    }

    public async Task<DevDriveDiskInfo> GetDiskAsync(CancellationToken cancellationToken)
    {
        string output = await RunStorageAsync("""
            $disks = @(Get-Disk)
            if ($disks.Count -eq 1) {
                $disk = $disks[0]
                if ($disk.IsOffline -or $disk.IsReadOnly -or $disk.PartitionStyle -notin @('GPT', 'MBR')) {
                    throw 'The single disk must be online, writable and already initialized. Prepare the partition manually.'
                }
                @{ diskCount = 1; diskNumber = [int]$disk.Number; largestFreeExtentBytes = [long]$disk.LargestFreeExtent } | ConvertTo-Json -Compress
            } else {
                @{ diskCount = $disks.Count; diskNumber = -1; largestFreeExtentBytes = 0 } | ConvertTo-Json -Compress
            }
            """, cancellationToken).ConfigureAwait(false);
        using JsonDocument document = JsonDocument.Parse(output);
        JsonElement root = document.RootElement;
        return new(root.GetProperty("diskCount").GetInt32(), root.GetProperty("diskNumber").GetInt32(),
            root.GetProperty("largestFreeExtentBytes").GetInt64());
    }

    public async Task<DevDriveSourceInfo> GetSourceAsync(string driveLetter, CancellationToken cancellationToken)
    {
        string drive = DevDriveHandler.NormalizeDriveLetter(driveLetter, "sourceDriveLetter");
        string output = await RunStorageAsync($$"""
            $partition = Get-Partition -DriveLetter '{{drive}}'
            $volume = Get-Volume -DriveLetter '{{drive}}'
            $supported = Get-PartitionSupportedSize -DriveLetter '{{drive}}'
            if ($volume.FileSystemType -ne 'NTFS' -or $volume.HealthStatus -ne 'Healthy') {
                throw 'The source must be a healthy NTFS volume. Prepare the target partition manually.'
            }
            @{ diskNumber = [int]$partition.DiskNumber; sizeBytes = [long]$partition.Size; freeBytes = [long]$volume.SizeRemaining; minimumSizeBytes = [long]$supported.SizeMin } | ConvertTo-Json -Compress
            """, cancellationToken).ConfigureAwait(false);
        using JsonDocument document = JsonDocument.Parse(output);
        JsonElement root = document.RootElement;
        return new(root.GetProperty("diskNumber").GetInt32(), root.GetProperty("sizeBytes").GetInt64(),
            root.GetProperty("freeBytes").GetInt64(), root.GetProperty("minimumSizeBytes").GetInt64());
    }

    public async Task ResizeSourceAsync(string driveLetter, long sizeBytes, long minimumFreeSpaceBytes, CancellationToken cancellationToken)
    {
        string drive = DevDriveHandler.NormalizeDriveLetter(driveLetter, "sourceDriveLetter");
        ValidateSize(sizeBytes);
        if (minimumFreeSpaceBytes < 0)
        {
            throw new DscResourceInputException("Minimum source free space must be nonnegative.");
        }

        await RunStorageAsync($$"""
            if (@(Get-Disk).Count -ne 1) { throw 'Disk topology changed; refusing to resize.' }
            $partition = Get-Partition -DriveLetter '{{drive}}'
            $volume = Get-Volume -DriveLetter '{{drive}}'
            $supported = Get-PartitionSupportedSize -DriveLetter '{{drive}}'
            if ({{Number(sizeBytes)}} -lt $supported.SizeMin -or {{Number(sizeBytes)}} -ge $partition.Size -or
                $volume.FileSystemType -ne 'NTFS' -or $volume.HealthStatus -ne 'Healthy' -or
                ($volume.SizeRemaining - ($partition.Size - {{Number(sizeBytes)}})) -lt {{Number(minimumFreeSpaceBytes)}}) {
                throw 'Source size or free space changed; refusing to resize below the supported minimum or safety margin.'
            }
            Resize-Partition -DriveLetter '{{drive}}' -Size {{Number(sizeBytes)}} -Confirm:$false | Out-Null
            """, cancellationToken).ConfigureAwait(false);
    }

    public async Task CreatePartitionAsync(int diskNumber, string driveLetter, long sizeBytes, CancellationToken cancellationToken)
    {
        string drive = DevDriveHandler.NormalizeDriveLetter(driveLetter, "driveLetter");
        ValidateSize(sizeBytes);
        if (diskNumber < 0)
        {
            throw new DscResourceInputException("Disk number must be nonnegative.");
        }

        await RunStorageAsync($$"""
            if (@(Get-Disk).Count -ne 1) { throw 'Disk topology changed; refusing to create a partition.' }
            if ((Get-Partition | Where-Object { $_.DriveLetter -eq '{{drive}}' }) -or (Get-Volume | Where-Object { $_.DriveLetter -eq '{{drive}}' }) -or (Get-PSDrive -Name '{{drive}}' -ErrorAction SilentlyContinue)) {
                throw 'Target drive letter became occupied; refusing to create a partition.'
            }
            $disk = Get-Disk -Number {{diskNumber.ToString(CultureInfo.InvariantCulture)}}
            if ($disk.IsOffline -or $disk.IsReadOnly -or $disk.LargestFreeExtent -lt {{Number(sizeBytes)}}) {
                throw 'Insufficient contiguous unallocated space on the target disk. Prepare the target partition manually.'
            }
            New-Partition -DiskNumber {{diskNumber.ToString(CultureInfo.InvariantCulture)}} -DriveLetter '{{drive}}' -Size {{Number(sizeBytes)}} | Out-Null
            """, cancellationToken).ConfigureAwait(false);
    }

    public async Task FormatAsync(string driveLetter, string? label, CancellationToken cancellationToken)
    {
        string drive = DevDriveHandler.NormalizeDriveLetter(driveLetter, "driveLetter");
        DevDriveHandler.ValidateLabel(label);
        await RunStorageAsync($$"""
            $partition = Get-Partition -DriveLetter '{{drive}}'
            $volume = Get-Volume -DriveLetter '{{drive}}'
            if ($partition.Size -lt 53687091200 -or $volume.FileSystemType -notin @('RAW', 'Unknown', '')) {
                throw 'Target is too small or already formatted. Refusing to format; choose an unformatted partition.'
            }
            $options = @{ DriveLetter = '{{drive}}'; FileSystem = 'ReFS'; DevDrive = $true; Confirm = $false }
            {{LabelAssignment(label, "$options.NewFileSystemLabel")}}
            Format-Volume @options | Out-Null
            """, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetLabelAsync(string driveLetter, string label, CancellationToken cancellationToken)
    {
        string drive = DevDriveHandler.NormalizeDriveLetter(driveLetter, "driveLetter");
        DevDriveHandler.ValidateLabel(label);
        DevDriveVolumeInfo? volume = await GetVolumeAsync(drive, cancellationToken).ConfigureAwait(false);
        if (volume?.IsDevDrive != true)
        {
            throw new InvalidOperationException("Target is no longer a Dev Drive; refusing to change its label.");
        }

        await RunStorageAsync($$"""
            {{LabelAssignment(label, "$label")}}
            Set-Volume -DriveLetter '{{drive}}' -NewFileSystemLabel $label | Out-Null
            """, cancellationToken).ConfigureAwait(false);
    }

    private static string LabelAssignment(string? label, string target) =>
        label is null ? string.Empty
            : $"{target} = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String('{Convert.ToBase64String(Encoding.UTF8.GetBytes(label))}'))";

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static void ValidateSize(long sizeBytes)
    {
        if (sizeBytes <= 0)
        {
            throw new DscResourceInputException("Partition size must be positive.");
        }
    }

    private string ResolveExecutable(string name) =>
        processRunner.ResolveExecutable(name) ?? throw new InvalidOperationException($"{name} is required. Run elevated on Windows with the Storage PowerShell module and Dev Drive support.");

    private async Task<string> RunStorageAsync(string script, CancellationToken cancellationToken)
    {
        string command = "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; [Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " + script;
        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
        DscToolProcessResult result = await processRunner.RunAsync(ResolveExecutable("powershell.exe"),
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", encoded],
            TimeSpan.FromMinutes(10), cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Windows Storage operation failed (exit {result.ExitCode}). Run elevated on a Dev Drive-capable Windows version: {WindowsHostFactory.CombineOutput(result).Trim()}");
        }

        return result.StandardOutput.Trim();
    }
}

internal sealed partial class NativeWindowsRegistryStore : IWindowsRegistryStore
{
    private const uint KeyQueryValue = 0x0001;
    private const uint KeySetValue = 0x0002;
    private const uint RegSz = 1;
    private const int ErrorSuccess = 0;
    private const int ErrorFileNotFound = 2;
    private const int ErrorMoreData = 234;

    private static readonly nint HkeyClassesRoot = unchecked((nint)0x80000000);
    private static readonly nint HkeyCurrentUser = unchecked((nint)0x80000001);
    private static readonly nint HkeyLocalMachine = unchecked((nint)0x80000002);
    private static readonly nint HkeyUsers = unchecked((nint)0x80000003);
    private static readonly nint HkeyCurrentConfig = unchecked((nint)0x80000005);

    public static NativeWindowsRegistryStore Shared { get; } = new();

    internal static (nint Hive, string SubKey) ParseKeyPath(string keyPath)
    {
        string trimmed = keyPath.Trim();
        int sep = trimmed.IndexOf('\\');
        string hiveToken;
        string subKey;

        if (sep < 0)
        {
            hiveToken = trimmed.TrimEnd(':');
            subKey = string.Empty;
        }
        else
        {
            hiveToken = trimmed[..sep].TrimEnd(':');
            subKey = trimmed[(sep + 1)..].TrimStart('\\');
        }

        nint hive = hiveToken.ToUpperInvariant() switch
        {
            "HKCU" or "HKEY_CURRENT_USER" => HkeyCurrentUser,
            "HKLM" or "HKEY_LOCAL_MACHINE" => HkeyLocalMachine,
            "HKCR" or "HKEY_CLASSES_ROOT" => HkeyClassesRoot,
            "HKU" or "HKEY_USERS" => HkeyUsers,
            "HKCC" or "HKEY_CURRENT_CONFIG" => HkeyCurrentConfig,
            _ => throw new DscResourceInputException($"Unsupported or invalid Windows registry hive in KeyPath '{keyPath}'."),
        };

        return (hive, subKey);
    }

    public unsafe string? GetStringValue(string keyPath, string valueName)
    {
        (nint hive, string subKey) = ParseKeyPath(keyPath);
        int openStatus = RegOpenKeyExW(hive, subKey, 0, KeyQueryValue, out nint hKey);
        if (openStatus == ErrorFileNotFound)
        {
            return null;
        }

        if (openStatus != ErrorSuccess)
        {
            throw new Win32Exception(openStatus, $"Failed to open registry key '{keyPath}'.");
        }

        try
        {
            uint type = 0;
            uint byteLength = 0;
            int queryStatus = RegQueryValueExW(hKey, valueName, nint.Zero, &type, null, &byteLength);
            if (queryStatus == ErrorFileNotFound)
            {
                return null;
            }

            if (queryStatus != ErrorSuccess && queryStatus != ErrorMoreData)
            {
                throw new Win32Exception(queryStatus, $"Failed to query registry value '{keyPath}\\{valueName}'.");
            }

            if (type != RegSz)
            {
                return null;
            }

            if (byteLength == 0)
            {
                return string.Empty;
            }

            byte[] buffer = new byte[byteLength];
            fixed (byte* pBuf = buffer)
            {
                queryStatus = RegQueryValueExW(hKey, valueName, nint.Zero, &type, pBuf, &byteLength);
                if (queryStatus != ErrorSuccess)
                {
                    throw new Win32Exception(queryStatus, $"Failed to read registry value '{keyPath}\\{valueName}'.");
                }
            }

            if (type != RegSz)
            {
                return null;
            }

            int effectiveBytes = (int)byteLength;
            string decoded = Encoding.Unicode.GetString(buffer, 0, effectiveBytes);
            return decoded.TrimEnd('\0');
        }
        finally
        {
            _ = RegCloseKey(hKey);
        }
    }

    public unsafe void SetStringValue(string keyPath, string valueName, string value)
    {
        (nint hive, string subKey) = ParseKeyPath(keyPath);
        int createStatus = RegCreateKeyExW(
            hive,
            subKey,
            0,
            null,
            0,
            KeySetValue,
            nint.Zero,
            out nint hKey,
            out _);

        if (createStatus != ErrorSuccess)
        {
            throw new Win32Exception(createStatus, $"Failed to create or open registry key '{keyPath}'.");
        }

        try
        {
            byte[] bytes = Encoding.Unicode.GetBytes(value + '\0');
            fixed (byte* pBytes = bytes)
            {
                int setStatus = RegSetValueExW(hKey, valueName, 0, RegSz, pBytes, (uint)bytes.Length);
                if (setStatus != ErrorSuccess)
                {
                    throw new Win32Exception(setStatus, $"Failed to set registry value '{keyPath}\\{valueName}'.");
                }
            }
        }
        finally
        {
            _ = RegCloseKey(hKey);
        }
    }

    [LibraryImport("advapi32.dll", EntryPoint = "RegOpenKeyExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegOpenKeyExW(
        nint hKey,
        string lpSubKey,
        uint ulOptions,
        uint samDesired,
        out nint phkResult);

    [LibraryImport("advapi32.dll", EntryPoint = "RegCreateKeyExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegCreateKeyExW(
        nint hKey,
        string lpSubKey,
        uint reserved,
        string? lpClass,
        uint dwOptions,
        uint samDesired,
        nint lpSecurityAttributes,
        out nint phkResult,
        out uint lpdwDisposition);

    [LibraryImport("advapi32.dll", EntryPoint = "RegQueryValueExW", StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial int RegQueryValueExW(
        nint hKey,
        string lpValueName,
        nint lpReserved,
        uint* lpType,
        byte* lpData,
        uint* lpcbData);

    [LibraryImport("advapi32.dll", EntryPoint = "RegSetValueExW", StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial int RegSetValueExW(
        nint hKey,
        string lpValueName,
        uint reserved,
        uint dwType,
        byte* lpData,
        uint cbData);

    [LibraryImport("advapi32.dll", EntryPoint = "RegCloseKey")]
    private static partial int RegCloseKey(nint hKey);
}

internal sealed partial class NativeLocalGroupStore : ILocalGroupStore
{
    private const uint ErrorSuccess = 0;
    private const uint ErrorMoreData = 234;
    private const uint ErrorMemberInAlias = 1378;
    private const uint MaxPreferredLength = 0xFFFFFFFF;

    public static NativeLocalGroupStore Shared { get; } = new();

    [StructLayout(LayoutKind.Sequential)]
    private struct LocalGroupMembersInfo3
    {
        public nint DomainAndName;
    }

    public unsafe IReadOnlyList<string> GetMembers(string groupName)
    {
        List<string> members = [];
        nint resumeHandle = nint.Zero;

        while (true)
        {
            uint status = NetLocalGroupGetMembers(
                serverName: null,
                localGroupName: groupName,
                level: 3,
                bufPtr: out nint bufPtr,
                prefMaxLen: MaxPreferredLength,
                entriesRead: out uint entriesRead,
                totalEntries: out _,
                resumeHandle: ref resumeHandle);

            try
            {
                if (status != ErrorSuccess && status != ErrorMoreData)
                {
                    throw new Win32Exception(
                        unchecked((int)status),
                        $"NetLocalGroupGetMembers failed for local group '{groupName}' (Win32 error {status}).");
                }

                if (bufPtr != nint.Zero && entriesRead > 0)
                {
                    LocalGroupMembersInfo3* entries = (LocalGroupMembersInfo3*)bufPtr;
                    for (uint i = 0; i < entriesRead; i++)
                    {
                        string? name = Marshal.PtrToStringUni(entries[i].DomainAndName);
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            members.Add(name);
                        }
                    }
                }
            }
            finally
            {
                if (bufPtr != nint.Zero)
                {
                    _ = NetApiBufferFree(bufPtr);
                }
            }

            if (status != ErrorMoreData)
            {
                break;
            }
        }

        return members;
    }

    public void AddMembers(string groupName, IReadOnlyList<string> members)
    {
        foreach (string member in members)
        {
            nint namePtr = Marshal.StringToCoTaskMemUni(member);
            try
            {
                LocalGroupMembersInfo3 entry = new() { DomainAndName = namePtr };
                uint status = NetLocalGroupAddMembers(
                    serverName: null,
                    localGroupName: groupName,
                    level: 3,
                    buf: ref entry,
                    totalEntries: 1);

                if (status != ErrorSuccess && status != ErrorMemberInAlias)
                {
                    throw new Win32Exception(
                        unchecked((int)status),
                        $"NetLocalGroupAddMembers failed adding '{member}' to local group '{groupName}' (Win32 error {status}).");
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(namePtr);
            }
        }
    }

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint NetLocalGroupGetMembers(
        string? serverName,
        string localGroupName,
        uint level,
        out nint bufPtr,
        uint prefMaxLen,
        out uint entriesRead,
        out uint totalEntries,
        ref nint resumeHandle);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint NetLocalGroupAddMembers(
        string? serverName,
        string localGroupName,
        uint level,
        ref LocalGroupMembersInfo3 buf,
        uint totalEntries);

    [LibraryImport("netapi32.dll")]
    private static partial uint NetApiBufferFree(nint buffer);
}

internal sealed class SchtasksScheduledTaskStore(IDscToolProcessRunner processRunner) : IScheduledTaskStore
{
    private const string TaskNs = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    public async Task<ScheduledTaskInfo?> GetTaskAsync(string name, CancellationToken cancellationToken)
    {
        string schtasks = processRunner.ResolveExecutable("schtasks")
            ?? Path.Combine(Environment.SystemDirectory, "schtasks.exe");

        DscToolProcessResult result = await processRunner.RunAsync(
            schtasks,
            ["/Query", "/TN", name, "/XML"],
            timeout: TimeSpan.FromSeconds(30),
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            return null;
        }

        return ParseTaskXml(name, result.StandardOutput);
    }

    public async Task RegisterTaskXmlAsync(string name, string xmlContent, CancellationToken cancellationToken)
    {
        string schtasks = processRunner.ResolveExecutable("schtasks")
            ?? Path.Combine(Environment.SystemDirectory, "schtasks.exe");

        string tempPath = Path.Combine(Path.GetTempPath(), $"shmuelie-dsc-task-{Guid.NewGuid():N}.xml");
        try
        {
            await File.WriteAllTextAsync(tempPath, xmlContent, new UnicodeEncoding(bigEndian: false, byteOrderMark: true), cancellationToken).ConfigureAwait(false);

            DscToolProcessResult result = await processRunner.RunAsync(
                schtasks,
                ["/Create", "/TN", name, "/XML", tempPath, "/F"],
                timeout: TimeSpan.FromSeconds(60),
                cancellationToken).ConfigureAwait(false);

            if (!result.Found || result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"Registering scheduled task '{name}' via schtasks.exe failed (exit {result.ExitCode}): {WindowsHostFactory.CombineOutput(result).Trim()}");
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Best-effort cleanup of temp XML file.
                }
            }
        }
    }

    internal static ScheduledTaskInfo ParseTaskXml(string name, string xmlText)
    {
        XDocument doc = XDocument.Parse(xmlText);
        XElement? root = doc.Root;
        if (root is null)
        {
            throw new FormatException("Scheduled task XML document is empty.");
        }

        List<ScheduledTaskActionInfo> actions = [];
        XElement? actionsEl = FindChildLocal(root, "Actions");
        if (actionsEl is not null)
        {
            foreach (XElement execEl in actionsEl.Elements().Where(e => e.Name.LocalName == "Exec"))
            {
                string command = FindChildLocal(execEl, "Command")?.Value ?? string.Empty;
                string arguments = FindChildLocal(execEl, "Arguments")?.Value ?? string.Empty;
                actions.Add(new ScheduledTaskActionInfo(command, arguments));
            }
        }

        string userId = string.Empty;
        string groupId = string.Empty;
        string runLevel = string.Empty;
        XElement? principalsEl = FindChildLocal(root, "Principals");
        XElement? firstPrincipal = principalsEl?.Elements().FirstOrDefault(e => e.Name.LocalName == "Principal");
        if (firstPrincipal is not null)
        {
            userId = FindChildLocal(firstPrincipal, "UserId")?.Value ?? string.Empty;
            groupId = FindChildLocal(firstPrincipal, "GroupId")?.Value ?? string.Empty;
            runLevel = FindChildLocal(firstPrincipal, "RunLevel")?.Value ?? string.Empty;
        }

        bool hasLogonTrigger = false;
        XElement? triggersEl = FindChildLocal(root, "Triggers");
        if (triggersEl is not null)
        {
            hasLogonTrigger = triggersEl.Elements().Any(e => e.Name.LocalName == "LogonTrigger");
        }

        bool allowBatteries = false;
        TimeSpan? executionLimit = null;
        XElement? settingsEl = FindChildLocal(root, "Settings");
        if (settingsEl is not null)
        {
            string? disallow = FindChildLocal(settingsEl, "DisallowStartIfOnBatteries")?.Value;
            allowBatteries = string.Equals(disallow, "false", StringComparison.OrdinalIgnoreCase);

            string? limitText = FindChildLocal(settingsEl, "ExecutionTimeLimit")?.Value;
            if (!string.IsNullOrWhiteSpace(limitText))
            {
                try
                {
                    executionLimit = XmlConvert.ToTimeSpan(limitText);
                }
                catch (FormatException)
                {
                    executionLimit = null;
                }
            }
        }

        return new ScheduledTaskInfo(
            name,
            actions,
            userId,
            groupId,
            runLevel,
            hasLogonTrigger,
            allowBatteries,
            executionLimit);
    }

    internal static string BuildTaskXml(
        string execute,
        string? arguments,
        string? groupId,
        string? userId,
        string? normalizedRunLevel,
        bool triggerAtLogOn,
        bool allowStartIfOnBatteries,
        int executionTimeLimitHours)
    {
        XNamespace ns = TaskNs;

        XElement triggersEl = new(ns + "Triggers");
        if (triggerAtLogOn)
        {
            triggersEl.Add(new XElement(ns + "LogonTrigger", new XElement(ns + "Enabled", "true")));
        }

        XElement principalEl = new(ns + "Principal", new XAttribute("id", "Author"));
        if (!string.IsNullOrWhiteSpace(groupId))
        {
            principalEl.Add(new XElement(ns + "GroupId", groupId));
        }
        else if (!string.IsNullOrWhiteSpace(userId))
        {
            principalEl.Add(new XElement(ns + "UserId", userId));
            principalEl.Add(new XElement(ns + "LogonType", "InteractiveToken"));
        }

        if (!string.IsNullOrWhiteSpace(normalizedRunLevel))
        {
            string xmlRunLevel = string.Equals(normalizedRunLevel, "Highest", StringComparison.OrdinalIgnoreCase)
                ? "HighestAvailable"
                : "LeastPrivilege";
            principalEl.Add(new XElement(ns + "RunLevel", xmlRunLevel));
        }

        XElement settingsEl = new(
            ns + "Settings",
            new XElement(ns + "DisallowStartIfOnBatteries", allowStartIfOnBatteries ? "false" : "true"),
            new XElement(ns + "StopIfGoingOnBatteries", allowStartIfOnBatteries ? "false" : "true"));

        if (executionTimeLimitHours > 0)
        {
            settingsEl.Add(new XElement(
                ns + "ExecutionTimeLimit",
                XmlConvert.ToString(TimeSpan.FromHours(executionTimeLimitHours))));
        }

        XElement execEl = new(ns + "Exec", new XElement(ns + "Command", execute));
        if (!string.IsNullOrEmpty(arguments))
        {
            execEl.Add(new XElement(ns + "Arguments", arguments));
        }

        XDocument doc = new(
            new XDeclaration("1.0", "utf-16", null),
            new XElement(
                ns + "Task",
                new XAttribute("version", "1.2"),
                triggersEl,
                new XElement(ns + "Principals", principalEl),
                settingsEl,
                new XElement(ns + "Actions", new XAttribute("Context", "Author"), execEl)));

        return doc.ToString();
    }

    private static XElement? FindChildLocal(XElement parent, string localName)
    {
        return parent.Elements().FirstOrDefault(e => e.Name.LocalName == localName);
    }
}

internal sealed partial class NativeWindowsPrincipalResolver : IWindowsPrincipalResolver
{
    private const int ErrorInsufficientBuffer = 122;
    private const string LocalSystemSid = "S-1-5-18";

    public static NativeWindowsPrincipalResolver Shared { get; } = new();

    public unsafe string? TryResolveToSid(string principal)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(principal))
        {
            return null;
        }

        string trimmed = principal.Trim();
        if (trimmed.StartsWith("S-", StringComparison.OrdinalIgnoreCase)
            && TryCanonicalizeSidString(trimmed) is { } canonicalSid)
        {
            return canonicalSid;
        }

        // LookupAccountNameW does not accept LocalSystem even though Windows service/task configs use it for S-1-5-18.
        if (string.Equals(trimmed, "LocalSystem", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, @"NT AUTHORITY\LocalSystem", StringComparison.OrdinalIgnoreCase))
        {
            return LocalSystemSid;
        }

        // LookupAccountNameW rejects the ".\" local-machine shorthand; expand it to the machine name.
        string lookupName = trimmed.StartsWith(@".\", StringComparison.Ordinal) && trimmed.Length > 2
            ? string.Concat(Environment.MachineName, @"\", trimmed[2..])
            : trimmed;

        uint sidLength = 0;
        uint domainLength = 0;
        bool initial = LookupAccountNameW(null, lookupName, null, ref sidLength, null, ref domainLength, out _);
        if (!initial && (Marshal.GetLastPInvokeError() != ErrorInsufficientBuffer || sidLength == 0))
        {
            return null;
        }

        if (sidLength == 0)
        {
            return null;
        }

        byte[] sidBuffer = new byte[sidLength];
        ushort[] domainBuffer = new ushort[Math.Max(domainLength, 1u)];
        fixed (byte* pSid = sidBuffer)
        fixed (ushort* pDomain = domainBuffer)
        {
            if (!LookupAccountNameW(null, lookupName, pSid, ref sidLength, pDomain, ref domainLength, out _))
            {
                return null;
            }

            return ConvertSidPointerToString((nint)pSid);
        }
    }

    private static string? TryCanonicalizeSidString(string sidString)
    {
        if (!ConvertStringSidToSidW(sidString, out nint pSid))
        {
            return null;
        }

        try
        {
            return ConvertSidPointerToString(pSid);
        }
        finally
        {
            _ = LocalFree(pSid);
        }
    }

    private static string? ConvertSidPointerToString(nint pSid)
    {
        if (!ConvertSidToStringSidW(pSid, out nint pStringSid))
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(pStringSid);
        }
        finally
        {
            _ = LocalFree(pStringSid);
        }
    }

    [LibraryImport("advapi32.dll", EntryPoint = "LookupAccountNameW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool LookupAccountNameW(
        string? lpSystemName,
        string lpAccountName,
        byte* sid,
        ref uint cbSid,
        ushort* referencedDomainName,
        ref uint cchReferencedDomainName,
        out uint peUse);

    [LibraryImport("advapi32.dll", EntryPoint = "ConvertStringSidToSidW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertStringSidToSidW(
        string stringSid,
        out nint sid);

    [LibraryImport("advapi32.dll", EntryPoint = "ConvertSidToStringSidW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertSidToStringSidW(
        nint sid,
        out nint stringSid);

    [LibraryImport("kernel32.dll")]
    private static partial nint LocalFree(nint hMem);
}