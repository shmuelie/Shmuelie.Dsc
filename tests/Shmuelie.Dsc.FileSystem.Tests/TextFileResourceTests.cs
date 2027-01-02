using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Resources.Shmuelie.FileSystem;
using Shmuelie.Dsc.Tools.FileSystem;
using Shmuelie.Dsc.Tools.FileSystem.Handlers;

namespace Shmuelie.Dsc.FileSystem.Tests;

public sealed class TextFileResourceTests : IDisposable
{
    private readonly string _root = Path.Combine(Environment.CurrentDirectory, "artifacts", "text-file-tests-" + Guid.NewGuid().ToString("N"));
    private static readonly DateTimeOffset FixedTime = new(2026, 12, 30, 14, 5, 9, TimeSpan.Zero);

    public TextFileResourceTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Create_ReportsUtf8ContentAndHash_AndIdempotentSetDoesNotWrite()
    {
        DscResourceHost host = Program.CreateHost();
        string path = Path.Combine(_root, "nested", "settings.txt");
        TextFileProperties desired = new() { Path = path, Content = "שלום 🌍\n", BackupExisting = true };

        var missing = await RunAsync(host, desired, "test");
        Assert.Equal(DscHostExitCodes.Success, missing.Exit);
        Assert.False(State(missing.Output).InSync);
        Assert.False(State(missing.Output).Exist);

        var created = await RunAsync(host, desired, "set");
        Assert.Equal(DscHostExitCodes.Success, created.Exit);
        byte[] expected = Encoding.UTF8.GetBytes(desired.Content);
        Assert.Equal(expected, File.ReadAllBytes(path));
        TextFileProperties actual = State(created.Output);
        Assert.Equal(desired.Content, actual.Content);
        Assert.Equal(path, actual.ResolvedPath);
        Assert.True(actual.Exist);
        Assert.False(actual.IsSymbolicLink);
        Assert.True(actual.InSync);
        Assert.Equal(DscFileUtilities.ComputeSha256Hex(expected), actual.ContentSha256);

        DateTime unchangedTime = new(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, unchangedTime);
        var repeated = await RunAsync(host, desired, "set");
        Assert.Equal(DscHostExitCodes.Success, repeated.Exit);
        Assert.Equal("[]", Lines(repeated.Output)[1]);
        Assert.Equal(unchangedTime, File.GetLastWriteTimeUtc(path));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.drift-backup-*"));

        var tested = await RunAsync(host, desired, "test");
        Assert.Equal(DscHostExitCodes.Success, tested.Exit);
        Assert.True(State(tested.Output).InSync);
        Assert.Equal("[]", Lines(tested.Output)[1]);
    }

    [Fact]
    public async Task DriftBackup_PreservesContentAndTimestamp_AndAvoidsCollisions()
    {
        DscResourceHost host = CreateHost();
        string path = Path.Combine(_root, "settings.txt");
        string backup = path + ".drift-backup-20261230-140509";
        File.WriteAllText(path, "local edits");
        File.WriteAllText(backup, "older backup");
        TextFileProperties desired = new() { Path = path, Content = "canonical", BackupExisting = true };

        var drift = await RunAsync(host, desired, "test");
        Assert.False(State(drift.Output).InSync);
        Assert.Equal("[\"content\"]", Lines(drift.Output)[1]);

        var result = await RunAsync(host, desired, "set");
        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.Equal("canonical", File.ReadAllText(path));
        Assert.Equal("older backup", File.ReadAllText(backup));
        Assert.Equal("local edits", File.ReadAllText(backup + ".1"));
        Assert.Equal(2, Directory.GetFiles(_root, "*.drift-backup-*").Length);

        File.WriteAllText(path, "new local edits");
        var defaultBackup = await RunAsync(host, desired with { BackupExisting = null }, "set");
        Assert.Equal(DscHostExitCodes.Success, defaultBackup.Exit);
        Assert.Equal("canonical", File.ReadAllText(path));
        Assert.Equal(2, Directory.GetFiles(_root, "*.drift-backup-*").Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IgnoreLineEndings_ControlsDriftAndPreservesCompliantFile(bool ignore)
    {
        string path = Path.Combine(_root, "lines.txt");
        File.WriteAllText(path, "one\r\ntwo\r\n");
        TextFileProperties desired = new() { Path = path, Content = "one\ntwo\n", IgnoreLineEndings = ignore, BackupExisting = true };
        DscResourceHost host = CreateHost();
        var tested = await RunAsync(host, desired, "test");
        Assert.Equal(DscHostExitCodes.Success, tested.Exit);
        Assert.Equal(ignore, State(tested.Output).InSync);

        var result = await RunAsync(host, desired, "set");
        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.Equal(ignore ? "one\r\ntwo\r\n" : desired.Content, File.ReadAllText(path));
        Assert.Equal(ignore ? 0 : 1, Directory.GetFiles(_root, "*.drift-backup-*").Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Preserve")]
    [InlineData("Lf")]
    [InlineData("CrLf")]
    public async Task LineEnding_NormalizesWrites_AndSubsequentTestIsInSync(string? lineEnding)
    {
        string path = Path.Combine(_root, "lines.txt");
        string content = "one\r\ntwo\nthree\r\n";
        string expected = lineEnding switch
        {
            "Lf" => "one\ntwo\nthree\n",
            "CrLf" => "one\r\ntwo\r\nthree\r\n",
            _ => content
        };
        TextFileProperties desired = new() { Path = path, Content = content, LineEnding = lineEnding };
        DscResourceHost host = CreateHost();
        var result = await RunAsync(host, desired, "set");
        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.Equal(expected, File.ReadAllText(path));
        Assert.Equal(DscFileUtilities.ComputeSha256Hex(Encoding.UTF8.GetBytes(expected)), State(result.Output).ContentSha256);
        var tested = await RunAsync(host, desired, "test");
        Assert.Equal(DscHostExitCodes.Success, tested.Exit);
        Assert.True(State(tested.Output).InSync);
    }

    [Fact]
    public async Task KnownFolder_InjectedResolver_CreatesRelativeFileAtRedirectedLocation()
    {
        string redirected = Path.Combine(_root, "OneDrive", "Documents");
        DscResourceHost host = CreateHost(name =>
        {
            Assert.Equal("MyDocuments", name);
            return redirected;
        });
        TextFileProperties desired = new() { Path = Path.Combine("app", "config.txt"), KnownFolder = "MyDocuments", Content = "redirected" };
        var result = await RunAsync(host, desired, "set");
        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        string resolved = Path.Combine(redirected, desired.Path);
        Assert.Equal(resolved, State(result.Output).ResolvedPath);
        Assert.Equal("redirected", File.ReadAllText(resolved));
    }

    [Theory]
    [InlineData("MyDocuments")]
    [InlineData("UserProfile")]
    public async Task KnownFolder_DefaultResolver_ReportsNativeKnownFolderWithoutWriting(string knownFolder)
    {
        Environment.SpecialFolder specialFolder = knownFolder == "MyDocuments" ? Environment.SpecialFolder.MyDocuments : Environment.SpecialFolder.UserProfile;
        string folder = Environment.GetFolderPath(specialFolder, Environment.SpecialFolderOption.DoNotVerify);
        TextFileProperties desired = new() { Path = "shmuelie-dsc-nonexistent-" + Guid.NewGuid().ToString("N") + ".txt", KnownFolder = knownFolder };
        var result = await RunAsync(Program.CreateHost(), desired, "get");
        if (string.IsNullOrEmpty(folder))
        {
            Assert.Equal(DscHostExitCodes.InvalidInput, result.Exit);
            Assert.Contains("empty path", result.Error, StringComparison.Ordinal);
        }
        else
        {
            Assert.Equal(DscHostExitCodes.Success, result.Exit);
            Assert.Equal(Path.GetFullPath(Path.Combine(folder, desired.Path)), State(result.Output).ResolvedPath);
            Assert.False(State(result.Output).Exist);
        }
    }

    [Theory]
    [InlineData("RootedPath")]
    [InlineData("EscapingPath")]
    [InlineData("EmptyFolder")]
    [InlineData("UnknownFolder")]
    [InlineData("InvalidLineEnding")]
    [InlineData("EmptyPath")]
    [InlineData("NulPath")]
    [InlineData("FolderItself")]
    [InlineData("MissingContent")]
    public async Task InvalidInput_FailsClearlyWithoutCreatingFiles(string scenario)
    {
        TextFileProperties desired = new() { Path = "file.txt", KnownFolder = "MyDocuments", Content = "text" };
        desired = scenario switch
        {
            "RootedPath" => desired with { Path = Path.Combine(_root, "file.txt") },
            "EscapingPath" => desired with { Path = Path.Combine("..", "outside.txt") },
            "UnknownFolder" => desired with { KnownFolder = "NotAKnownFolder" },
            "InvalidLineEnding" => desired with { LineEnding = "Invalid" },
            "EmptyPath" => desired with { Path = "" },
            "NulPath" => desired with { Path = "invalid\0path" },
            "FolderItself" => desired with { Path = "." },
            "MissingContent" => desired with { Content = null },
            _ => desired
        };
        DscResourceHost host = CreateHost(_ => scenario == "EmptyFolder" ? "" : _root);
        var result = await RunAsync(host, desired, "set");
        Assert.Equal(DscHostExitCodes.InvalidInput, result.Exit);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.Empty(Directory.GetFileSystemEntries(_root));
    }

    [Theory]
    [InlineData("File")]
    [InlineData("Directory")]
    [InlineData("Dangling")]
    public async Task SymlinkReplacement_NeverReadsOrMutatesTarget_AndWhatIfDoesNotUnlink(string kind)
    {
        string target = Path.Combine(_root, "target");
        string path = Path.Combine(_root, "managed.txt");
        CreateLink(path, target, kind);
        TextFileProperties desired = new() { Path = path, Content = "managed content", BackupExisting = true };
        DscResourceHost host = CreateHost();

        var observed = await RunAsync(host, desired, "get");
        Assert.Equal(DscHostExitCodes.Success, observed.Exit);
        Assert.True(State(observed.Output).IsSymbolicLink);
        Assert.False(State(observed.Output).InSync);
        Assert.Null(State(observed.Output).Content);
        Assert.Null(State(observed.Output).ContentSha256);
        var tested = await RunAsync(host, desired, "test");
        Assert.False(State(tested.Output).InSync);

        var preview = await RunAsync(host, desired, "set", whatIf: true);
        Assert.Equal(DscHostExitCodes.Success, preview.Exit);
        Assert.True(State(preview.Output).InSync);
        Assert.False(State(preview.Output).IsSymbolicLink);
        Assert.NotNull(SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(path));
        AssertTargetUnchanged(target, kind);

        var replaced = await RunAsync(host, desired, "set");
        Assert.Equal(DscHostExitCodes.Success, replaced.Exit);
        Assert.Null(SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(path));
        Assert.Equal("managed content", File.ReadAllText(path));
        AssertTargetUnchanged(target, kind);
        Assert.Empty(Directory.GetFiles(_root, "*.drift-backup-*"));
    }

    [Fact]
    public async Task ReplaceSymlinkFalse_RefusesWithActionableError_WithoutChangingTarget()
    {
        string target = Path.Combine(_root, "target");
        string path = Path.Combine(_root, "managed.txt");
        CreateLink(path, target, "File");
        TextFileProperties desired = new() { Path = path, Content = "managed", ReplaceSymlink = false };
        foreach (bool whatIf in new[] { false, true })
        {
            var result = await RunAsync(CreateHost(), desired, "set", whatIf);
            Assert.Equal(DscHostExitCodes.Error, result.Exit);
            Assert.Contains("replaceSymlink", result.Error, StringComparison.Ordinal);
            Assert.NotNull(SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(path));
            Assert.Equal("original", File.ReadAllText(target));
        }
    }

    [Fact]
    public async Task AtomicWrite_BreaksHardlinkWithoutMutatingOtherLink()
    {
        string target = Path.Combine(_root, "target.txt");
        string path = Path.Combine(_root, "managed.txt");
        File.WriteAllText(target, "original");
        ProcessStartInfo start = new(OperatingSystem.IsWindows() ? "fsutil" : "ln") { RedirectStandardOutput = true, RedirectStandardError = true };
        if (OperatingSystem.IsWindows())
        {
            start.ArgumentList.Add("hardlink");
            start.ArgumentList.Add("create");
            start.ArgumentList.Add(path);
            start.ArgumentList.Add(target);
        }
        else
        {
            start.ArgumentList.Add(target);
            start.ArgumentList.Add(path);
        }
        using Process process = Process.Start(start)!;
        string error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, error);

        var result = await RunAsync(CreateHost(), new TextFileProperties { Path = path, Content = "managed" }, "set");
        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.Equal("managed", File.ReadAllText(path));
        Assert.Equal("original", File.ReadAllText(target));
    }

    [Theory]
    [InlineData("Regular")]
    [InlineData("File")]
    [InlineData("Directory")]
    [InlineData("Dangling")]
    public async Task AbsentAndDelete_RemoveOnlyManagedEntry_AndAreIdempotent(string kind)
    {
        string path = Path.Combine(_root, "managed.txt");
        string target = Path.Combine(_root, "target");
        TextFileProperties desired = new() { Path = path, Exist = false, ReplaceSymlink = false };
        DscResourceHost host = CreateHost();
        foreach (string operation in new[] { "set", "delete" })
        {
            if (kind == "Regular")
            {
                File.WriteAllText(path, "original");
            }
            else
            {
                CreateLink(path, target, kind);
            }
            var preview = await RunAsync(host, desired, operation, whatIf: true);
            Assert.Equal(DscHostExitCodes.Success, preview.Exit);
            if (kind == "Regular")
            {
                Assert.Equal("original", File.ReadAllText(path));
            }
            else
            {
                Assert.NotNull(SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(path));
                AssertTargetUnchanged(target, kind);
            }
            var removed = await RunAsync(host, desired, operation);
            Assert.Equal(DscHostExitCodes.Success, removed.Exit);
            Assert.False(File.Exists(path));
            Assert.False(Directory.Exists(path));
            Assert.Null(SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(path));
            if (kind != "Regular")
            {
                AssertTargetUnchanged(target, kind);
            }
            var repeated = await RunAsync(host, desired, operation);
            Assert.Equal(DscHostExitCodes.Success, repeated.Exit);
            var tested = await RunAsync(host, desired, "test");
            Assert.True(State(tested.Output).InSync);
            Assert.False(State(tested.Output).Exist);
        }
    }

    [Theory]
    [InlineData("get")]
    [InlineData("test")]
    [InlineData("set")]
    [InlineData("delete")]
    public async Task DirectoryCollision_RefusesWithoutDeletingDirectory(string operation)
    {
        string path = Path.Combine(_root, "directory");
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "child.txt"), "keep");
        var result = await RunAsync(CreateHost(), new TextFileProperties { Path = path, Content = "new" }, operation);
        Assert.Equal(DscHostExitCodes.Error, result.Exit);
        Assert.Contains("directory exists", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("keep", File.ReadAllText(Path.Combine(path, "child.txt")));
    }

    [Fact]
    public async Task WhatIf_CreateDriftBackupAndDeletion_DoNotMutateDisk()
    {
        string path = Path.Combine(_root, "nested", "settings.txt");
        DscResourceHost host = CreateHost();
        TextFileProperties desired = new() { Path = path, Content = "desired", BackupExisting = true };
        var create = await RunAsync(host, desired, "set", whatIf: true);
        Assert.Equal(DscHostExitCodes.Success, create.Exit);
        Assert.True(State(create.Output).InSync);
        Assert.Equal("desired", State(create.Output).Content);
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "local edits");
        var update = await RunAsync(host, desired, "set", whatIf: true);
        Assert.Equal(DscHostExitCodes.Success, update.Exit);
        Assert.True(State(update.Output).InSync);
        Assert.Equal("local edits", File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.drift-backup-*"));

        foreach (string operation in new[] { "set", "delete" })
        {
            var remove = await RunAsync(host, desired with { Exist = false, Content = null }, operation, whatIf: true);
            Assert.Equal(DscHostExitCodes.Success, remove.Exit);
            Assert.Equal("local edits", File.ReadAllText(path));
            if (operation == "set")
            {
                Assert.False(State(remove.Output).Exist);
                Assert.Null(State(remove.Output).Content);
                Assert.Null(State(remove.Output).ContentSha256);
            }
        }
    }

    [Fact]
    public async Task EmptyContent_CreatesEmptyFile_AndGetAndDeleteNeedNoContent()
    {
        string path = Path.Combine(_root, "empty.txt");
        DscResourceHost host = CreateHost();
        var created = await RunAsync(host, new TextFileProperties { Path = path, Content = "" }, "set");
        Assert.Equal(DscHostExitCodes.Success, created.Exit);
        Assert.Empty(File.ReadAllBytes(path));
        var observed = await RunAsync(host, new TextFileProperties { Path = path }, "get");
        Assert.Equal(DscHostExitCodes.Success, observed.Exit);
        Assert.Equal("", State(observed.Output).Content);
        var deleted = await RunAsync(host, new TextFileProperties { Path = path }, "delete");
        Assert.Equal(DscHostExitCodes.Success, deleted.Exit);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Test_RequiresContentOnlyWhenFileShouldExist()
    {
        DscResourceHost host = CreateHost();
        TextFileProperties desired = new() { Path = Path.Combine(_root, "missing.txt") };
        var invalid = await RunAsync(host, desired, "test");
        Assert.Equal(DscHostExitCodes.InvalidInput, invalid.Exit);
        Assert.Contains("content", invalid.Error, StringComparison.Ordinal);
        var absent = await RunAsync(host, desired with { Exist = false }, "test");
        Assert.Equal(DscHostExitCodes.Success, absent.Exit);
        Assert.True(State(absent.Output).InSync);
        Assert.False(State(absent.Output).Exist);
    }

    private DscResourceHost CreateHost(Func<string, string>? resolver = null) =>
        new DscResourceHostBuilder("shmuelie-dsc-fs-test", "1.0.0")
            .AddResource(new TextFileResourceHandler(resolver ?? (_ => _root), () => FixedTime))
            .Build();

    private static async Task<(int Exit, string Output, string Error)> RunAsync(DscResourceHost host, TextFileProperties desired, string operation, bool whatIf = false)
    {
        string payload = JsonSerializer.Serialize(desired, ShmuelieFileSystemResourcesJsonSerializerContext.Default.TextFileProperties);
        StringWriter output = new();
        StringWriter error = new();
        string[] args = whatIf ? ["text-file", operation, "--what-if"] : ["text-file", operation];
        int exit = await host.RunAsync(args, new StringReader(payload), output, error, TestContext.Current.CancellationToken);
        return (exit, output.ToString(), error.ToString());
    }

    private static string[] Lines(string output) => output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static TextFileProperties State(string output) =>
        JsonSerializer.Deserialize(Lines(output)[0], ShmuelieFileSystemResourcesJsonSerializerContext.Default.TextFileProperties)!;

    private static void CreateLink(string path, string target, string kind)
    {
        try
        {
            if (kind == "Directory")
            {
                Directory.CreateDirectory(target);
                File.WriteAllText(Path.Combine(target, "child.txt"), "original");
                Directory.CreateSymbolicLink(path, target);
            }
            else
            {
                if (kind == "File")
                {
                    File.WriteAllText(target, "original");
                }
                File.CreateSymbolicLink(path, target);
            }
        }
        catch (IOException ex) when (OperatingSystem.IsWindows() && (ex.HResult & 0xffff) == 1314)
        {
            Assert.Skip("Windows symbolic links require Developer Mode or the symbolic-link privilege.");
        }
    }

    private static void AssertTargetUnchanged(string target, string kind)
    {
        if (kind == "Directory")
        {
            Assert.Equal("original", File.ReadAllText(Path.Combine(target, "child.txt")));
        }
        else if (kind == "File")
        {
            Assert.Equal("original", File.ReadAllText(target));
        }
        else
        {
            Assert.False(File.Exists(target));
            Assert.False(Directory.Exists(target));
        }
    }
}