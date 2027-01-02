using System.Net;
using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;
using Shmuelie.Dsc.Tools.VisualStudio;

namespace Shmuelie.Dsc.VisualStudio.Tests;

public sealed class VsExtensionHandlerTests : IDisposable
{
    private readonly string _root = Path.GetFullPath(".vs-extension-tests-" + Guid.NewGuid().ToString("N"));

    public VsExtensionHandlerTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void ParseVsixManifestIdentity_ExtractsIdAndVersion()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
              <Metadata>
                <Identity Id="Contoso.SampleExt.1234" Version="2.4.1" Language="en-US" Publisher="Contoso" />
              </Metadata>
            </PackageManifest>
            """;

        (string Id, string Version)? identity = VsExtensionHandler.ParseVsixManifestIdentity(xml);
        Assert.NotNull(identity);
        Assert.Equal("Contoso.SampleExt.1234", identity.Value.Id);
        Assert.Equal("2.4.1", identity.Value.Version);
    }

    [Fact]
    public async Task LocalVsixAndMarketplaceInstall_ManifestDetection_ExitCodes_Uninstall_AndWhatIf()
    {
        string vsInstall = Path.Combine(_root, "VS18");
        string localAppData = Path.Combine(_root, "LocalAppData");
        Directory.CreateDirectory(Path.Combine(vsInstall, "Common7", "IDE", "Extensions"));
        string userExtDir = Path.Combine(localAppData, "Microsoft", "VisualStudio", "18.0_abc12345", "Extensions", "myext");
        Directory.CreateDirectory(userExtDir);

        string localVsix = Path.Combine(_root, "sample.vsix");
        await File.WriteAllBytesAsync(localVsix, Encoding.UTF8.GetBytes("vsix-bytes"), TestContext.Current.CancellationToken);

        string encodedInstallPath = JsonEncodedText.Encode(vsInstall).ToString();
        string vsWhereJson =
            $$"""[{"instanceId":"abc12345","installationPath":"{{encodedInstallPath}}","installationVersion":"18.0.100.0","channelId":"VisualStudio.18.Release","isComplete":true,"isLaunchable":true,"isRebootRequired":false}]""";

        string galleryResponse = """
            {
              "results": [
                {
                  "extensions": [
                    {
                      "versions": [
                        {
                          "files": [
                            { "assetType": "Microsoft.VisualStudio.Ide.Payload", "source": "https://marketplace.example.test/ext.vsix" }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;

        StubHttpHandler httpHandler = new(new Dictionary<string, (HttpStatusCode, byte[])>
        {
            ["https://marketplace.visualstudio.com/_apis/public/gallery/extensionquery?api-version=7.2-preview.1"] = (HttpStatusCode.OK, Encoding.UTF8.GetBytes(galleryResponse)),
            ["https://marketplace.example.test/ext.vsix"] = (HttpStatusCode.OK, Encoding.UTF8.GetBytes("marketplace-vsix")),
        });
        using HttpClient httpClient = new(httpHandler);

        FakeProcessRunner runner = new FakeProcessRunner()
            // 1. WhatIf local vsix (vswhere)
            .EnqueueResult(0, vsWhereJson)
            // 2. Actual local vsix install (vswhere for Test, vswhere for Set, VSIXInstaller exit 3010 restart required, vswhere for post-Get)
            .EnqueueResult(0, vsWhereJson)
            .EnqueueResult(0, vsWhereJson)
            .EnqueueResult(3010, "")
            .EnqueueResult(0, vsWhereJson)
            // 3. Marketplace install (vswhere for Test, vswhere for Set, VSIXInstaller exit 1001 already installed, vswhere for post-Get)
            .EnqueueResult(0, vsWhereJson)
            .EnqueueResult(0, vsWhereJson)
            .EnqueueResult(1001, "")
            .EnqueueResult(0, vsWhereJson)
            // 4. Uninstall via delete (vswhere for Get, vswhere for Delete, VSIXInstaller /uninstall)
            .EnqueueResult(0, vsWhereJson)
            .EnqueueResult(0, vsWhereJson)
            .EnqueueResult(0, "");

        DscResourceHost host = VisualStudioHostFactory.Create(
            platform: new FakeVisualStudioPlatform(true),
            processRunner: runner,
            vsEnvironment: new FakeVsEnvironment(@"C:\vswhere.exe", devenvRunning: false, localAppDataDir: localAppData),
            httpClient: httpClient);

        // 1. WhatIf does not invoke VSIXInstaller
        string localPayload = JsonSerializer.Serialize(
            new VsExtensionProperties { ExtensionId = "Contoso.LocalExt", VsixPath = localVsix, ChannelId = "18" },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["vs-extension", "set", "--what-if"], new StringReader(localPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Single(runner.Invocations);

        // 2. Actual local VSIX install handles exit code 3010 cleanly
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["vs-extension", "set"], new StringReader(localPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Executable.EndsWith("VSIXInstaller.exe", StringComparison.OrdinalIgnoreCase) && inv.Arguments.Contains("/instanceIds:abc12345"));

        // 3. Marketplace install resolves payload URL and handles exit code 1001
        string marketPayload = JsonSerializer.Serialize(
            new VsExtensionProperties { ExtensionId = "Contoso.MarketExt", MarketplaceName = "Contoso.MarketExt", ProductId = "Microsoft.VisualStudio.Product.Enterprise", ChannelId = "18" },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["vs-extension", "set"], new StringReader(marketPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("https://marketplace.example.test/ext.vsix", httpHandler.RequestedUrls);

        // 4. Write extension.vsixmanifest on disk and verify Delete calls /uninstall:<extensionId>
        await File.WriteAllTextAsync(
            Path.Combine(userExtDir, "extension.vsixmanifest"),
            """<PackageManifest><Metadata><Identity Id="Contoso.LocalExt" Version="1.0.0" /></Metadata></PackageManifest>""",
            TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["vs-extension", "delete"], new StringReader(localPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.Contains("/uninstall:Contoso.LocalExt"));

        // 5. Mutual exclusivity validation
        string badPayload = JsonSerializer.Serialize(
            new VsExtensionProperties { ExtensionId = "Contoso.Bad", MarketplaceName = "Contoso.Bad", VsixPath = localVsix },
            ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionProperties);
        Assert.Equal(DscHostExitCodes.InvalidInput, await host.RunAsync(["vs-extension", "get"], new StringReader(badPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        // 6. Model round-trip
        VsExtensionResource model = new() { Name = "vse", Properties = new VsExtensionProperties { ExtensionId = "Contoso.Ext", ChannelId = "18", Exist = true, InstalledVersion = "1.0.0" } };
        Assert.Equal(model, JsonSerializer.Deserialize(JsonSerializer.Serialize(model, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionResource), ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionResource));
    }

    [Fact]
    public async Task MultiInstance_PartialInstallation_IsNeitherFullyPresentNorAbsent()
    {
        ExtensionTestEnvironment fixture = new(_root);
        fixture.Install("release", "Contoso.Ext", perUser: false);
        fixture.Install("canary-suffix", "Contoso.Ext", perUser: true);
        fixture.Install("prefixcanary", "Contoso.Ext", perUser: true);
        FakeProcessRunner runner = fixture.DiscoveryRunner(3);
        VsExtensionHandler handler = fixture.ExtensionHandler(runner);
        VsExtensionProperties desired = new() { ExtensionId = "Contoso.Ext", ChannelId = "18", AllInstances = true };

        DscGetResponse get = await handler.GetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.False(get.ActualState.GetProperty("_exist").GetBoolean());
        Assert.Equal(["release"], ExtensionTestEnvironment.Strings(get.ActualState, "installedInstances"));
        Assert.Equal("1.2.3", get.ActualState.GetProperty("installedVersion").GetString());
        Assert.False((await handler.TestAsync(Input(desired), Context(), TestContext.Current.CancellationToken)).InDesiredState);
        Assert.False((await handler.TestAsync(Input(desired with { Exist = false }), Context(), TestContext.Current.CancellationToken)).InDesiredState);
    }

    [Fact]
    public async Task SingleInstanceDefault_SelectsBestInstance_AndDetectsPerUserExtension()
    {
        ExtensionTestEnvironment fixture = new(_root);
        fixture.Install("canary", "Contoso.Ext", perUser: true);
        VsExtensionHandler handler = fixture.ExtensionHandler(fixture.DiscoveryRunner(2));
        VsExtensionProperties desired = new() { ExtensionId = "Contoso.Ext", ChannelId = "18" };
        DscGetResponse get = await handler.GetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.True(get.ActualState.GetProperty("_exist").GetBoolean());
        Assert.Equal(["canary"], ExtensionTestEnvironment.Strings(get.ActualState, "installedInstances"));
        Assert.True((await handler.TestAsync(Input(desired), Context(), TestContext.Current.CancellationToken)).InDesiredState);
    }

    [Fact]
    public async Task MultiInstanceSet_DownloadsOnce_AndInstallsOnlyMissingInstances()
    {
        ExtensionTestEnvironment fixture = new(_root, includeThird: true);
        fixture.Install("release", "Contoso.Ext", perUser: false);
        using HttpClient http = new(fixture.Http);
        FakeProcessRunner runner = fixture.DiscoveryRunner(2)
            .EnqueueHandler((_, arguments, _) =>
            {
                Assert.True(File.Exists(arguments[^1]));
                return new(1001, "", "", true);
            })
            .EnqueueResult(3010)
            .EnqueueResult(0, fixture.InstanceJson);
        VsExtensionProperties desired = new() { ExtensionId = "Contoso.Ext", ChannelId = "18", AllInstances = true, VsixPath = ExtensionTestEnvironment.DownloadUrl };
        DscSetResponse result = await fixture.ExtensionHandler(runner, http).SetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.True(result.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal(3, result.AfterState.GetProperty("installedInstances").GetArrayLength());
        var installers = runner.Invocations.Where(invocation => invocation.Executable.EndsWith("VSIXInstaller.exe", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, installers.Length);
        Assert.DoesNotContain(installers, invocation => invocation.Arguments.Contains("/instanceIds:release"));
        Assert.All(installers, invocation =>
        {
            Assert.Contains("/quiet", invocation.Arguments);
            Assert.Contains("/norepair", invocation.Arguments);
            Assert.False(File.Exists(invocation.Arguments[^1]));
        });
        Assert.Single(fixture.Http.Requests);
        Assert.Equal(installers[0].Arguments[^1], installers[1].Arguments[^1]);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1002, false)]
    [InlineData(3010, false)]
    [InlineData(1002, true)]
    public async Task MultiInstanceRemoval_OnlyUninstallsPresentInstances_AcceptsSuccessCodes(int exitCode, bool delete)
    {
        ExtensionTestEnvironment fixture = new(_root);
        fixture.Install("release", "Contoso.Ext", perUser: false);
        FakeProcessRunner runner = fixture.DiscoveryRunner(2).EnqueueResult(exitCode);
        VsExtensionHandler handler = fixture.ExtensionHandler(runner);
        VsExtensionProperties desired = new() { ExtensionId = "Contoso.Ext", ChannelId = "18", AllInstances = true, Exist = false };
        if (delete)
        {
            await handler.DeleteAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        }
        else
        {
            runner.EnqueueResult(0, fixture.InstanceJson);
            DscSetResponse result = await handler.SetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
            Assert.False(result.AfterState.GetProperty("_exist").GetBoolean());
            Assert.Empty(ExtensionTestEnvironment.Strings(result.AfterState, "installedInstances"));
        }

        var invocation = Assert.Single(runner.Invocations, invocation => invocation.Executable.EndsWith("VSIXInstaller.exe", StringComparison.Ordinal));
        Assert.Contains("/instanceIds:release", invocation.Arguments);
        Assert.Contains("/uninstall:Contoso.Ext", invocation.Arguments);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WhatIf_PreviewsInstallAndRemoval_WithoutInstallerOrHttp(bool exist)
    {
        ExtensionTestEnvironment fixture = new(_root);
        if (!exist)
        {
            fixture.Install("release", "Contoso.Ext", perUser: false);
        }

        FakeProcessRunner runner = fixture.DiscoveryRunner(1);
        using HttpClient http = new(fixture.Http);
        VsExtensionProperties desired = new() { ExtensionId = "Contoso.Ext", AllInstances = true, Exist = exist, VsixPath = ExtensionTestEnvironment.DownloadUrl };
        DscSetResponse result = await fixture.ExtensionHandler(runner, http).SetAsync(Input(desired), Context(DscExecutionKind.WhatIf), TestContext.Current.CancellationToken);
        Assert.Equal(exist, result.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Single(runner.Invocations);
        Assert.Empty(fixture.Http.Requests);
    }

    [Fact]
    public async Task NoMatchingInstance_ReportsAbsent_AndCannotInstall()
    {
        ExtensionTestEnvironment fixture = new(_root);
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, "[]").EnqueueResult(0, "[]").EnqueueResult(0, "[]").EnqueueResult(0, "[]");
        VsExtensionHandler handler = fixture.ExtensionHandler(runner);
        VsExtensionProperties desired = new() { ExtensionId = "Contoso.Ext", AllInstances = true };
        Assert.False((await handler.TestAsync(Input(desired), Context(), TestContext.Current.CancellationToken)).InDesiredState);
        Assert.True((await handler.TestAsync(Input(desired with { Exist = false }), Context(), TestContext.Current.CancellationToken)).InDesiredState);
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.SetAsync(Input(desired), Context(), TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("-extension")]
    [InlineData("/extension")]
    [InlineData("extension\nid")]
    public async Task InvalidExtensionId_IsRejectedBeforeDiscovery(string id)
    {
        FakeProcessRunner runner = new();
        VsExtensionHandler handler = new(new FakeVisualStudioPlatform(true), runner, new FakeVsEnvironment("vswhere", false, _root));
        await Assert.ThrowsAsync<DscResourceInputException>(() => handler.GetAsync(Input(new() { ExtensionId = id }), Context(), TestContext.Current.CancellationToken));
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
        DscResourceHost host = VisualStudioHostFactory.Create(new FakeVisualStudioPlatform(false), runner, new FakeVsEnvironment("vswhere", false, _root));
        int exit = await host.RunAsync(["vs-extension", operation], new StringReader("""{"extensionId":"Contoso.Ext"}"""), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Unsupported, exit);
        Assert.Empty(runner.Invocations);
    }

    [Fact]
    public void PropertiesEquality_UsesStructuralInstalledInstances_AndIncludesAllInstances()
    {
        VsExtensionProperties left = new() { ExtensionId = "Contoso.Ext", AllInstances = true, InstalledInstances = ["release", "canary"] };
        VsExtensionProperties right = left with { InstalledInstances = new List<string> { "release", "canary" } };
        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.NotEqual(left, right with { AllInstances = false });
        Assert.NotEqual(left, right with { InstalledInstances = ["canary", "release"] });
    }

    [Fact]
    public async Task AllInstancesFullyInstalled_GetAndTestAreCompliant_AndSetIsNoOp()
    {
        ExtensionTestEnvironment fixture = new(_root);
        fixture.Install("release", "A", perUser: true);
        fixture.Install("canary", "A", perUser: false);
        FakeProcessRunner runner = fixture.DiscoveryRunner(3);
        VsExtensionHandler handler = fixture.ExtensionHandler(runner);
        VsExtensionProperties desired = new() { ExtensionId = "A", AllInstances = true, ChannelId = "18" };
        DscGetResponse get = await handler.GetAsync(Input(desired), Context(), TestContext.Current.CancellationToken);
        Assert.True(get.ActualState.GetProperty("_exist").GetBoolean());
        Assert.Equal(["canary", "release"], ExtensionTestEnvironment.Strings(get.ActualState, "installedInstances"));
        Assert.True((await handler.TestAsync(Input(desired), Context(), TestContext.Current.CancellationToken)).InDesiredState);
        Assert.Empty((await handler.SetAsync(Input(desired), Context(), TestContext.Current.CancellationToken)).ChangedProperties!);
        Assert.Equal(3, runner.Invocations.Count);
    }

    [Theory]
    [InlineData(true, 1002)]
    [InlineData(false, 1001)]
    [InlineData(true, 42)]
    public async Task WrongOperationSuccessCodeAndInstallerErrors_AreNotCompliant(bool install, int exitCode)
    {
        ExtensionTestEnvironment fixture = new(_root);
        if (!install)
        {
            fixture.Install("canary", "A", perUser: true);
        }

        FakeProcessRunner runner = fixture.DiscoveryRunner(2).EnqueueResult(exitCode, "failure");
        using HttpClient http = new(fixture.Http);
        VsExtensionProperties desired = new() { ExtensionId = "A", Exist = install, VsixPath = ExtensionTestEnvironment.DownloadUrl };
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.ExtensionHandler(runner, http).SetAsync(Input(desired), Context(), TestContext.Current.CancellationToken));
        if (install)
        {
            Assert.False(File.Exists(runner.Invocations[^1].Arguments[^1]));
        }
    }

    private static JsonElement Input(VsExtensionProperties desired) =>
        JsonSerializer.SerializeToElement(desired, ShmuelieVisualStudioResourcesJsonSerializerContext.Default.VsExtensionProperties);

    private static DscResourceContext Context(DscExecutionKind kind = DscExecutionKind.Actual) =>
        new(VsExtensionResource.ResourceType, kind, static (_, _, _) => Task.CompletedTask, static (_, _, _) => Task.CompletedTask);

    private sealed class StubHttpHandler(Dictionary<string, (HttpStatusCode Status, byte[] Body)> responses) : HttpMessageHandler
    {
        public List<string> RequestedUrls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.ToString();
            RequestedUrls.Add(url);
            if (responses.TryGetValue(url, out (HttpStatusCode Status, byte[] Body) entry))
            {
                return Task.FromResult(new HttpResponseMessage(entry.Status)
                {
                    Content = new ByteArrayContent(entry.Body),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}