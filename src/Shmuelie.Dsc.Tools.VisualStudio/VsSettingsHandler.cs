using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;
using VsInstanceInfo = Shmuelie.Dsc.Tools.VisualStudio.VsWhereHelper.VsInstanceInfo;

namespace Shmuelie.Dsc.Tools.VisualStudio;

internal sealed partial class VsSettingsHandler(
    IVisualStudioPlatform platform,
    IDscToolProcessRunner processRunner,
    IVsEnvironment vsEnvironment)
    : DscSchemaResourceHandlerBase<VsSettingsProperties>(
        ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsSettingsProperties)
{
    private const int DefaultTimeoutSeconds = 180;

    public override string ResourceType => VsSettingsResource.ResourceType;

    public override string CommandName => "vs-settings";

    public override string Description => "Idempotently import a Visual Studio .vssettings file for a target instance.";

    public override IReadOnlyList<string> Tags => ["Windows", "VisualStudio", "Settings"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    internal static VsInstanceInfo? SelectBestInstance(string vsWhereJson, string channelId) =>
        VsWhereHelper.SelectBestInstance(vsWhereJson, channelId, allowVersionPrefix: true);

    protected override async Task<VsSettingsProperties> GetCoreAsync(
        VsSettingsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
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
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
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

    private Task<VsInstanceInfo?> FindInstanceAsync(string productId, string channelId, CancellationToken cancellationToken) =>
        new VsWhereHelper(processRunner, vsEnvironment).FindInstanceAsync(
            productId, channelId, null, cancellationToken, allowVersionPrefix: true, utf8: true);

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
}