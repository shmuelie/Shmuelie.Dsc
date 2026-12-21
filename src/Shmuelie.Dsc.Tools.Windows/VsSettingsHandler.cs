using System.Text.Json;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;

namespace Shmuelie.Dsc.Tools.Windows;

internal sealed partial class VsSettingsHandler(
    IWindowsPlatform platform,
    IDscToolProcessRunner processRunner,
    IVsEnvironment vsEnvironment)
    : DscResourceHandlerBase<VsSettingsProperties>(
        ShmuelieWindowsResourcesJsonSerializerContext.Default.VsSettingsProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "VsSettings",
          "type": "object",
          "additionalProperties": false,
          "required": ["productId", "channelId", "settingsFile"],
          "properties": {
            "productId": {
              "type": "string",
              "minLength": 1,
              "description": "Visual Studio product ID passed to vswhere -products."
            },
            "channelId": {
              "type": "string",
              "minLength": 1,
              "description": "Visual Studio channel ID (for example, VisualStudio.18.Release) or major-version prefix."
            },
            "settingsFile": {
              "type": "string",
              "minLength": 1,
              "description": "Path to the source .vssettings file to import."
            },
            "timeoutSeconds": {
              "type": "integer",
              "minimum": 1,
              "default": 180,
              "description": "Maximum seconds to wait for devenv.exe to finish importing."
            },
            "localAppDataDir": {
              "type": "string",
              "description": "Optional override for LOCALAPPDATA to locate the target instance's Settings directory."
            },
            "inSync": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether CurrentSettings.vssettings and its SHA-256 stamp match settingsFile."
            }
          }
        }
        """;

    private const int DefaultTimeoutSeconds = 180;

    public override string ResourceType => VsSettingsResource.ResourceType;

    public override string CommandName => "vs-settings";

    public override string Description => "Idempotently import a Visual Studio .vssettings file for a target instance.";

    public override IReadOnlyList<string> Tags => ["Windows", "VisualStudio", "Settings"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal sealed record VsInstanceInfo(
        string InstanceId,
        string InstallationPath,
        Version InstallationVersion,
        string ChannelId,
        string ProductPath,
        bool IsComplete,
        bool IsLaunchable,
        bool IsRebootRequired);

    internal static VsInstanceInfo? SelectBestInstance(string vsWhereJson, string channelId)
    {
        if (string.IsNullOrWhiteSpace(vsWhereJson))
        {
            return null;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(vsWhereJson).Trim();
        if (clean.Length == 0)
        {
            return null;
        }

        bool isVersionPrefix = VersionPrefixRegex().IsMatch(channelId);
        Regex? prefixRegex = isVersionPrefix
            ? new Regex($"^{Regex.Escape(channelId)}(?:\\.|$)", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
            : null;

        List<VsInstanceInfo> matches = [];
        using JsonDocument doc = JsonDocument.Parse(clean);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement inst in doc.RootElement.EnumerateArray())
        {
            if (inst.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string? instanceId = TryGetString(inst, "instanceId");
            string? installPath = TryGetString(inst, "installationPath");
            string? installVerText = TryGetString(inst, "installationVersion");
            if (string.IsNullOrWhiteSpace(instanceId)
                || string.IsNullOrWhiteSpace(installPath)
                || !Version.TryParse(installVerText, out Version? parsedVer))
            {
                continue;
            }

            string instChannel = TryGetString(inst, "channelId") ?? string.Empty;
            bool matched = string.Equals(instChannel, channelId, StringComparison.OrdinalIgnoreCase)
                || (prefixRegex is not null && prefixRegex.IsMatch(installVerText));
            if (!matched)
            {
                continue;
            }

            string? productPath = TryGetString(inst, "productPath");
            if (string.IsNullOrWhiteSpace(productPath))
            {
                productPath = Path.Combine(installPath, "Common7", "IDE", "devenv.exe");
            }

            bool isComplete = TryGetBool(inst, "isComplete", defaultValue: true);
            bool isLaunchable = TryGetBool(inst, "isLaunchable", defaultValue: true);
            bool isRebootRequired = TryGetBool(inst, "isRebootRequired", defaultValue: false);

            matches.Add(new VsInstanceInfo(
                instanceId,
                installPath,
                parsedVer,
                instChannel,
                productPath,
                isComplete,
                isLaunchable,
                isRebootRequired));
        }

        return matches.Count == 0
            ? null
            : matches
                .OrderByDescending(m => m.IsComplete && !m.IsRebootRequired && m.IsLaunchable)
                .ThenByDescending(m => m.IsLaunchable)
                .ThenByDescending(m => m.IsComplete)
                .ThenByDescending(m => !m.IsRebootRequired)
                .ThenByDescending(m => m.InstallationVersion)
                .First();
    }

    protected override async Task<VsSettingsProperties> GetCoreAsync(
        VsSettingsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);
        bool inSync = await EvaluateInSyncAsync(desired, context, cancellationToken).ConfigureAwait(false);

        return new VsSettingsProperties
        {
            ProductId = desired.ProductId,
            ChannelId = desired.ChannelId,
            SettingsFile = desired.SettingsFile,
            TimeoutSeconds = desired.TimeoutSeconds ?? DefaultTimeoutSeconds,
            LocalAppDataDir = desired.LocalAppDataDir,
            InSync = inSync,
        };
    }

    protected override async Task<DscResourceTestResult<VsSettingsProperties>> TestCoreAsync(
        VsSettingsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VsSettingsProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.InSync == true;
        return new DscResourceTestResult<VsSettingsProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["inSync"]);
    }

    protected override async Task<DscResourceSetResult<VsSettingsProperties>> SetCoreAsync(
        VsSettingsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        int timeoutSeconds = ValidateInput(desired);

        string resolvedSettings = Path.GetFullPath(desired.SettingsFile);
        if (!File.Exists(resolvedSettings))
        {
            throw new FileNotFoundException($"Visual Studio settings file '{desired.SettingsFile}' does not exist.", resolvedSettings);
        }

        VsInstanceInfo? instance = await FindInstanceAsync(desired.ProductId, desired.ChannelId, cancellationToken).ConfigureAwait(false);
        if (instance is null)
        {
            throw new InvalidOperationException(
                $"No installed Visual Studio instance matched ProductId '{desired.ProductId}' and ChannelId '{desired.ChannelId}'.");
        }

        if (!instance.IsLaunchable)
        {
            throw new InvalidOperationException(FormatUnlaunchableMessage(instance));
        }

        (string currentSettingsPath, string stampPath) = GetSettingsPaths(instance, desired.LocalAppDataDir);
        string expectedHash = DscFileUtilities.ComputeSha256Hex(resolvedSettings);
        bool alreadyInSync = File.Exists(currentSettingsPath)
            && File.Exists(stampPath)
            && string.Equals(File.ReadAllText(stampPath).Trim(), expectedHash, StringComparison.OrdinalIgnoreCase);

        VsSettingsProperties before = new()
        {
            ProductId = desired.ProductId,
            ChannelId = desired.ChannelId,
            SettingsFile = desired.SettingsFile,
            TimeoutSeconds = timeoutSeconds,
            LocalAppDataDir = desired.LocalAppDataDir,
            InSync = alreadyInSync,
        };

        if (alreadyInSync)
        {
            return new DscResourceSetResult<VsSettingsProperties>(before, before, []);
        }

        VsSettingsProperties after = before with { InSync = true };
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<VsSettingsProperties>(before, after, ["inSync"]);
        }

        if (!File.Exists(instance.ProductPath))
        {
            throw new FileNotFoundException($"Visual Studio executable '{instance.ProductPath}' was not found.", instance.ProductPath);
        }

        if (vsEnvironment.IsDevenvRunning(instance.ProductPath))
        {
            throw new InvalidOperationException(
                $"Cannot import Visual Studio settings while devenv.exe is running for '{instance.InstallationPath}'. Close Visual Studio and retry.");
        }

        DscToolProcessResult importResult = await processRunner.RunAsync(
            instance.ProductPath,
            ["/NoSplash", "/ResetSettings", resolvedSettings, "/Command", "File.Exit"],
            timeout: TimeSpan.FromSeconds(timeoutSeconds),
            cancellationToken).ConfigureAwait(false);

        if (!importResult.Found || importResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Visual Studio devenv.exe failed to import '{desired.SettingsFile}' (exit {importResult.ExitCode}).");
        }

        DscFileUtilities.WriteAllTextUtf8NoBomAtomic(stampPath, expectedHash + "\n");
        return new DscResourceSetResult<VsSettingsProperties>(before, after, ["inSync"]);
    }

    private async Task<bool> EvaluateInSyncAsync(
        VsSettingsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string resolvedSettings = Path.GetFullPath(desired.SettingsFile);
        if (!File.Exists(resolvedSettings))
        {
            return false;
        }

        VsInstanceInfo? instance = await FindInstanceAsync(desired.ProductId, desired.ChannelId, cancellationToken).ConfigureAwait(false);
        if (instance is null)
        {
            return false;
        }

        if (!instance.IsLaunchable)
        {
            await context.TraceAsync(DscMessageLevel.Warning, FormatUnlaunchableMessage(instance), cancellationToken).ConfigureAwait(false);
            return false;
        }

        (string currentSettingsPath, string stampPath) = GetSettingsPaths(instance, desired.LocalAppDataDir);
        if (!File.Exists(currentSettingsPath) || !File.Exists(stampPath))
        {
            return false;
        }

        string expectedHash = DscFileUtilities.ComputeSha256Hex(resolvedSettings);
        string recordedHash = File.ReadAllText(stampPath).Trim();
        return string.Equals(recordedHash, expectedHash, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<VsInstanceInfo?> FindInstanceAsync(string productId, string channelId, CancellationToken cancellationToken)
    {
        DscToolProcessRunner.ValidateShellSafeArgument(productId, "productId");
        string? vsWhere = vsEnvironment.ResolveVsWherePath();
        if (string.IsNullOrWhiteSpace(vsWhere))
        {
            return null;
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            vsWhere,
            ["-products", productId, "-all", "-prerelease", "-format", "json", "-utf8"],
            timeout: TimeSpan.FromSeconds(30),
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Visual Studio instance discovery failed (exit {result.ExitCode}): {WindowsHostFactory.CombineOutput(result).Trim()}");
        }

        return SelectBestInstance(result.StandardOutput, channelId);
    }

    private static string FormatUnlaunchableMessage(VsInstanceInfo instance)
    {
        if (instance.IsRebootRequired)
        {
            return $"Visual Studio instance '{instance.InstanceId}' at '{instance.InstallationPath}' requires a system reboot before settings can be imported (isRebootRequired=true, isLaunchable=false). Reboot and retry.";
        }

        return $"Visual Studio instance '{instance.InstanceId}' at '{instance.InstallationPath}' is incomplete or not launchable (isComplete={instance.IsComplete}, isLaunchable=false). Complete installation or repair Visual Studio and retry.";
    }

    private (string CurrentSettingsPath, string StampPath) GetSettingsPaths(VsInstanceInfo instance, string? localAppDataOverride)
    {
        string localAppData = !string.IsNullOrWhiteSpace(localAppDataOverride)
            ? Path.GetFullPath(localAppDataOverride)
            : vsEnvironment.GetDefaultLocalAppDataDir();

        string settingsDir = Path.Combine(
            localAppData,
            "Microsoft",
            "VisualStudio",
            $"{instance.InstallationVersion.Major}.0_{instance.InstanceId}",
            "Settings");

        return (
            Path.Combine(settingsDir, "CurrentSettings.vssettings"),
            Path.Combine(settingsDir, "Shmuelie.Dsc.vssettings.sha256"));
    }

    private static bool TryGetBool(JsonElement obj, string propertyName, bool defaultValue)
    {
        if (obj.TryGetProperty(propertyName, out JsonElement prop))
        {
            if (prop.ValueKind == JsonValueKind.True)
            {
                return true;
            }

            if (prop.ValueKind == JsonValueKind.False)
            {
                return false;
            }
        }

        return defaultValue;
    }

    private static string? TryGetString(JsonElement obj, string propertyName)
    {
        return obj.TryGetProperty(propertyName, out JsonElement prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;
    }

    private static int ValidateInput(VsSettingsProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.ProductId))
        {
            throw new DscResourceInputException("Property 'productId' is required and cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(desired.ChannelId))
        {
            throw new DscResourceInputException("Property 'channelId' is required and cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(desired.SettingsFile))
        {
            throw new DscResourceInputException("Property 'settingsFile' is required and cannot be empty.");
        }

        int timeout = desired.TimeoutSeconds ?? DefaultTimeoutSeconds;
        if (timeout <= 0)
        {
            throw new DscResourceInputException("Property 'timeoutSeconds' must be greater than zero.");
        }

        return timeout;
    }

    [GeneratedRegex(@"^(\d+)(?:\.(\d+))?$")]
    private static partial Regex VersionPrefixRegex();
}