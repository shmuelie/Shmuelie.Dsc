using System.IO.Pipes;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.JsonRpc.Client;
using Shmuelie.Dsc.JsonRpc.Server;
using Shmuelie.Dsc.Resources.Shmuelie.FileSystem;
using Shmuelie.Dsc.Tools.FileSystem;
using Shmuelie.Dsc.Tools.FileSystem.Handlers;

namespace Shmuelie.Dsc.FileSystem.Tests;

public sealed class FileSystemResourceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-fs-tests-" + Guid.NewGuid().ToString("N"));

    public FileSystemResourceTests()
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
    public async Task Directory_CliAndJsonRpc_CreateIdempotentAndRemove()
    {
        DscResourceHost host = Program.CreateHost();
        string targetDir = Path.Combine(_root, "nested", "dir");
        string createPayload = JsonSerializer.Serialize(
            new DirectoryProperties { Path = targetDir, Ensure = true },
            ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryProperties);

        // What-If should not create directory
        StringWriter whatIfOut = new();
        int whatIfExit = await host.RunAsync(["directory", "set", "--what-if"], new StringReader(createPayload), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, whatIfExit);
        Assert.False(Directory.Exists(targetDir));

        // Actual CLI set creates directory
        StringWriter setOut = new();
        int setExit = await host.RunAsync(["directory", "set"], new StringReader(createPayload), setOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, setExit);
        Assert.True(Directory.Exists(targetDir));

        // Idempotent second set reports empty changed properties
        StringWriter set2Out = new();
        int set2Exit = await host.RunAsync(["directory", "set"], new StringReader(createPayload), set2Out, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, set2Exit);
        string[] lines = set2Out.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal("[]", lines[1]);

        // JSON-RPC remove (ensure=false)
        await RunOverJsonRpcAsync(host, async client =>
        {
            DscSetResponse removed = await client.ResourceSetAsync(
                DirectoryResource.ResourceType,
                new DirectoryProperties { Path = targetDir, Ensure = false },
                ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryProperties,
                whatIf: false,
                TestContext.Current.CancellationToken);
            Assert.False(removed.AfterState.GetProperty("exists").GetBoolean());
            Assert.False(Directory.Exists(targetDir));
        });
    }

    [Fact]
    public async Task Directory_RefusesFileAtPath()
    {
        DscResourceHost host = Program.CreateHost();
        string filePath = Path.Combine(_root, "existing.txt");
        File.WriteAllText(filePath, "hello");

        string payload = JsonSerializer.Serialize(
            new DirectoryProperties { Path = filePath, Ensure = true },
            ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryProperties);
        StringWriter stderr = new();
        int exit = await host.RunAsync(["directory", "set"], new StringReader(payload), new StringWriter(), stderr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Error, exit);
        Assert.Contains("file already exists", stderr.ToString(), StringComparison.OrdinalIgnoreCase);

        string removePayload = JsonSerializer.Serialize(
            new DirectoryProperties { Path = filePath, Ensure = false },
            ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryProperties);
        StringWriter removeErr = new();
        int removeExit = await host.RunAsync(["directory", "set"], new StringReader(removePayload), new StringWriter(), removeErr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Error, removeExit);
        Assert.True(File.Exists(filePath));
    }

    [Fact]
    public async Task FileCopy_CopiesDetectsDriftAndBacksUp()
    {
        DscResourceHost host = Program.CreateHost();
        string src = Path.Combine(_root, "source.txt");
        string dst = Path.Combine(_root, "sub", "dest.txt");
        File.WriteAllText(src, "version-1");

        FileCopyProperties props = new() { Destination = dst, Source = src, BackupExisting = true };
        string payload = JsonSerializer.Serialize(props, ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyProperties);

        // Initial test: not in sync
        StringWriter testOut = new();
        int testExit = await host.RunAsync(["file-copy", "test"], new StringReader(payload), testOut, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, testExit);
        Assert.Contains("\"inSync\":false", testOut.ToString(), StringComparison.Ordinal);

        // Set copies and creates parent dir
        int setExit = await host.RunAsync(["file-copy", "set"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, setExit);
        Assert.Equal("version-1", File.ReadAllText(dst));

        // Drift destination and re-apply over JSON-RPC -> creates .bak.* backup
        File.WriteAllText(dst, "drifted-content");
        await RunOverJsonRpcAsync(host, async client =>
        {
            DscSetResponse setRes = await client.ResourceSetAsync(
                FileCopyResource.ResourceType,
                props,
                ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyProperties,
                whatIf: false,
                TestContext.Current.CancellationToken);
            Assert.True(setRes.AfterState.GetProperty("inSync").GetBoolean());
            Assert.Equal(["inSync"], setRes.ChangedProperties);
        });

        Assert.Equal("version-1", File.ReadAllText(dst));
        string[] backups = Directory.GetFiles(Path.GetDirectoryName(dst)!, "dest.txt.bak.*");
        Assert.Single(backups);
        Assert.Equal("drifted-content", File.ReadAllText(backups[0]));
    }

    [Fact]
    public void SymbolicLink_TargetComparison_HandlesRelativeDanglingAndCaseChecks()
    {
        string linkPath = Path.Combine(_root, "sub", "my-link");
        string realTarget = Path.Combine(_root, "TargetFile.txt");
        File.WriteAllText(realTarget, "data");

        // Exact anchored relative match
        Assert.True(SymbolicLinkResourceHandler.TestSymbolicLinkTarget(linkPath, Path.Combine("..", "TargetFile.txt"), realTarget));

        // Dangling exact match still succeeds
        string danglingTarget = Path.Combine(_root, "does-not-exist.txt");
        Assert.True(SymbolicLinkResourceHandler.TestSymbolicLinkTarget(linkPath, danglingTarget, danglingTarget));

        // Distinct path returns false
        Assert.False(SymbolicLinkResourceHandler.TestSymbolicLinkTarget(linkPath, realTarget, Path.Combine(_root, "Other.txt")));

        // Case-only difference on a dangling target must fail closed with InvalidOperationException
        string danglingDifferentCase = Path.Combine(_root, "DOES-NOT-EXIST.txt");
        Assert.Throws<InvalidOperationException>(() =>
            SymbolicLinkResourceHandler.TestSymbolicLinkTarget(linkPath, danglingTarget, danglingDifferentCase));

        // On case-insensitive filesystems (Windows), case-only difference on an existing unambiguous entry resolves equal;
        // on case-sensitive filesystems (Linux), literal lookup fails closed because only one casing exists.
        string differentCaseExisting = Path.Combine(_root, "targetfile.txt");
        if (File.Exists(differentCaseExisting))
        {
            Assert.True(SymbolicLinkResourceHandler.TestSymbolicLinkTarget(linkPath, realTarget, differentCaseExisting));
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() =>
                SymbolicLinkResourceHandler.TestSymbolicLinkTarget(linkPath, realTarget, differentCaseExisting));
        }
    }

    [Fact]
    public async Task SymbolicLink_EndToEnd_WhenSupported()
    {
        DscResourceHost host = Program.CreateHost();
        string targetFile = Path.Combine(_root, "linked-target.txt");
        string linkPath = Path.Combine(_root, "links", "item.txt");
        File.WriteAllText(targetFile, "linked");

        SymbolicLinkProperties props = new() { Path = linkPath, Target = targetFile };
        string payload = JsonSerializer.Serialize(props, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties);

        StringWriter stderr = new();
        int exit = await host.RunAsync(["symbolic-link", "set"], new StringReader(payload), new StringWriter(), stderr, TestContext.Current.CancellationToken);
        if (exit != DscHostExitCodes.Success && OperatingSystem.IsWindows() && stderr.ToString().Contains("privilege", StringComparison.OrdinalIgnoreCase))
        {
            // Unprivileged Windows environment without Developer Mode enabled.
            return;
        }

        Assert.Equal(DscHostExitCodes.Success, exit);
        Assert.Equal(targetFile, SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(linkPath));

        await RunOverJsonRpcAsync(host, async client =>
        {
            DscTestResponse testRes = await client.ResourceTestAsync(
                SymbolicLinkResource.ResourceType,
                props,
                ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties,
                TestContext.Current.CancellationToken);
            Assert.True(testRes.InDesiredState);
            Assert.Empty(testRes.DifferingProperties);
        });
    }

    [Fact]
    public void SymbolicLink_ResolveDriftBackupPath_FormatsTimestampAndAvoidsCollisions()
    {
        DateTimeOffset fixedTime = new(2026, 12, 30, 14, 5, 9, TimeSpan.Zero);
        string linkPath = Path.Combine(_root, "settings.json");
        string expectedBase = $"{linkPath}.drift-backup-20261230-140509";

        Assert.Equal(expectedBase, SymbolicLinkResourceHandler.ResolveDriftBackupPath(linkPath, fixedTime));

        File.WriteAllText(expectedBase, "first");
        Assert.Equal($"{expectedBase}.1", SymbolicLinkResourceHandler.ResolveDriftBackupPath(linkPath, fixedTime));

        File.WriteAllText($"{expectedBase}.1", "second");
        Assert.Equal($"{expectedBase}.2", SymbolicLinkResourceHandler.ResolveDriftBackupPath(linkPath, fixedTime));

        File.WriteAllText(linkPath, "regular");
        Assert.True(SymbolicLinkResourceHandler.IsRegularFile(linkPath));
        Assert.False(SymbolicLinkResourceHandler.IsRegularFile(_root));
        Assert.False(SymbolicLinkResourceHandler.IsRegularFile(Path.Combine(_root, "missing.json")));
    }

    [Fact]
    public async Task SymbolicLink_BackupExisting_WhatIfDoesNotMoveRegularFile()
    {
        DateTimeOffset fixedTime = new(2026, 12, 30, 14, 5, 9, TimeSpan.Zero);
        DscResourceHost host = CreateSymbolicLinkTestHost(() => fixedTime);

        string targetFile = Path.Combine(_root, "source-whatif.txt");
        string linkPath = Path.Combine(_root, "drifted-whatif.txt");
        File.WriteAllText(targetFile, "canonical");
        File.WriteAllText(linkPath, "local-edits");

        SymbolicLinkProperties props = new() { Path = linkPath, Target = targetFile, BackupExisting = true };
        string payload = JsonSerializer.Serialize(props, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties);

        StringWriter stdout = new();
        StringWriter stderr = new();
        int exit = await host.RunAsync(["symbolic-link", "set", "--what-if"], new StringReader(payload), stdout, stderr, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exit);
        Assert.True(SymbolicLinkResourceHandler.IsRegularFile(linkPath));
        Assert.Equal("local-edits", File.ReadAllText(linkPath));
        Assert.Empty(Directory.GetFiles(_root, "drifted-whatif.txt.drift-backup-*"));
    }

    [Fact]
    public async Task SymbolicLink_BackupExisting_HandlesRegularFileCollisionsSymlinkAndFalseDefault()
    {
        DateTimeOffset fixedTime = new(2026, 12, 30, 14, 5, 9, TimeSpan.Zero);
        DscResourceHost host = CreateSymbolicLinkTestHost(() => fixedTime);

        string target1 = Path.Combine(_root, "target-1.txt");
        string target2 = Path.Combine(_root, "target-2.txt");
        string linkPath = Path.Combine(_root, "config.json");
        File.WriteAllText(target1, "v1");
        File.WriteAllText(target2, "v2");
        File.WriteAllText(linkPath, "drifted-regular-1");

        // 1. backupExisting: true on drifted regular file creates timestamped backup
        SymbolicLinkProperties propsWithBackup = new() { Path = linkPath, Target = target1, BackupExisting = true };
        string payloadWithBackup = JsonSerializer.Serialize(propsWithBackup, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties);
        StringWriter stderr = new();
        int exit = await host.RunAsync(["symbolic-link", "set"], new StringReader(payloadWithBackup), new StringWriter(), stderr, TestContext.Current.CancellationToken);
        if (exit != DscHostExitCodes.Success && OperatingSystem.IsWindows() && stderr.ToString().Contains("privilege", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Assert.Equal(DscHostExitCodes.Success, exit);
        Assert.Equal(target1, SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(linkPath));
        string firstBackup = $"{linkPath}.drift-backup-20261230-140509";
        Assert.True(File.Exists(firstBackup));
        Assert.Equal("drifted-regular-1", File.ReadAllText(firstBackup));

        // 2. Updating an existing symlink with backupExisting: true does NOT create a backup
        SymbolicLinkProperties updateSymlinkProps = new() { Path = linkPath, Target = target2, BackupExisting = true };
        string updatePayload = JsonSerializer.Serialize(updateSymlinkProps, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties);
        int updateExit = await host.RunAsync(["symbolic-link", "set"], new StringReader(updatePayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, updateExit);
        Assert.Equal(target2, SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(linkPath));
        Assert.Single(Directory.GetFiles(_root, "config.json.drift-backup-*"));

        // 3. Collision avoidance: replace symlink with drifted regular file again under same timestamp -> .1 suffix
        File.Delete(linkPath);
        File.WriteAllText(linkPath, "drifted-regular-2");
        int collisionExit = await host.RunAsync(["symbolic-link", "set"], new StringReader(payloadWithBackup), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, collisionExit);
        Assert.Equal(target1, SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(linkPath));
        string secondBackup = $"{firstBackup}.1";
        Assert.True(File.Exists(secondBackup));
        Assert.Equal("drifted-regular-2", File.ReadAllText(secondBackup));

        // 4. backupExisting: false (default) replaces regular file without creating a backup
        string noBackupLink = Path.Combine(_root, "no-backup.json");
        File.WriteAllText(noBackupLink, "discard-me");
        SymbolicLinkProperties propsNoBackup = new() { Path = noBackupLink, Target = target1 };
        string noBackupPayload = JsonSerializer.Serialize(propsNoBackup, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties);
        int noBackupExit = await host.RunAsync(["symbolic-link", "set"], new StringReader(noBackupPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, noBackupExit);
        Assert.Equal(target1, SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(noBackupLink));
        Assert.Empty(Directory.GetFiles(_root, "no-backup.json.drift-backup-*"));
    }

    private static DscResourceHost CreateSymbolicLinkTestHost(Func<DateTimeOffset> utcNowProvider) =>
        new DscResourceHostBuilder("shmuelie-dsc-fs", "1.0.0")
            .AddResource(new SymbolicLinkResourceHandler(utcNowProvider))
            .Build();

    [Fact]
    public void ProviderModels_RoundTripAndConvertToUntyped()
    {
        DirectoryResource dir = new() { Name = "d", Properties = new DirectoryProperties { Path = "/tmp/a", Ensure = true } };
        FileCopyResource copy = new() { Name = "c", Properties = new FileCopyProperties { Destination = "/tmp/b", Source = "/tmp/a", BackupExisting = true } };
        SymbolicLinkResource sym = new() { Name = "s", Properties = new SymbolicLinkProperties { Path = "/tmp/l", Target = "/tmp/b", BackupExisting = true } };

        string dirJson = JsonSerializer.Serialize(dir, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryResource);
        Assert.Equal(dir, JsonSerializer.Deserialize(dirJson, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryResource));

        string copyJson = JsonSerializer.Serialize(copy, ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyResource);
        Assert.Equal(copy, JsonSerializer.Deserialize(copyJson, ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyResource));

        string symJson = JsonSerializer.Serialize(sym, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkResource);
        Assert.Equal(sym, JsonSerializer.Deserialize(symJson, ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkResource));

        DscConfigurationResource untyped = DscConfigurationResource.FromResource(dir, ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryResource);
        Assert.Equal(DirectoryResource.ResourceType, untyped.Type);
    }

    private static async Task RunOverJsonRpcAsync(DscResourceHost host, Func<DscJsonRpcClient, Task> testAction)
    {
        using AnonymousPipeServerStream clientToServerOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream clientToServerIn = new(PipeDirection.In, clientToServerOut.ClientSafePipeHandle);
        using AnonymousPipeServerStream serverToClientOut = new(PipeDirection.Out);
        using AnonymousPipeClientStream serverToClientIn = new(PipeDirection.In, serverToClientOut.ClientSafePipeHandle);

        DscJsonRpcServer server = host.CreateJsonRpcServer();
        Task serverTask = server.ServeAsync(clientToServerIn, serverToClientOut, TestContext.Current.CancellationToken);

        await using (DscJsonRpcClient client = new(serverToClientIn, clientToServerOut))
        {
            await client.InitializeAsync(cancellationToken: TestContext.Current.CancellationToken);
            await testAction(client);
            await client.ShutdownAsync(TestContext.Current.CancellationToken);
            await client.ExitAsync(TestContext.Current.CancellationToken);
        }

        await serverTask;
    }
}