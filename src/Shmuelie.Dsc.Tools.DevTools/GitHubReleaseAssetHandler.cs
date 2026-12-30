using System.Diagnostics.CodeAnalysis;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class GitHubReleaseDto
{
    [JsonPropertyName("tag_name")]
    public string? TagName { get; init; }

    [JsonPropertyName("assets")]
    public List<GitHubReleaseAssetDto>? Assets { get; init; }
}

internal sealed class GitHubReleaseAssetDto
{
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("browser_download_url")]
    public string? BrowserDownloadUrl { get; init; }
}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(GitHubReleaseDto))]
internal sealed partial class GitHubReleaseApiJsonSerializerContext : JsonSerializerContext;

internal sealed partial class GitHubReleaseAssetHandler(
    IDscToolProcessRunner processRunner,
    HttpClient? httpClient = null)
    : DscSchemaResourceHandlerBase<GitHubReleaseAssetProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties)
{
    private const string DirectorySidecarFileName = ".shmuelie-dsc-release-version";
    private const string FileSidecarSuffix = ".shmuelie-dsc-version";
    private static readonly Lazy<HttpClient> SharedHttpClient = new(CreateDefaultHttpClient);

    public override string ResourceType => GitHubReleaseAssetResource.ResourceType;

    public override string CommandName => "github-release-asset";

    public override string Description => "Download and optionally extract a SHA-256 verified GitHub Release asset.";

    public override IReadOnlyList<string> Tags => ["DevTools", "GitHub", "Release", "Download"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    internal static string ExpandPatternTokens(string pattern)
    {
        string os = OperatingSystem.IsWindows() ? "win"
            : OperatingSystem.IsMacOS() ? "osx"
            : "linux";
        string arch = RuntimeInformation.OSArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            Architecture.Arm => "arm",
            _ => RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),
        };

        return pattern
            .Replace("{os}", os, StringComparison.OrdinalIgnoreCase)
            .Replace("{arch}", arch, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool MatchesAssetName(string assetName, string assetPattern)
    {
        string expanded = ExpandPatternTokens(assetPattern);
        if (expanded.StartsWith("regex:", StringComparison.OrdinalIgnoreCase))
        {
            string expr = expanded["regex:".Length..];
            return Regex.IsMatch(assetName, expr, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        }

        if (expanded.Contains('*') || expanded.Contains('?'))
        {
            string regexPattern = "^" + Regex.Escape(expanded).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(assetName, regexPattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        }

        return string.Equals(assetName, expanded, StringComparison.OrdinalIgnoreCase);
    }

    internal static string? TryExtractExpectedSha256(string checksumText, string assetFileName)
    {
        if (string.IsNullOrWhiteSpace(checksumText))
        {
            return null;
        }

        string[] lines = checksumText.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            Match match = ChecksumLineRegex().Match(line);
            if (!match.Success)
            {
                continue;
            }

            string candidateName = match.Groups["file"].Value.Trim().TrimStart('*');
            string leafName = Path.GetFileName(candidateName);
            if (string.Equals(candidateName, assetFileName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(leafName, assetFileName, StringComparison.OrdinalIgnoreCase))
            {
                return match.Groups["hash"].Value.ToLowerInvariant();
            }
        }

        return null;
    }

    internal static bool TryCompareVersions(string actualVersion, string targetVersion, out int comparison)
    {
        if (TryParseNumericVersion(actualVersion, out Version? left)
            && TryParseNumericVersion(targetVersion, out Version? right))
        {
            comparison = left.CompareTo(right);
            return true;
        }

        comparison = 0;
        return false;
    }

    internal static string? ExtractVersionToken(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        Match m = EmbeddedVersionRegex().Match(DscToolProcessRunner.StripAnsiSequences(text));
        return m.Success ? m.Groups["ver"].Value : null;
    }

    protected override async Task<GitHubReleaseAssetProperties> GetCoreAsync(
        GitHubReleaseAssetProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string destPath = Path.GetFullPath(desired.Destination);
        bool extract = desired.Extract ?? false;

        string? installedVersion = await DetectInstalledVersionAsync(desired, destPath, extract, cancellationToken).ConfigureAwait(false);
        return new GitHubReleaseAssetProperties
        {
            Repository = desired.Repository,
            AssetPattern = desired.AssetPattern,
            Destination = desired.Destination,
            Tag = desired.Tag ?? "latest",
            MinimumVersion = desired.MinimumVersion,
            ChecksumAsset = desired.ChecksumAsset,
            Sha256 = desired.Sha256,
            Extract = extract,
            VersionCommand = desired.VersionCommand,
            InstalledVersion = installedVersion,
        };
    }

    protected override async Task<DscResourceTestResult<GitHubReleaseAssetProperties>> TestCoreAsync(
        GitHubReleaseAssetProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        GitHubReleaseAssetProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        string destPath = Path.GetFullPath(desired.Destination);
        bool extract = desired.Extract ?? false;

        bool targetExists = extract
            ? Directory.Exists(destPath) && Directory.EnumerateFileSystemEntries(destPath).Any()
            : File.Exists(destPath);

        if (!targetExists)
        {
            return new DscResourceTestResult<GitHubReleaseAssetProperties>(actual, false, ["installedVersion"]);
        }

        string desiredTag = desired.Tag ?? "latest";
        bool compliant = IsVersionCompliant(actual.InstalledVersion, desiredTag, desired.MinimumVersion);
        return new DscResourceTestResult<GitHubReleaseAssetProperties>(
            actual,
            compliant,
            compliant ? [] : ["installedVersion"]);
    }

    protected override async Task<DscResourceSetResult<GitHubReleaseAssetProperties>> SetCoreAsync(
        GitHubReleaseAssetProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        DscResourceTestResult<GitHubReleaseAssetProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<GitHubReleaseAssetProperties>(test.ActualState, test.ActualState, []);
        }

        string desiredTag = desired.Tag ?? "latest";
        bool extract = desired.Extract ?? false;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            GitHubReleaseAssetProperties simulated = test.ActualState with
            {
                InstalledVersion = string.Equals(desiredTag, "latest", StringComparison.OrdinalIgnoreCase)
                    ? desired.MinimumVersion ?? "latest"
                    : desiredTag,
            };
            return new DscResourceSetResult<GitHubReleaseAssetProperties>(test.ActualState, simulated, ["installedVersion"]);
        }

        HttpClient client = httpClient ?? SharedHttpClient.Value;
        GitHubReleaseDto release = await FetchReleaseMetadataAsync(client, desired.Repository, desiredTag, cancellationToken).ConfigureAwait(false);
        string resolvedTag = string.IsNullOrWhiteSpace(release.TagName) ? desiredTag : release.TagName;
        List<GitHubReleaseAssetDto> assets = release.Assets ?? [];

        GitHubReleaseAssetDto selectedAsset = assets.FirstOrDefault(
            a => !string.IsNullOrWhiteSpace(a.Name)
                 && !string.IsNullOrWhiteSpace(a.BrowserDownloadUrl)
                 && MatchesAssetName(a.Name, desired.AssetPattern))
            ?? throw new InvalidOperationException(
                $"No asset matching '{desired.AssetPattern}' was found in release '{resolvedTag}' of '{desired.Repository}'.");

        string stageRoot = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-ghrel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stageRoot);
        try
        {
            string stagedDownload = Path.Combine(stageRoot, Path.GetFileName(selectedAsset.Name!));
            await context.TraceAsync(DscMessageLevel.Information, $"Downloading '{selectedAsset.Name}' from '{desired.Repository}' ({resolvedTag}).", cancellationToken).ConfigureAwait(false);
            await DownloadFileAsync(client, selectedAsset.BrowserDownloadUrl!, stagedDownload, cancellationToken).ConfigureAwait(false);

            string? expectedSha = desired.Sha256?.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(desired.ChecksumAsset))
            {
                GitHubReleaseAssetDto checksumAsset = assets.FirstOrDefault(
                    a => string.Equals(a.Name, desired.ChecksumAsset, StringComparison.OrdinalIgnoreCase)
                         && !string.IsNullOrWhiteSpace(a.BrowserDownloadUrl))
                    ?? throw new InvalidOperationException(
                        $"Checksum asset '{desired.ChecksumAsset}' was not found in release '{resolvedTag}' of '{desired.Repository}'.");

                string checksumText = await DownloadStringAsync(client, checksumAsset.BrowserDownloadUrl!, cancellationToken).ConfigureAwait(false);
                string parsedSha = TryExtractExpectedSha256(checksumText, selectedAsset.Name!)
                    ?? throw new InvalidOperationException(
                        $"Checksum asset '{desired.ChecksumAsset}' did not contain a SHA-256 entry for '{selectedAsset.Name}'.");

                if (expectedSha is not null && !string.Equals(expectedSha, parsedSha, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Explicit sha256 '{expectedSha}' does not match checksum asset entry '{parsedSha}' for '{selectedAsset.Name}'.");
                }

                expectedSha = parsedSha;
            }

            if (expectedSha is not null)
            {
                string actualSha = await ComputeSha256HexAsync(stagedDownload, cancellationToken).ConfigureAwait(false);
                if (!string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"SHA-256 mismatch for '{selectedAsset.Name}': expected '{expectedSha}', got '{actualSha}'.");
                }
            }

            string destPath = Path.GetFullPath(desired.Destination);
            if (extract)
            {
                string stageExtract = Path.Combine(stageRoot, "extract");
                Directory.CreateDirectory(stageExtract);
                await ExtractArchiveSafelyAsync(stagedDownload, selectedAsset.Name!, stageExtract, cancellationToken).ConfigureAwait(false);

                Directory.CreateDirectory(destPath);
                CopyDirectoryContents(stageExtract, destPath);
                await File.WriteAllTextAsync(Path.Combine(destPath, DirectorySidecarFileName), resolvedTag, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                string? parent = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                string tempSibling = destPath + ".tmp." + Guid.NewGuid().ToString("N");
                try
                {
                    File.Copy(stagedDownload, tempSibling, overwrite: true);
                    File.Move(tempSibling, destPath, overwrite: true);
                }
                finally
                {
                    if (File.Exists(tempSibling))
                    {
                        File.Delete(tempSibling);
                    }
                }

                await File.WriteAllTextAsync(destPath + FileSidecarSuffix, resolvedTag, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            if (Directory.Exists(stageRoot))
            {
                Directory.Delete(stageRoot, recursive: true);
            }
        }

        GitHubReleaseAssetProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<GitHubReleaseAssetProperties>(test.ActualState, after, ["installedVersion"]);
    }

    private async Task<string?> DetectInstalledVersionAsync(
        GitHubReleaseAssetProperties desired,
        string destPath,
        bool extract,
        CancellationToken cancellationToken)
    {
        bool exists = extract
            ? Directory.Exists(destPath) && Directory.EnumerateFileSystemEntries(destPath).Any()
            : File.Exists(destPath);

        if (!exists)
        {
            return null;
        }

        if (desired.VersionCommand is { Count: > 0 } cmd)
        {
            string exe = cmd[0];
            string? resolved = Path.IsPathRooted(exe)
                ? (File.Exists(exe) ? exe : null)
                : (extract && File.Exists(Path.Combine(destPath, exe))
                    ? Path.Combine(destPath, exe)
                    : DevToolsHostFactory.ResolveWithRefresh(processRunner, exe));
            if (resolved is not null)
            {
                string[] args = cmd.Count > 1 ? cmd.Skip(1).ToArray() : [];
                DscToolProcessResult result = await processRunner.RunAsync(resolved, args, TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
                if (result.Found && result.ExitCode == 0)
                {
                    string combined = DevToolsHostFactory.CombineOutput(result);
                    string? parsed = ExtractVersionToken(combined);
                    if (!string.IsNullOrEmpty(parsed))
                    {
                        return parsed;
                    }
                }
            }
        }

        string sidecarPath = extract
            ? Path.Combine(destPath, DirectorySidecarFileName)
            : destPath + FileSidecarSuffix;

        if (File.Exists(sidecarPath))
        {
            string marker = (await File.ReadAllTextAsync(sidecarPath, cancellationToken).ConfigureAwait(false)).Trim();
            if (!string.IsNullOrEmpty(marker))
            {
                return marker;
            }
        }

        return null;
    }

    private static bool IsVersionCompliant(string? installedVersion, string desiredTag, string? minimumVersion)
    {
        if (!string.IsNullOrWhiteSpace(minimumVersion))
        {
            if (string.IsNullOrWhiteSpace(installedVersion))
            {
                return false;
            }

            if (TryCompareVersions(installedVersion, minimumVersion, out int cmp))
            {
                if (cmp < 0)
                {
                    return false;
                }
            }
            else if (!NormalizeTag(installedVersion).Equals(NormalizeTag(minimumVersion), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (!string.Equals(desiredTag, "latest", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(installedVersion))
            {
                return false;
            }

            return NormalizeTag(installedVersion).Equals(NormalizeTag(desiredTag), StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }

    private static string NormalizeTag(string tagOrVersion) =>
        tagOrVersion.Trim().TrimStart('v', 'V');

    private static bool TryParseNumericVersion(string text, [NotNullWhen(true)] out Version? version)
    {
        string? token = ExtractVersionToken(text);
        if (token is null)
        {
            version = null;
            return false;
        }

        int dash = token.IndexOf('-');
        string core = dash >= 0 ? token[..dash] : token;
        return Version.TryParse(core, out version);
    }

    private static async Task<GitHubReleaseDto> FetchReleaseMetadataAsync(
        HttpClient client,
        string repository,
        string tag,
        CancellationToken cancellationToken)
    {
        string endpoint = string.Equals(tag, "latest", StringComparison.OrdinalIgnoreCase)
            ? $"https://api.github.com/repos/{repository}/releases/latest"
            : $"https://api.github.com/repos/{repository}/releases/tags/{Uri.EscapeDataString(tag)}";

        using HttpRequestMessage request = CreateGitHubRequest(endpoint, acceptJson: true);
        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"GitHub Releases API request to '{endpoint}' failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");
        }

        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize(json, GitHubReleaseApiJsonSerializerContext.Default.GitHubReleaseDto)
            ?? throw new InvalidOperationException($"GitHub Releases API returned an empty payload for '{repository}' ({tag}).");
    }

    private static async Task DownloadFileAsync(
        HttpClient client,
        string url,
        string outputPath,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = CreateGitHubRequest(url, acceptJson: false);
        using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Failed to download asset from '{url}' (HTTP {(int)response.StatusCode}).");
        }

        await using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using FileStream dest = new(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await source.CopyToAsync(dest, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<string> DownloadStringAsync(
        HttpClient client,
        string url,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = CreateGitHubRequest(url, acceptJson: false);
        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Failed to download checksum asset from '{url}' (HTTP {(int)response.StatusCode}).");
        }

        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    private static HttpRequestMessage CreateGitHubRequest(string url, bool acceptJson)
    {
        HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Shmuelie.Dsc.Tools.DevTools", "1.0"));
        if (acceptJson)
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        }

        string? token = Environment.GetEnvironmentVariable("GITHUB_TOKEN")
            ?? Environment.GetEnvironmentVariable("GH_TOKEN");
        if (!string.IsNullOrWhiteSpace(token)
            && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            && (uri.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        }

        return request;
    }

    private static async Task<string> ComputeSha256HexAsync(string filePath, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash);
    }

    private static async Task ExtractArchiveSafelyAsync(
        string archivePath,
        string assetName,
        string destinationDir,
        CancellationToken cancellationToken)
    {
        string fullDestRoot = Path.GetFullPath(destinationDir);
        if (!fullDestRoot.EndsWith(Path.DirectorySeparatorChar))
        {
            fullDestRoot += Path.DirectorySeparatorChar;
        }

        if (assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            await using FileStream fs = new(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using ZipArchive archive = new(fs, ZipArchiveMode.Read);
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.FullName))
                {
                    continue;
                }

                string targetPath = ResolveSafeArchiveEntryPath(fullDestRoot, entry.FullName);
                if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                {
                    Directory.CreateDirectory(targetPath);
                    continue;
                }

                string? parent = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                await using Stream entryStream = entry.Open();
                await using FileStream outStream = new(targetPath, FileMode.Create, FileAccess.Write, FileShare.None);
                await entryStream.CopyToAsync(outStream, cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        if (assetName.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
            || assetName.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase))
        {
            await using FileStream fs = new(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using GZipStream gzip = new(fs, CompressionMode.Decompress);
            await using TarReader reader = new(gzip);
            while (await reader.GetNextEntryAsync(copyData: false, cancellationToken).ConfigureAwait(false) is { } entry)
            {
                if (string.IsNullOrWhiteSpace(entry.Name))
                {
                    continue;
                }

                string targetPath = ResolveSafeArchiveEntryPath(fullDestRoot, entry.Name);
                if (entry.EntryType == TarEntryType.Directory)
                {
                    Directory.CreateDirectory(targetPath);
                }
                else if (entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile)
                {
                    string? parent = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(parent))
                    {
                        Directory.CreateDirectory(parent);
                    }

                    await entry.ExtractToFileAsync(targetPath, overwrite: true, cancellationToken).ConfigureAwait(false);
                }
            }

            return;
        }

        throw new InvalidOperationException($"Unsupported archive format for '{assetName}'. Supported formats: .zip, .tar.gz, .tgz.");
    }

    private static string ResolveSafeArchiveEntryPath(string fullDestRootWithSeparator, string entryName)
    {
        string normalized = entryName.Replace('\\', '/').TrimStart('/');
        string combined = Path.GetFullPath(Path.Combine(fullDestRootWithSeparator, normalized));
        StringComparison pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!combined.StartsWith(fullDestRootWithSeparator, pathComparison)
            && !string.Equals(combined + Path.DirectorySeparatorChar, fullDestRootWithSeparator, pathComparison))
        {
            throw new InvalidOperationException($"Archive entry '{entryName}' resolves outside destination directory.");
        }

        return combined;
    }

    private static void CopyDirectoryContents(string sourceDir, string destDir)
    {
        foreach (string dir in Directory.EnumerateDirectories(sourceDir, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(sourceDir, dir);
            Directory.CreateDirectory(Path.Combine(destDir, relative));
        }

        foreach (string file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(sourceDir, file);
            string target = Path.Combine(destDir, relative);
            string? parent = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.Copy(file, target, overwrite: true);
        }
    }

    private static HttpClient CreateDefaultHttpClient() => new() { Timeout = TimeSpan.FromMinutes(5) };

    private static void ValidateInput(GitHubReleaseAssetProperties desired)
    {
        GitHubCliUtilities.ValidateIdentifier(desired.Repository, "repository");
        if (!OwnerRepoRegex().IsMatch(desired.Repository))
        {
            throw new DscResourceInputException($"Parameter 'repository' value '{desired.Repository}' must be in 'owner/repo' format.");
        }

        GitHubCliUtilities.ValidateSingleLineValue(desired.AssetPattern, "assetPattern", allowEmpty: false);
        GitHubCliUtilities.ValidateSingleLineValue(desired.Destination, "destination", allowEmpty: false);

        if (desired.Tag is not null)
        {
            GitHubCliUtilities.ValidateIdentifier(desired.Tag, "tag");
        }

        if (desired.MinimumVersion is not null)
        {
            GitHubCliUtilities.ValidateIdentifier(desired.MinimumVersion, "minimumVersion");
        }

        if (desired.ChecksumAsset is not null)
        {
            GitHubCliUtilities.ValidateSingleLineValue(desired.ChecksumAsset, "checksumAsset", allowEmpty: false);
        }

        if (desired.Sha256 is not null)
        {
            if (!Sha256HexRegex().IsMatch(desired.Sha256.Trim()))
            {
                throw new DscResourceInputException("Parameter 'sha256' must be a 64-character hexadecimal SHA-256 digest.");
            }
        }

        if (desired.VersionCommand is not null)
        {
            if (desired.VersionCommand.Count == 0)
            {
                throw new DscResourceInputException("Parameter 'versionCommand' cannot be empty when specified.");
            }

            foreach (string arg in desired.VersionCommand)
            {
                GitHubCliUtilities.ValidateSingleLineValue(arg, "versionCommand", allowEmpty: false);
            }
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]+/[A-Za-z0-9._-]+$")]
    private static partial Regex OwnerRepoRegex();

    [GeneratedRegex(@"^[0-9a-fA-F]{64}$")]
    private static partial Regex Sha256HexRegex();

    [GeneratedRegex(@"^(?<hash>[0-9a-fA-F]{64})\s+(?<file>.+)$")]
    private static partial Regex ChecksumLineRegex();

    [GeneratedRegex(@"(?:^|[^0-9A-Za-z])v?(?<ver>\d+\.\d+(?:\.\d+)?(?:\.\d+)?(?:-[0-9A-Za-z.-]+)?)")]
    private static partial Regex EmbeddedVersionRegex();
}