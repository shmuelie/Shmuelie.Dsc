using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

namespace Shmuelie.Dsc.Tools.VisualStudio;

internal sealed class VsInstanceHandler(
    IVisualStudioPlatform platform,
    IDscToolProcessRunner processRunner,
    IVsEnvironment vsEnvironment)
    : DscSchemaResourceHandlerBase<VsInstanceProperties>(
        ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsInstanceProperties)
{
    public override string ResourceType => VsInstanceResource.ResourceType;

    public override string CommandName => "vs-instance";

    public override string Description => "Installs or uninstalls a Visual Studio instance by product and channel, with optional custom channel URIs.";

    public override IReadOnlyList<string> Tags => ["Windows", "VisualStudio", "Instance", "Installer"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf | DscResourceCapabilities.Delete;

    public override bool HandlesExist => true;

    protected override async Task<VsInstanceProperties> GetCoreAsync(
        VsInstanceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);
        VsWhereHelper.VsInstanceInfo? instance = await new VsWhereHelper(processRunner, vsEnvironment)
            .FindInstanceAsync(desired.ProductId, desired.ChannelId, desired.InstallPath, cancellationToken).ConfigureAwait(false);

        return desired with
        {
            InstallChannelUri = desired.InstallChannelUri ?? desired.ChannelUri,
            IncludeRecommended = desired.IncludeRecommended ?? true,
            TimeoutSeconds = desired.TimeoutSeconds ?? 3600,
            Exist = instance is not null,
            InstanceId = instance?.InstanceId,
            InstallationPath = instance?.InstallationPath,
            InstallationVersion = instance?.InstallationVersion.ToString(),
            RestartRequired = instance?.IsRebootRequired == true
                ? [new DscRestartRequired { System = Environment.MachineName }]
                : null,
        };
    }

    protected override async Task<DscResourceTestResult<VsInstanceProperties>> TestCoreAsync(
        VsInstanceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VsInstanceProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.Exist == (desired.Exist ?? true);
        return new DscResourceTestResult<VsInstanceProperties>(actual, inDesiredState, inDesiredState ? [] : ["_exist"]);
    }

    protected override async Task<DscResourceSetResult<VsInstanceProperties>> SetCoreAsync(
        VsInstanceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VsInstanceProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;
        if (before.Exist == desiredExist)
        {
            return new DscResourceSetResult<VsInstanceProperties>(before, before, []);
        }

        List<string> arguments;
        if (desiredExist)
        {
            string? configFile = desired.VsConfigFile is null ? null : Path.GetFullPath(desired.VsConfigFile);
            if (configFile is not null && !File.Exists(configFile))
            {
                throw new DscResourceInputException($"Visual Studio configuration file '{desired.VsConfigFile}' does not exist.");
            }

            arguments = ["install", "--productId", desired.ProductId, "--channelId", desired.ChannelId];
            AddOption(arguments, "--channelUri", desired.ChannelUri);
            AddOption(arguments, "--installChannelUri", desired.InstallChannelUri ?? desired.ChannelUri);
            AddOption(arguments, "--installPath", desired.InstallPath is null ? null : VsWhereHelper.NormalizeDirectoryPath(desired.InstallPath));
            AddOption(arguments, "--config", configFile);
            if (desired.IncludeRecommended ?? true)
            {
                arguments.Add("--includeRecommended");
            }
        }
        else
        {
            arguments = ["uninstall", "--installPath", before.InstallationPath!];
        }

        arguments.AddRange(["--quiet", "--norestart"]);
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            await context.TraceAsync(DscMessageLevel.Information,
                $"WhatIf: would run setup.exe {string.Join(' ', arguments)}.", cancellationToken).ConfigureAwait(false);
            VsInstanceProperties simulated = before with
            {
                Exist = desiredExist,
                InstanceId = null,
                InstallationPath = desiredExist ? desired.InstallPath : null,
                InstallationVersion = null,
                RestartRequired = null,
            };
            return new DscResourceSetResult<VsInstanceProperties>(before, simulated, ["_exist"]);
        }

        string setupExe = vsEnvironment.ResolveSetupExePath()
            ?? throw new InvalidOperationException("Visual Studio Installer setup.exe was not found. Install Visual Studio Installer and retry.");
        TimeSpan timeout = TimeSpan.FromSeconds(desired.TimeoutSeconds ?? 3600);
        await vsEnvironment.WaitForActiveSetupProcessesAsync(timeout, cancellationToken).ConfigureAwait(false);
        DscToolProcessResult result = await vsEnvironment.RunSetupProcessAsync(
            setupExe, arguments, timeout, cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode is not (0 or 3010 or 862968))
        {
            throw new InvalidOperationException(
                $"Visual Studio Installer setup.exe failed (exit {result.ExitCode}): {VisualStudioHostFactory.CombineOutput(result).Trim()}");
        }

        VsInstanceProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode == 3010)
        {
            after = after with { RestartRequired = [new DscRestartRequired { System = Environment.MachineName }] };
        }

        return new DscResourceSetResult<VsInstanceProperties>(before, after, ["_exist"]);
    }

    protected override async Task DeleteCoreAsync(
        VsInstanceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        await SetCoreAsync(desired with { Exist = false }, context, cancellationToken).ConfigureAwait(false);
    }

    private static void AddOption(List<string> arguments, string name, string? value)
    {
        if (value is not null)
        {
            arguments.Add(name);
            arguments.Add(value);
        }
    }

    private static void ValidateInput(VsInstanceProperties desired)
    {
        ValidateArgument(desired.ProductId, "productId", required: true);
        ValidateArgument(desired.ChannelId, "channelId", required: true);
        ValidateArgument(desired.ChannelUri, "channelUri");
        ValidateArgument(desired.InstallChannelUri, "installChannelUri");
        ValidateArgument(desired.InstallPath, "installPath");
        ValidateArgument(desired.VsConfigFile, "vsConfigFile");
        if (desired.TimeoutSeconds is <= 0)
        {
            throw new DscResourceInputException("Property 'timeoutSeconds' must be greater than zero.");
        }

        try
        {
            if (desired.InstallPath is not null)
            {
                _ = Path.GetFullPath(desired.InstallPath);
            }

            if (desired.VsConfigFile is not null)
            {
                _ = Path.GetFullPath(desired.VsConfigFile);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DscResourceInputException($"Invalid Visual Studio installation or configuration file path: {ex.Message}", ex);
        }
    }

    private static void ValidateArgument(string? value, string name, bool required = false)
    {
        if (value is null && !required)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(value) || value.StartsWith('-') || value.Any(char.IsControl))
        {
            throw new DscResourceInputException($"Property '{name}' must be non-empty and contain no control characters or leading option prefix.");
        }
    }
}