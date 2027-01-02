using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

namespace Shmuelie.Dsc.Tools.VisualStudio;

internal sealed class VsExtensionHandler(
    IVisualStudioPlatform platform,
    IDscToolProcessRunner processRunner,
    IVsEnvironment vsEnvironment,
    HttpClient? httpClient = null)
    : DscSchemaResourceHandlerBase<VsExtensionProperties>(
        ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionProperties)
{
    private readonly VsWhereHelper _discovery = new(processRunner, vsEnvironment);
    private readonly VsExtensionOperations _extensions = new(processRunner, httpClient);

    public override string ResourceType => VsExtensionResource.ResourceType;

    public override string CommandName => "vs-extension";

    public override string Description => "Manage a Visual Studio VSIX extension across matching instances.";

    public override IReadOnlyList<string> Tags => ["Windows", "VisualStudio", "VSIX", "Extension"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf | DscResourceCapabilities.Delete;

    public override bool HandlesExist => true;

    internal static (string Id, string Version)? ParseVsixManifestIdentity(string xmlContent) =>
        VsExtensionOperations.ParseVsixManifestIdentity(xmlContent);

    internal static string? FindInstalledExtensionVersion(VsWhereHelper.VsInstanceInfo instance, string localAppDataDir, string extensionId) =>
        VsExtensionOperations.FindInstalledExtensionVersion(instance, localAppDataDir, extensionId);

    protected override async Task<VsExtensionProperties> GetCoreAsync(
        VsExtensionProperties desired, DscResourceContext context, CancellationToken cancellationToken) =>
        (await InspectAsync(desired, cancellationToken).ConfigureAwait(false)).State;

    private async Task<(VsExtensionProperties State, IReadOnlyList<VsWhereHelper.VsInstanceInfo> Instances)> InspectAsync(
        VsExtensionProperties desired, CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);
        IReadOnlyList<VsWhereHelper.VsInstanceInfo> instances = await ResolveInstancesAsync(desired, cancellationToken).ConfigureAwait(false);
        List<string> installed = [];
        string? version = null;
        foreach (VsWhereHelper.VsInstanceInfo instance in instances)
        {
            if (FindInstalledExtensionVersion(instance, vsEnvironment.GetDefaultLocalAppDataDir(), desired.ExtensionId) is { } found)
            {
                installed.Add(instance.InstanceId);
                version ??= found;
            }
        }

        return (desired with
        {
            Exist = instances.Count > 0 && installed.Count == instances.Count,
            InstalledVersion = version,
            InstalledInstances = installed,
        }, instances);
    }

    protected override async Task<DscResourceTestResult<VsExtensionProperties>> TestCoreAsync(
        VsExtensionProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        VsExtensionProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool compliant = (desired.Exist ?? true) ? actual.Exist == true : actual.InstalledInstances!.Count == 0;
        return new(actual, compliant, compliant ? [] : ["_exist"]);
    }

    protected override async Task<DscResourceSetResult<VsExtensionProperties>> SetCoreAsync(
        VsExtensionProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        (VsExtensionProperties state, IReadOnlyList<VsWhereHelper.VsInstanceInfo> targets) = await InspectAsync(desired, cancellationToken).ConfigureAwait(false);
        bool compliant = (desired.Exist ?? true) ? state.Exist == true : state.InstalledInstances!.Count == 0;
        DscResourceTestResult<VsExtensionProperties> test = new(state, compliant, compliant ? [] : ["_exist"]);
        if (test.InDesiredState)
        {
            return new(test.ActualState, test.ActualState, []);
        }

        bool exist = desired.Exist ?? true;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new(test.ActualState, test.ActualState with
            {
                Exist = exist && targets.Count > 0,
                InstalledVersion = exist ? test.ActualState.InstalledVersion : null,
                InstalledInstances = exist ? targets.Select(instance => instance.InstanceId).ToArray() : [],
            }, ["_exist"]);
        }

        IReadOnlyList<VsWhereHelper.VsInstanceInfo> instances = await ResolveInstancesAsync(desired, cancellationToken).ConfigureAwait(false);
        if (instances.Count == 0)
        {
            throw new InvalidOperationException("No matching Visual Studio installation was found via vswhere.exe.");
        }

        VsWhereHelper.VsInstanceInfo[] needed = instances.Where(instance =>
            (FindInstalledExtensionVersion(instance, vsEnvironment.GetDefaultLocalAppDataDir(), desired.ExtensionId) is not null) != exist).ToArray();
        if (exist)
        {
            await _extensions.InstallAsync(needed, desired.ExtensionId, desired.VsixPath, desired.MarketplaceName, context, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            foreach (VsWhereHelper.VsInstanceInfo instance in needed)
            {
                await _extensions.UninstallAsync(instance, desired.ExtensionId, context, cancellationToken).ConfigureAwait(false);
            }
        }

        VsExtensionProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        // Successful installer codes may precede manifest updates, especially when a reboot is required.
        after = after with
        {
            Exist = exist,
            InstalledInstances = exist ? instances.Select(instance => instance.InstanceId).ToArray() : [],
            InstalledVersion = exist ? after.InstalledVersion : null,
        };
        return new(test.ActualState, after, ["_exist"]);
    }

    protected override async Task DeleteCoreAsync(
        VsExtensionProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        VisualStudioHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);
        VsExtensionProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.InstalledInstances!.Count == 0 || context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return;
        }

        foreach (VsWhereHelper.VsInstanceInfo instance in await ResolveInstancesAsync(desired, cancellationToken).ConfigureAwait(false))
        {
            if (actual.InstalledInstances.Contains(instance.InstanceId, StringComparer.OrdinalIgnoreCase))
            {
                await _extensions.UninstallAsync(instance, desired.ExtensionId, context, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private Task<IReadOnlyList<VsWhereHelper.VsInstanceInfo>> ResolveInstancesAsync(VsExtensionProperties desired, CancellationToken cancellationToken) =>
        _discovery.FindInstancesAsync(desired.ProductId, desired.ChannelId, desired.AllInstances ?? false, cancellationToken);

    internal static void ValidateInput(VsExtensionProperties desired)
    {
        VsExtensionOperations.ValidateSingleLine(desired.ExtensionId, "extensionId");
        if (desired.ExtensionId.TrimStart().StartsWith('-') || desired.ExtensionId.TrimStart().StartsWith('/'))
        {
            throw new DscResourceInputException("Parameter 'extensionId' cannot start with '-' or '/'.");
        }

        if (desired.MarketplaceName is not null && desired.VsixPath is not null)
        {
            throw new DscResourceInputException("Parameters 'marketplaceName' and 'vsixPath' are mutually exclusive.");
        }

        foreach ((string? value, string name) in new[]
        {
            (desired.MarketplaceName, "marketplaceName"), (desired.VsixPath, "vsixPath"),
            (desired.ProductId, "productId"), (desired.ChannelId, "channelId"),
        })
        {
            if (value is not null)
            {
                VsExtensionOperations.ValidateSingleLine(value, name);
            }
        }
    }
}