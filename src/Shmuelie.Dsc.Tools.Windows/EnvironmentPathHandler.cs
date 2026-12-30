using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;

namespace Shmuelie.Dsc.Tools.Windows;

internal sealed partial class NativeEnvironmentPathStore : IEnvironmentPathStore
{
    private const string MachineEnvKey = @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
    private const string UserEnvKey = @"HKCU\Environment";
    private const uint KeyQueryValue = 0x0001;
    private const uint KeySetValue = 0x0002;
    private const uint RegSz = 1;
    private const uint RegExpandSz = 2;
    private const int ErrorSuccess = 0;
    private const int ErrorFileNotFound = 2;
    private const int ErrorMoreData = 234;
    private const uint WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;
    private static readonly nint HwndBroadcast = new(0xFFFF);

    public static NativeEnvironmentPathStore Shared { get; } = new();

    public unsafe string? GetRawPath(string scope)
    {
        string keyPath = ResolveKeyPath(scope);
        (nint hive, string subKey) = NativeWindowsRegistryStore.ParseKeyPath(keyPath);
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
            int queryStatus = RegQueryValueExW(hKey, "Path", nint.Zero, &type, null, &byteLength);
            if (queryStatus == ErrorFileNotFound)
            {
                return null;
            }

            if (queryStatus != ErrorSuccess && queryStatus != ErrorMoreData)
            {
                throw new Win32Exception(queryStatus, $"Failed to query registry value '{keyPath}\\Path'.");
            }

            if (type != RegSz && type != RegExpandSz)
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
                queryStatus = RegQueryValueExW(hKey, "Path", nint.Zero, &type, pBuf, &byteLength);
                if (queryStatus != ErrorSuccess)
                {
                    throw new Win32Exception(queryStatus, $"Failed to read registry value '{keyPath}\\Path'.");
                }
            }

            return Encoding.Unicode.GetString(buffer, 0, (int)byteLength).TrimEnd('\0');
        }
        finally
        {
            _ = RegCloseKey(hKey);
        }
    }

    public unsafe void SetRawExpandPath(string scope, string rawPath)
    {
        string keyPath = ResolveKeyPath(scope);
        (nint hive, string subKey) = NativeWindowsRegistryStore.ParseKeyPath(keyPath);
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
            throw new Win32Exception(createStatus, $"Failed to open registry key '{keyPath}' for writing.");
        }

        try
        {
            byte[] bytes = Encoding.Unicode.GetBytes(rawPath + '\0');
            fixed (byte* pBytes = bytes)
            {
                int setStatus = RegSetValueExW(hKey, "Path", 0, RegExpandSz, pBytes, (uint)bytes.Length);
                if (setStatus != ErrorSuccess)
                {
                    throw new Win32Exception(setStatus, $"Failed to write REG_EXPAND_SZ value '{keyPath}\\Path'.");
                }
            }
        }
        finally
        {
            _ = RegCloseKey(hKey);
        }
    }

    public void BroadcastEnvironmentChange()
    {
        _ = SendMessageTimeoutW(
            HwndBroadcast,
            WmSettingChange,
            nint.Zero,
            "Environment",
            SmtoAbortIfHung,
            5000,
            out _);
    }

    internal static string ResolveKeyPath(string scope) =>
        string.Equals(scope, "Machine", StringComparison.OrdinalIgnoreCase)
            ? MachineEnvKey
            : UserEnvKey;

    [LibraryImport("advapi32.dll", EntryPoint = "RegOpenKeyExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegOpenKeyExW(nint hKey, string lpSubKey, uint ulOptions, uint samDesired, out nint phkResult);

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

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint SendMessageTimeoutW(
        nint hWnd,
        uint msg,
        nint wParam,
        string lParam,
        uint fuFlags,
        uint uTimeout,
        out nint lpdwResult);
}

internal sealed class EnvironmentPathHandler(
    IWindowsPlatform platform,
    IEnvironmentPathStore pathStore)
    : DscSchemaResourceHandlerBase<EnvironmentPathProperties>(
        ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathProperties),
      IDscResourceHandler
{
    public override string ResourceType => EnvironmentPathResource.ResourceType;

    public override string CommandName => "environment-path";

    public override string Description => "Manage individual entries in the Windows Machine or User PATH environment variable.";

    public override IReadOnlyList<string> Tags => ["Windows", "Environment", "PATH"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static string NormalizeEntryForComparison(string entry)
    {
        string trimmed = entry.Trim();
        // Preserve bare drive root like "C:\" while trimming trailing separators on subdirectories.
        while (trimmed.Length > 3 && (trimmed.EndsWith('\\') || trimmed.EndsWith('/')))
        {
            trimmed = trimmed[..^1];
        }

        return trimmed;
    }

    internal static List<string> SplitEntries(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            return [];
        }

        List<string> entries = [];
        foreach (string part in rawPath.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = part.Trim();
            if (trimmed.Length > 0)
            {
                entries.Add(trimmed);
            }
        }

        return entries;
    }

    protected override Task<EnvironmentPathProperties> GetCoreAsync(
        EnvironmentPathProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        (string scope, string position) = ValidateInput(desired);
        List<string> entries = SplitEntries(pathStore.GetRawPath(scope));
        string normalizedDesired = NormalizeEntryForComparison(desired.Entry);
        bool exists = entries.Any(e => StringComparer.OrdinalIgnoreCase.Equals(NormalizeEntryForComparison(e), normalizedDesired));

        return Task.FromResult(new EnvironmentPathProperties
        {
            Entry = desired.Entry,
            Scope = scope,
            Position = position,
            Exist = exists,
        });
    }

    protected override async Task<DscResourceTestResult<EnvironmentPathProperties>> TestCoreAsync(
        EnvironmentPathProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        EnvironmentPathProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;
        bool inDesiredState = (actual.Exist == true) == desiredExist;
        return new DscResourceTestResult<EnvironmentPathProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["_exist"]);
    }

    protected override async Task<DscResourceSetResult<EnvironmentPathProperties>> SetCoreAsync(
        EnvironmentPathProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        (string scope, string position) = ValidateInput(desired);
        DscResourceTestResult<EnvironmentPathProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<EnvironmentPathProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        EnvironmentPathProperties after = test.ActualState with { Exist = desiredExist };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<EnvironmentPathProperties>(test.ActualState, after, ["_exist"]);
        }

        List<string> entries = SplitEntries(pathStore.GetRawPath(scope));
        string normalizedDesired = NormalizeEntryForComparison(desired.Entry);

        if (desiredExist)
        {
            if (string.Equals(position, "Prepend", StringComparison.OrdinalIgnoreCase))
            {
                entries.Insert(0, desired.Entry.Trim());
            }
            else
            {
                entries.Add(desired.Entry.Trim());
            }
        }
        else
        {
            entries.RemoveAll(e => StringComparer.OrdinalIgnoreCase.Equals(NormalizeEntryForComparison(e), normalizedDesired));
        }

        pathStore.SetRawExpandPath(scope, string.Join(';', entries));
        pathStore.BroadcastEnvironmentChange();
        return new DscResourceSetResult<EnvironmentPathProperties>(test.ActualState, after, ["_exist"]);
    }

    protected override Task DeleteCoreAsync(
        EnvironmentPathProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        (string scope, _) = ValidateInput(desired);
        List<string> entries = SplitEntries(pathStore.GetRawPath(scope));
        string normalizedDesired = NormalizeEntryForComparison(desired.Entry);
        int removed = entries.RemoveAll(e => StringComparer.OrdinalIgnoreCase.Equals(NormalizeEntryForComparison(e), normalizedDesired));
        if (removed > 0)
        {
            pathStore.SetRawExpandPath(scope, string.Join(';', entries));
            pathStore.BroadcastEnvironmentChange();
        }

        return Task.CompletedTask;
    }

    Task<DscConfigurationDocument> IDscResourceHandler.ExportAsync(
        JsonElement? properties,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        string? scopeFilter = null;
        if (properties is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined } element)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new DscResourceInputException($"Resource '{ResourceType}' export filter must be a JSON object.");
            }

            if (element.TryGetProperty("scope", out JsonElement scopeEl) && scopeEl.ValueKind != JsonValueKind.Null)
            {
                if (scopeEl.ValueKind != JsonValueKind.String)
                {
                    throw new DscResourceInputException("Parameter 'scope' must be a string.");
                }

                scopeFilter = NormalizeScope(scopeEl.GetString());
            }
        }

        return Task.FromResult(ExportScopes(scopeFilter));
    }

    protected override Task<DscConfigurationDocument> ExportCoreAsync(
        EnvironmentPathProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        string? scopeFilter = filter?.Scope is null ? null : NormalizeScope(filter.Scope);
        return Task.FromResult(ExportScopes(scopeFilter));
    }

    private DscConfigurationDocument ExportScopes(string? scopeFilter)
    {
        string[] scopes = scopeFilter is not null ? [scopeFilter] : ["Machine", "User"];
        List<DscConfigurationResource> resources = [];

        foreach (string scope in scopes)
        {
            List<string> entries = SplitEntries(pathStore.GetRawPath(scope));
            for (int i = 0; i < entries.Count; i++)
            {
                EnvironmentPathResource res = new()
                {
                    Name = $"env-path-{scope.ToLowerInvariant()}-{i}",
                    Properties = new EnvironmentPathProperties
                    {
                        Entry = entries[i],
                        Scope = scope,
                        Exist = true,
                    },
                };
                resources.Add(DscConfigurationResource.FromResource(
                    res,
                    ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathResource));
            }
        }

        return new DscConfigurationDocument
        {
            Schema = WindowsHostFactory.ExportDocumentSchemaUri,
            Resources = resources,
        };
    }

    private static (string Scope, string Position) ValidateInput(EnvironmentPathProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.Entry))
        {
            throw new DscResourceInputException("Parameter 'entry' must be a non-empty string.");
        }

        if (desired.Entry.Contains(';') || desired.Entry.IndexOfAny(['\0', '\r', '\n']) >= 0)
        {
            throw new DscResourceInputException("Parameter 'entry' cannot contain ';' or control characters.");
        }

        string scope = NormalizeScope(desired.Scope ?? "User");
        string position = NormalizePosition(desired.Position ?? "Append");
        return (scope, position);
    }

    private static string NormalizeScope(string? scope)
    {
        if (string.Equals(scope, "Machine", StringComparison.OrdinalIgnoreCase))
        {
            return "Machine";
        }

        if (string.Equals(scope, "User", StringComparison.OrdinalIgnoreCase))
        {
            return "User";
        }

        throw new DscResourceInputException($"Parameter 'scope' value '{scope}' must be 'Machine' or 'User'.");
    }

    private static string NormalizePosition(string? position)
    {
        if (string.Equals(position, "Append", StringComparison.OrdinalIgnoreCase))
        {
            return "Append";
        }

        if (string.Equals(position, "Prepend", StringComparison.OrdinalIgnoreCase))
        {
            return "Prepend";
        }

        throw new DscResourceInputException($"Parameter 'position' value '{position}' must be 'Append' or 'Prepend'.");
    }
}