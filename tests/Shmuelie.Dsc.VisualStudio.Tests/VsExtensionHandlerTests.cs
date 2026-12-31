using System.Net;
using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;
using Shmuelie.Dsc.Tools.VisualStudio;

namespace Shmuelie.Dsc.VisualStudio.Tests;

public sealed class VsExtensionHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-vsext-tests-" + Guid.NewGuid().ToString("N"));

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