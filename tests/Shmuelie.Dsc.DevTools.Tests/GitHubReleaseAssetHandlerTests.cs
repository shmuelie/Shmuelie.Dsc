using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class GitHubReleaseAssetHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-ghrel-tests-" + Guid.NewGuid().ToString("N"));

    public GitHubReleaseAssetHandlerTests()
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
    public void AssetMatchingAndChecksumParsing_HandleExactGlobRegexAndSha256Sums()
    {
        Assert.True(GitHubReleaseAssetHandler.MatchesAssetName("tool-1.2.3.zip", "tool-*.zip"));
        Assert.True(GitHubReleaseAssetHandler.MatchesAssetName("tool-1.2.3.zip", "tool-1.2.3.zip"));
        Assert.True(GitHubReleaseAssetHandler.MatchesAssetName("tool-v1.2.3.tar.gz", "regex:^tool-v[0-9.]+\\.tar\\.gz$"));
        Assert.False(GitHubReleaseAssetHandler.MatchesAssetName("other.zip", "tool-*.zip"));

        string sums = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  *tool-1.2.3.zip\n";
        Assert.Equal(
            "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            GitHubReleaseAssetHandler.TryExtractExpectedSha256(sums, "tool-1.2.3.zip"));
    }

    [Fact]
    public async Task RawBinaryDownload_VerifiesChecksumAsset_IsIdempotent_AndSupportsWhatIf()
    {
        byte[] binaryBytes = Encoding.UTF8.GetBytes("fake-binary-payload-v1.4.1");
        string expectedHash = Convert.ToHexStringLower(SHA256.HashData(binaryBytes));
        string checksumText = $"{expectedHash}  mytool-win.exe\n";
        string releaseJson = """
            {
              "tag_name": "v1.4.1",
              "assets": [
                { "name": "mytool-win.exe", "browser_download_url": "https://downloads.example.test/mytool-win.exe" },
                { "name": "SHA256SUMS.txt", "browser_download_url": "https://downloads.example.test/SHA256SUMS.txt" }
              ]
            }
            """;

        StubHttpMessageHandler httpHandler = new(new Dictionary<string, (HttpStatusCode, byte[])>
        {
            ["https://api.github.com/repos/example/mytool/releases/tags/v1.4.1"] = (HttpStatusCode.OK, Encoding.UTF8.GetBytes(releaseJson)),
            ["https://downloads.example.test/mytool-win.exe"] = (HttpStatusCode.OK, binaryBytes),
            ["https://downloads.example.test/SHA256SUMS.txt"] = (HttpStatusCode.OK, Encoding.UTF8.GetBytes(checksumText)),
        });

        using HttpClient httpClient = new(httpHandler);
        DscResourceHost host = DevToolsHostFactory.Create(new FakeProcessRunner(), httpClient);
        string destFile = Path.Combine(_root, "bin", "mytool.exe");

        GitHubReleaseAssetProperties desired = new()
        {
            Repository = "example/mytool",
            AssetPattern = "mytool-*.exe",
            Destination = destFile,
            Tag = "v1.4.1",
            ChecksumAsset = "SHA256SUMS.txt",
        };
        string payload = JsonSerializer.Serialize(desired, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties);

        // WhatIf should not download or create destination
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["github-release-asset", "set", "--what-if"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(destFile));
        Assert.Empty(httpHandler.RequestedUrls);

        // Actual set downloads, verifies SHA256SUMS.txt, writes file and sidecar
        StringWriter setOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["github-release-asset", "set"], new StringReader(payload), setOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.True(File.Exists(destFile));
        Assert.Equal(binaryBytes, await File.ReadAllBytesAsync(destFile, TestContext.Current.CancellationToken));
        Assert.Contains("\"installedVersion\":\"v1.4.1\"", setOut.ToString(), StringComparison.Ordinal);

        // Second test is offline-compliant (no additional HTTP calls)
        int callsAfterSet = httpHandler.RequestedUrls.Count;
        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["github-release-asset", "test"], new StringReader(payload), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", testOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);
        Assert.Equal(callsAfterSet, httpHandler.RequestedUrls.Count);
    }

    [Fact]
    public async Task ExplicitSha256Mismatch_FailsClosedWithoutLeavingPartialFile()
    {
        byte[] binaryBytes = Encoding.UTF8.GetBytes("tampered-bytes");
        string releaseJson = """
            {
              "tag_name": "v2.0.0",
              "assets": [
                { "name": "app.bin", "browser_download_url": "https://downloads.example.test/app.bin" }
              ]
            }
            """;

        StubHttpMessageHandler httpHandler = new(new Dictionary<string, (HttpStatusCode, byte[])>
        {
            ["https://api.github.com/repos/example/app/releases/latest"] = (HttpStatusCode.OK, Encoding.UTF8.GetBytes(releaseJson)),
            ["https://downloads.example.test/app.bin"] = (HttpStatusCode.OK, binaryBytes),
        });

        using HttpClient httpClient = new(httpHandler);
        DscResourceHost host = DevToolsHostFactory.Create(new FakeProcessRunner(), httpClient);
        string destFile = Path.Combine(_root, "app.bin");

        GitHubReleaseAssetProperties desired = new()
        {
            Repository = "example/app",
            AssetPattern = "app.bin",
            Destination = destFile,
            Sha256 = new string('a', 64),
        };
        string payload = JsonSerializer.Serialize(desired, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties);

        StringWriter stderr = new();
        Assert.Equal(DscHostExitCodes.Error, await host.RunAsync(["github-release-asset", "set"], new StringReader(payload), new StringWriter(), stderr, TestContext.Current.CancellationToken));
        Assert.Contains("SHA-256 mismatch", stderr.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(destFile));
    }

    [Fact]
    public async Task ZipAndTarGzExtraction_ExtractFilesAndVerifyMinimumVersionViaVersionCommand()
    {
        // Build an in-memory .zip archive
        byte[] zipBytes;
        using (MemoryStream ms = new())
        {
            using (ZipArchive zip = new(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                ZipArchiveEntry entry = zip.CreateEntry("sub/hello.txt");
                await using Stream entryStream = entry.Open();
                await entryStream.WriteAsync(Encoding.UTF8.GetBytes("from-zip"), TestContext.Current.CancellationToken);
            }

            zipBytes = ms.ToArray();
        }

        // Build an in-memory .tar.gz archive
        byte[] tarGzBytes;
        using (MemoryStream ms = new())
        {
            await using (GZipStream gz = new(ms, CompressionLevel.Fastest, leaveOpen: true))
            await using (TarWriter tar = new(gz, TarEntryFormat.Pax, leaveOpen: true))
            {
                PaxTarEntry entry = new(TarEntryType.RegularFile, "bin/tool.txt")
                {
                    DataStream = new MemoryStream(Encoding.UTF8.GetBytes("from-targz")),
                };
                await tar.WriteEntryAsync(entry, TestContext.Current.CancellationToken);
            }

            tarGzBytes = ms.ToArray();
        }

        string zipHash = Convert.ToHexStringLower(SHA256.HashData(zipBytes));
        string tarHash = Convert.ToHexStringLower(SHA256.HashData(tarGzBytes));
        string releaseJson = """
            {
              "tag_name": "v1.5.0",
              "assets": [
                { "name": "pkg-win.zip", "browser_download_url": "https://downloads.example.test/pkg-win.zip" },
                { "name": "pkg-linux.tar.gz", "browser_download_url": "https://downloads.example.test/pkg-linux.tar.gz" }
              ]
            }
            """;

        StubHttpMessageHandler httpHandler = new(new Dictionary<string, (HttpStatusCode, byte[])>
        {
            ["https://api.github.com/repos/example/pkg/releases/latest"] = (HttpStatusCode.OK, Encoding.UTF8.GetBytes(releaseJson)),
            ["https://downloads.example.test/pkg-win.zip"] = (HttpStatusCode.OK, zipBytes),
            ["https://downloads.example.test/pkg-linux.tar.gz"] = (HttpStatusCode.OK, tarGzBytes),
        });

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("mytool", "/usr/bin/mytool")
            .EnqueueResult(0, "mytool 1.5.0\n");

        using HttpClient httpClient = new(httpHandler);
        DscResourceHost host = DevToolsHostFactory.Create(runner, httpClient);

        // Extract ZIP
        string zipDest = Path.Combine(_root, "zip-out");
        string zipPayload = JsonSerializer.Serialize(
            new GitHubReleaseAssetProperties
            {
                Repository = "example/pkg",
                AssetPattern = "pkg-win.zip",
                Destination = zipDest,
                Extract = true,
                Sha256 = zipHash,
                MinimumVersion = "1.4.0",
            },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["github-release-asset", "set"], new StringReader(zipPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("from-zip", await File.ReadAllTextAsync(Path.Combine(zipDest, "sub", "hello.txt"), TestContext.Current.CancellationToken));

        // Test with versionCommand and minimumVersion
        string verCheckPayload = JsonSerializer.Serialize(
            new GitHubReleaseAssetProperties
            {
                Repository = "example/pkg",
                AssetPattern = "pkg-win.zip",
                Destination = zipDest,
                Extract = true,
                MinimumVersion = "1.5.0",
                VersionCommand = ["mytool", "--version"],
            },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties);
        StringWriter verTestOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["github-release-asset", "test"], new StringReader(verCheckPayload), verTestOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", verTestOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // Extract tar.gz
        string tarDest = Path.Combine(_root, "tar-out");
        string tarPayload = JsonSerializer.Serialize(
            new GitHubReleaseAssetProperties
            {
                Repository = "example/pkg",
                AssetPattern = "pkg-linux.tar.gz",
                Destination = tarDest,
                Extract = true,
                Sha256 = tarHash,
            },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["github-release-asset", "set"], new StringReader(tarPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("from-targz", await File.ReadAllTextAsync(Path.Combine(tarDest, "bin", "tool.txt"), TestContext.Current.CancellationToken));
    }

    private sealed class StubHttpMessageHandler(Dictionary<string, (HttpStatusCode Status, byte[] Body)> responses)
        : HttpMessageHandler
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