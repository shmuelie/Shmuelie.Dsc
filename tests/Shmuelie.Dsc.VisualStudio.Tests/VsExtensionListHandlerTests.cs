using System.Net;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;
using Shmuelie.Dsc.Tools.VisualStudio;

namespace Shmuelie.Dsc.VisualStudio.Tests;

public sealed class VsExtensionListHandlerTests : IDisposable
{
    private readonly string _root = Path.GetFullPath(".vs-extension-list-tests-" + Guid.NewGuid().ToString("N"));

    public VsExtensionListHandlerTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void ManifestParsing_MergesCaseInsensitiveIds_ExtractsMarketplaceItem_AndPrefersDownloadUrl()
    {
        string manifest = WriteManifest("""
            {"extensions":[
              {"vsixId":"Contoso.First","moreInfoUrl":"https://marketplace.visualstudio.com/items?other=x&itemName=Contoso%2EFirst"},
              {"vsixId":"Contoso.Second","moreInfoUrl":"not used","downloadUrl":"https://example.test/second.vsix"},
              {"vsixId":"Contoso.Duplicate","downloadUrl":"https://example.test/original.vsix"}]}
            """);
        IReadOnlyList<VsExtensionListEntry> entries = VsExtensionListHandler.LoadEntries(new()
        {
            VsextPath = manifest,
            Extensions = [new() { VsixId = "contoso.duplicate", VsixPath = "override.vsix" }],
        });
        Assert.Equal(3, entries.Count);
        Assert.Equal("Contoso.First", entries[0].MarketplaceName);
        Assert.Null(entries[0].VsixPath);
        Assert.Equal("https://example.test/second.vsix", entries[1].VsixPath);
        Assert.Null(entries[1].MarketplaceName);
        Assert.Equal("override.vsix", entries[2].VsixPath);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"extensions":[]}""")]
    [InlineData("""{"extensions":[null]}""")]
    [InlineData("""{"extensions":[{}]}""")]
    [InlineData("""{"extensions":[{"vsixId":""}]}""")]
    [InlineData("""{"extensions":[{"vsixId":"A","moreInfoUrl":"not a URL"}]}""")]
    public void InvalidManifest_IsClearlyRejected(string json)
    {
        DscResourceInputException error = Assert.Throws<DscResourceInputException>(() =>
            VsExtensionListHandler.LoadEntries(new() { VsextPath = WriteManifest(json) }));
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public void MissingManifestAndEmptyInlineLists_AreRejected()
    {
        Assert.Contains("Cannot read .vsext", Assert.Throws<DscResourceInputException>(() =>
            VsExtensionListHandler.LoadEntries(new() { VsextPath = Path.Combine(_root, "missing.vsext") })).Message);
        Assert.Throws<DscResourceInputException>(() => VsExtensionListHandler.LoadEntries(new()));
        Assert.Throws<DscResourceInputException>(() => VsExtensionListHandler.LoadEntries(new() { Extensions = [] }));
    }

    [Theory]
    [InlineData(true, "18", 2)]
    [InlineData(false, "18", 1)]
    [InlineData(true, "visualstudio.18.release", 1)]
    [InlineData(true, null, 2)]
    public async Task GetAndTest_SelectSingleOrAllMatchingInstances_AndDiscoverUserAndMachineExtensions(bool all, string? channel, int targets)
    {
        ExtensionTestEnvironment fixture = new(_root);
        fixture.Install("release", "A", perUser: false);
        fixture.Install("canary", "A", perUser: true);
        VsExtensionListProperties desired = new()
        {
            Extensions = [new() { VsixId = "A" }, new() { VsixId = "B" }],
            AllInstances = all,
            ChannelId = channel,
            ProductId = "Microsoft.VisualStudio.Product.Enterprise",
        };
        FakeProcessRunner runner = fixture.DiscoveryRunner(2);
        VsExtensionListHandler handler = fixture.ListHandler(runner);
        DscGetResponse get = await handler.GetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.Equal(targets, get.ActualState.GetProperty("targetInstanceIds").GetArrayLength());
        Assert.Equal(targets, get.ActualState.GetProperty("installedCount").GetInt32());
        Assert.Equal(["B"], ExtensionTestEnvironment.Strings(get.ActualState, "missingExtensions"));
        DscTestResponse test = await handler.TestAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.False(test.InDesiredState);
        Assert.Equal(["missingExtensions"], test.DifferingProperties);
        Assert.Contains("Microsoft.VisualStudio.Product.Enterprise", runner.Invocations[0].Arguments);
    }

    [Fact]
    public async Task SetPartialInstallation_ConvergesOnlyMissingPairs_DownloadsOnce_AndThenIsIdempotent()
    {
        ExtensionTestEnvironment fixture = new(_root);
        fixture.Install("release", "A", perUser: true);
        fixture.Install("release", "B", perUser: false);
        fixture.Install("canary", "B", perUser: true);
        string local = Path.Combine(_root, "a.vsix");
        File.WriteAllText(local, "vsix");
        VsExtensionListProperties desired = new()
        {
            Extensions = [new() { VsixId = "A", VsixPath = local }, new() { VsixId = "B" }, new() { VsixId = "C", VsixPath = ExtensionTestEnvironment.DownloadUrl }],
            ChannelId = "18",
        };
        FakeProcessRunner runner = fixture.DiscoveryRunner(1);
        runner.EnqueueHandler((_, args, _) => Installed("A", args))
            .EnqueueHandler((_, args, _) => Installed("C", args))
            .EnqueueHandler((_, args, _) => Installed("C", args))
            .EnqueueResult(0, fixture.InstanceJson)
            .EnqueueResult(0, fixture.InstanceJson);
        using HttpClient http = new(fixture.Http);
        VsExtensionListHandler handler = fixture.ListHandler(runner, http);
        DscSetResponse set = await handler.SetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.Equal(3, set.BeforeState.GetProperty("installedCount").GetInt32());
        Assert.Equal(["A", "C"], ExtensionTestEnvironment.Strings(set.BeforeState, "missingExtensions"));
        Assert.Equal(6, set.AfterState.GetProperty("installedCount").GetInt32());
        Assert.Empty(ExtensionTestEnvironment.Strings(set.AfterState, "missingExtensions"));
        Assert.Single(fixture.Http.Requests);
        var installs = runner.Invocations.Where(inv => inv.Executable.EndsWith("VSIXInstaller.exe", StringComparison.Ordinal)).ToArray();
        Assert.Equal(3, installs.Length);
        Assert.Contains("/instanceIds:canary", installs[0].Arguments);
        Assert.Equal(local, installs[0].Arguments[^1]);
        Assert.Equal(installs[1].Arguments[^1], installs[2].Arguments[^1]);
        Assert.False(File.Exists(installs[1].Arguments[^1]));
        Assert.True((await handler.TestAsync(Input(desired), Context(), TestContext.Current.CancellationToken)).InDesiredState);
        DscSetResponse noOp = await handler.SetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.Empty(noOp.ChangedProperties!);
        Assert.Equal(3, runner.Invocations.Count(inv => inv.Executable.EndsWith("VSIXInstaller.exe", StringComparison.Ordinal)));

        DscToolProcessResult Installed(string extensionId, IReadOnlyList<string> args)
        {
            Assert.True(File.Exists(args[^1]));
            fixture.Install(args.Single(arg => arg.StartsWith("/instanceIds:", StringComparison.Ordinal))["/instanceIds:".Length..], extensionId, perUser: true);
            return new(0, "", "", true);
        }
    }

    [Fact]
    public async Task ManifestMarketplaceInstall_QueriesExtractedItemName()
    {
        ExtensionTestEnvironment fixture = new(_root);
        string manifest = WriteManifest("""{"extensions":[{"vsixId":"Manifest.Identity","moreInfoUrl":"https://marketplace.visualstudio.com/items?itemName=Publisher.MarketName"}]}""");
        FakeProcessRunner runner = fixture.DiscoveryRunner(1).EnqueueResult(1001);
        using HttpClient http = new(fixture.Http);
        DscSetResponse set = await fixture.ListHandler(runner, http).SetAsync(
            Input(new() { VsextPath = manifest, AllInstances = false }), Context(), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal(2, fixture.Http.Requests.Count);
        Assert.Contains("Publisher.MarketName", fixture.Http.Bodies[0]);
        Assert.Contains("/instanceIds:canary", runner.Invocations[^1].Arguments);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    [InlineData(3010)]
    public async Task InstallSuccessCodes_ReportConvergedState(int exitCode)
    {
        ExtensionTestEnvironment fixture = new(_root);
        FakeProcessRunner runner = fixture.DiscoveryRunner(1).EnqueueResult(exitCode);
        using HttpClient http = new(fixture.Http);
        DscSetResponse set = await fixture.ListHandler(runner, http).SetAsync(
            Input(new() { Extensions = [new() { VsixId = "A", VsixPath = ExtensionTestEnvironment.DownloadUrl }], AllInstances = false }),
            Context(), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal(1, set.AfterState.GetProperty("installedCount").GetInt32());
        Assert.Empty(ExtensionTestEnvironment.Strings(set.AfterState, "missingExtensions"));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1002, false)]
    [InlineData(3010, false)]
    [InlineData(1002, true)]
    public async Task RemovalAndDelete_OnlyUninstallPresentPairs_AndAcceptSuccessCodes(int exitCode, bool delete)
    {
        ExtensionTestEnvironment fixture = new(_root);
        fixture.Install("release", "A", perUser: true);
        VsExtensionListProperties desired = new() { Extensions = [new() { VsixId = "A" }, new() { VsixId = "B" }], Exist = false };
        FakeProcessRunner runner = fixture.DiscoveryRunner(2).EnqueueResult(exitCode);
        VsExtensionListHandler handler = fixture.ListHandler(runner);
        DscTestResponse test = await handler.TestAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.False(test.InDesiredState);
        Assert.Equal(["A"], ExtensionTestEnvironment.Strings(test.ActualState, "missingExtensions"));
        if (delete)
        {
            await handler.DeleteAsync(Input(desired with { Exist = null }), Context(), TestContext.Current.CancellationToken);
        }
        else
        {
            DscSetResponse set = await handler.SetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
            Assert.Equal(0, set.AfterState.GetProperty("installedCount").GetInt32());
            Assert.False(set.AfterState.GetProperty("_exist").GetBoolean());
            Assert.Empty(ExtensionTestEnvironment.Strings(set.AfterState, "missingExtensions"));
        }

        Assert.Equal(["/quiet", "/norepair", "/instanceIds:release", "/uninstall:A"], runner.Invocations[^1].Arguments);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WhatIf_InstallAndRemoval_PreviewWithoutHttpInstallerOrFileWrites(bool exist)
    {
        ExtensionTestEnvironment fixture = new(_root);
        if (!exist)
        {
            fixture.Install("release", "A", perUser: true);
        }

        FakeProcessRunner runner = fixture.DiscoveryRunner(1);
        using HttpClient http = new(fixture.Http);
        VsExtensionListProperties desired = new() { Extensions = [new() { VsixId = "A", VsixPath = ExtensionTestEnvironment.DownloadUrl }], Exist = exist };
        DscSetResponse set = await fixture.ListHandler(runner, http).SetAsync(Input(desired), Context(DscExecutionKind.WhatIf), TestContext.Current.CancellationToken);
        Assert.Equal(exist ? 2 : 0, set.AfterState.GetProperty("installedCount").GetInt32());
        Assert.Empty(ExtensionTestEnvironment.Strings(set.AfterState, "missingExtensions"));
        Assert.Single(runner.Invocations);
        Assert.Empty(fixture.Http.Requests);
    }

    [Fact]
    public async Task MissingTargets_AreNotVacuouslyCompliantForInstall_ButRemovalIsCompliant()
    {
        ExtensionTestEnvironment fixture = new(_root);
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]").EnqueueResult(0, "[]").EnqueueResult(0, "[]");
        VsExtensionListHandler handler = fixture.ListHandler(runner);
        VsExtensionListProperties desired = new() { Extensions = [new() { VsixId = "A" }] };
        DscTestResponse install = await handler.TestAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.False(install.InDesiredState);
        Assert.Equal(["A"], ExtensionTestEnvironment.Strings(install.ActualState, "missingExtensions"));
        Assert.True((await handler.TestAsync(Input(desired with { Exist = false }), Context(), TestContext.Current.CancellationToken)).InDesiredState);
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.SetAsync(Input(desired), Context(), TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-option")]
    [InlineData("/option")]
    [InlineData("bad\nid")]
    public async Task InvalidEntries_AreRejectedBeforeDiscovery(string id)
    {
        ExtensionTestEnvironment fixture = new(_root);
        FakeProcessRunner runner = new();
        await Assert.ThrowsAsync<DscResourceInputException>(() => fixture.ListHandler(runner).GetAsync(
            Input(new() { Extensions = [new() { VsixId = id }] }), Context(), TestContext.Current.CancellationToken));
        Assert.Empty(runner.Invocations);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("test")]
    [InlineData("set")]
    [InlineData("delete")]
    public async Task NonWindows_AllOperationsAreUnsupported(string operation)
    {
        FakeProcessRunner runner = new();
        DscResourceHost host = VisualStudioHostFactory.Create(new FakeVisualStudioPlatform(false), runner);
        int exit = await host.RunAsync(["vs-extension-list", operation], new StringReader("""{"extensions":[{"vsixId":"A"}]}"""),
            new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Unsupported, exit);
        Assert.Empty(runner.Invocations);
    }

    [Fact]
    public void Models_RoundTripWithStructuralEquality_AndAllFieldsAffectEquality()
    {
        VsExtensionListProperties properties = new()
        {
            VsextPath = "team.vsext",
            Extensions = [new() { VsixId = "A", MarketplaceName = "Publisher.Name", VsixPath = "a.vsix" }],
            ProductId = "Product",
            ChannelId = "18",
            AllInstances = true,
            Exist = true,
            TargetInstanceIds = ["release", "canary"],
            MissingExtensions = ["A"],
            InstalledCount = 1,
        };
        VsExtensionListResource resource = new() { Name = "Extensions", Properties = properties };
        VsExtensionListResource? roundTrip = JsonSerializer.Deserialize(
            JsonSerializer.Serialize(resource, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListResource),
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListResource);
        Assert.Equal(resource, roundTrip);
        Assert.Equal(properties.GetHashCode(), roundTrip!.Properties!.GetHashCode());
        Assert.NotEqual(properties, properties with { Extensions = [properties.Extensions[0] with { VsixId = "B" }] });
        Assert.NotEqual(properties, properties with { Extensions = [properties.Extensions[0] with { MarketplaceName = "Other" }] });
        Assert.NotEqual(properties, properties with { Extensions = [properties.Extensions[0] with { VsixPath = "other.vsix" }] });
        Assert.NotEqual(properties, properties with { TargetInstanceIds = ["canary", "release"] });
        Assert.NotEqual(properties, properties with { MissingExtensions = [] });
        Assert.NotEqual(properties, properties with { InstalledCount = 2 });
        Assert.NotEqual(properties, properties with { AllInstances = false });
        Assert.NotEqual(properties with { Extensions = null }, properties with { Extensions = [] });
    }

    [Fact]
    public void InlineDuplicates_AreCaseInsensitive_AndLastEntryWins()
    {
        IReadOnlyList<VsExtensionListEntry> entries = VsExtensionListHandler.LoadEntries(new()
        {
            Extensions = [new() { VsixId = "A", MarketplaceName = "Publisher.Name" }, new() { VsixId = "a", VsixPath = "local.vsix" }],
        });
        VsExtensionListEntry entry = Assert.Single(entries);
        Assert.Equal("local.vsix", entry.VsixPath);
        Assert.Null(entry.MarketplaceName);
    }

    [Fact]
    public async Task LocalVsixMissing_IsInputError_AndDoesNotInvokeInstaller()
    {
        ExtensionTestEnvironment fixture = new(_root);
        FakeProcessRunner runner = fixture.DiscoveryRunner(1);
        await Assert.ThrowsAsync<DscResourceInputException>(() => fixture.ListHandler(runner).SetAsync(
            Input(new() { Extensions = [new() { VsixId = "A", VsixPath = Path.Combine(_root, "missing.vsix") }] }),
            Context(), TestContext.Current.CancellationToken));
        Assert.Single(runner.Invocations);
    }

    [Theory]
    [InlineData(1002, true)]
    [InlineData(1001, false)]
    [InlineData(42, true)]
    public async Task InstallerFailures_AreNotCompliant_AndDownloadedFilesAreCleaned(int exitCode, bool install)
    {
        ExtensionTestEnvironment fixture = new(_root);
        if (!install)
        {
            fixture.Install("canary", "A", perUser: true);
        }

        FakeProcessRunner runner = fixture.DiscoveryRunner(1).EnqueueResult(exitCode);
        using HttpClient http = new(fixture.Http);
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.ListHandler(runner, http).SetAsync(
            Input(new() { Extensions = [new() { VsixId = "A", VsixPath = ExtensionTestEnvironment.DownloadUrl }], AllInstances = false, Exist = install }),
            Context(), TestContext.Current.CancellationToken));
        if (install)
        {
            Assert.False(File.Exists(runner.Invocations[^1].Arguments[^1]));
        }
    }

    [Fact]
    public async Task WhatIfDelete_DoesNotUninstallPresentPairs()
    {
        ExtensionTestEnvironment fixture = new(_root);
        fixture.Install("release", "A", perUser: true);
        FakeProcessRunner runner = fixture.DiscoveryRunner(1);
        await fixture.ListHandler(runner).DeleteAsync(
            Input(new() { Extensions = [new() { VsixId = "A" }] }), Context(DscExecutionKind.WhatIf), TestContext.Current.CancellationToken);
        Assert.Single(runner.Invocations);
    }

    private string WriteManifest(string json)
    {
        string path = Path.Combine(_root, "extensions.vsext");
        File.WriteAllText(path, json);
        return path;
    }

    private static JsonElement Input(VsExtensionListProperties desired) =>
        JsonSerializer.SerializeToElement(desired, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionListProperties);

    private static DscResourceContext Context(DscExecutionKind kind = DscExecutionKind.Actual) =>
        new(VsExtensionListResource.ResourceType, kind, static (_, _, _) => Task.CompletedTask, static (_, _, _) => Task.CompletedTask);
}

internal sealed class ExtensionTestEnvironment(string root, bool includeThird = false)
{
    internal const string DownloadUrl = "https://example.test/extension.vsix";
    internal ExtensionHttpHandler Http { get; } = new();

    internal string InstanceJson => "[" + Instance("release", "18.0.100.0", "VisualStudio.18.Release") + ","
        + Instance("canary", "18.1.100.0", "VisualStudio.18.Canary")
        + (includeThird ? "," + Instance("insiders", "18.2.100.0", "VisualStudio.18.Insiders") : "") + "]";

    internal FakeProcessRunner DiscoveryRunner(int calls)
    {
        FakeProcessRunner runner = new();
        for (int i = 0; i < calls; i++)
        {
            runner.EnqueueResult(0, InstanceJson);
        }

        return runner;
    }

    internal VsExtensionHandler ExtensionHandler(FakeProcessRunner runner, HttpClient? client = null) =>
        new(new FakeVisualStudioPlatform(true), runner, new FakeVsEnvironment("vswhere", false, root), client);

    internal VsExtensionListHandler ListHandler(FakeProcessRunner runner, HttpClient? client = null) =>
        new(new FakeVisualStudioPlatform(true), runner, new FakeVsEnvironment("vswhere", false, root), client);

    internal void Install(string instanceId, string extensionId, bool perUser)
    {
        string directory = perUser
            ? Path.Combine(root, "Microsoft", "VisualStudio", "18.0_" + instanceId, "Extensions", extensionId)
            : Path.Combine(root, instanceId, "Common7", "IDE", "Extensions", extensionId);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "extension.vsixmanifest"),
            $"""<PackageManifest><Metadata><Identity Id="{extensionId}" Version="1.2.3"/></Metadata></PackageManifest>""");
    }

    internal static string[] Strings(JsonElement state, string name) =>
        state.GetProperty(name).EnumerateArray().Select(element => element.GetString()!).ToArray();

    private string Instance(string id, string version, string channel) => $$"""
        {"instanceId":"{{id}}","installationPath":"{{JsonEncodedText.Encode(Path.Combine(root, id))}}",
        "installationVersion":"{{version}}","channelId":"{{channel}}","isComplete":true,"isLaunchable":true}
        """;
}

internal sealed class ExtensionHttpHandler : HttpMessageHandler
{
    internal List<string> Requests { get; } = [];
    internal List<string> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!.ToString());
        Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
        return new(HttpStatusCode.OK)
        {
            Content = new StringContent(request.Method == HttpMethod.Post
                ? """{"results":[{"extensions":[{"versions":[{"files":[{"assetType":"Microsoft.VisualStudio.Ide.Payload","source":"https://example.test/extension.vsix"}]}]}]}]}"""
                : "vsix"),
        };
    }
}