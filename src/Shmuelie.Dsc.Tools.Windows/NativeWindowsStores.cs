using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.Windows;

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

internal sealed class DefaultVsEnvironment(IDscToolProcessRunner processRunner) : IVsEnvironment
{
    public string? ResolveVsWherePath()
    {
        string? programFilesX86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
        if (!string.IsNullOrWhiteSpace(programFilesX86))
        {
            string candidate = Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "vswhere.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        string? resolved = processRunner.ResolveExecutable("vswhere");
        if (resolved is not null)
        {
            return resolved;
        }

        processRunner.RefreshProcessPath();
        return processRunner.ResolveExecutable("vswhere");
    }

    public string? ResolveVsInstallerPath()
    {
        string? programFilesX86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
        if (!string.IsNullOrWhiteSpace(programFilesX86))
        {
            string candidate = Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "vs_installer.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        string? vswhere = ResolveVsWherePath();
        if (!string.IsNullOrWhiteSpace(vswhere))
        {
            string? dir = Path.GetDirectoryName(vswhere);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                string sibling = Path.Combine(dir, "vs_installer.exe");
                if (File.Exists(sibling))
                {
                    return sibling;
                }
            }
        }

        return processRunner.ResolveExecutable("vs_installer");
    }

    public string GetVsInstancesRootPath()
    {
        string? programData = Environment.GetEnvironmentVariable("ProgramData");
        if (string.IsNullOrWhiteSpace(programData))
        {
            programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        }

        return Path.Combine(programData, "Microsoft", "VisualStudio", "Packages", "_Instances");
    }

    public bool IsDevenvRunning(string devenvPath)
    {
        string targetFull = Path.GetFullPath(devenvPath);
        foreach (Process proc in Process.GetProcessesByName("devenv"))
        {
            try
            {
                string? procPath = proc.MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(procPath)
                    && string.Equals(Path.GetFullPath(procPath), targetFull, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
                // Ignore inaccessible processes owned by other sessions.
            }
            finally
            {
                proc.Dispose();
            }
        }

        return false;
    }

    public string GetDefaultLocalAppDataDir()
    {
        string? envVal = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (!string.IsNullOrWhiteSpace(envVal))
        {
            return envVal;
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }
}