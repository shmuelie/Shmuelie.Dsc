using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Settings.Tests;

public sealed class JsonSettingsFileStoreTests
{
    [Fact]
    public void AtomicWriteUsesUtf8WithoutBomAndCleansTemporaryFiles()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath, new() { WriteIndented = true });
        store.Write(new JsonObject { ["theme"] = "日本語" }, TestContext.Current.CancellationToken);
        byte[] bytes = File.ReadAllBytes(directory.FilePath);
        Assert.False(bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }));
        Assert.Contains(Environment.NewLine, File.ReadAllText(directory.FilePath));
        Assert.Equal("日本語", store.Read(TestContext.Current.CancellationToken)["theme"]!.GetValue<string>());
        Assert.Empty(Directory.GetFiles(directory.DirectoryPath, "*.tmp"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \r\n\t")]
    public void MissingAndEmptyUseDefaultsWithoutPersisting(string? content)
    {
        using SettingsDirectory directory = new();
        if (content is not null)
        {
            File.WriteAllText(directory.FilePath, content);
        }

        JsonSettingsFileStore store = new(directory.FilePath, new()
        {
            DefaultFactory = () => new JsonObject { ["count"] = 4 }
        });
        Assert.Equal(4, store.Read(TestContext.Current.CancellationToken)["count"]!.GetValue<int>());
        Assert.Equal(content is not null, File.Exists(directory.FilePath));
        if (content is not null)
        {
            Assert.Equal(content, File.ReadAllText(directory.FilePath));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void MissingAndEmptyInvokeMigrationUnderTheLock(string? content)
    {
        using SettingsDirectory directory = new();
        if (content is not null)
        {
            File.WriteAllText(directory.FilePath, content);
        }

        int migrations = 0;
        JsonSettingsFileStore store = new(directory.FilePath, new()
        {
            Migration = () => { migrations++; return new JsonObject { ["migrated"] = true }; }
        });
        JsonObject actual = store.Update(document => document, TestContext.Current.CancellationToken);
        Assert.True(actual["migrated"]!.GetValue<bool>());
        Assert.Equal(1, migrations);
        Assert.True(store.Read(TestContext.Current.CancellationToken)["migrated"]!.GetValue<bool>());
        Assert.Equal(1, migrations);
    }

    [Fact]
    public void NullMigrationFallsBackToDefaultFactory()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath, new()
        {
            Migration = () => null,
            DefaultFactory = () => new JsonObject { ["fallback"] = true }
        });
        Assert.True(store.Read(TestContext.Current.CancellationToken)["fallback"]!.GetValue<bool>());
    }

    [Fact]
    public void MissingAndEmptyCanBeConfiguredToThrow()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath, new()
        {
            MissingFileBehavior = JsonSettingsCorruptFileBehavior.Throw,
            EmptyFileBehavior = JsonSettingsCorruptFileBehavior.Throw
        });
        Assert.Throws<FileNotFoundException>(() => store.Read(TestContext.Current.CancellationToken));
        File.WriteAllText(directory.FilePath, "");
        Assert.Throws<JsonException>(() => store.Read(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("{broken")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("42")]
    public void CorruptOrNonObjectDocumentThrowsOrUsesDefaults(string content)
    {
        using SettingsDirectory directory = new();
        File.WriteAllText(directory.FilePath, content);
        Assert.ThrowsAny<JsonException>(() => new JsonSettingsFileStore(directory.FilePath).Read(TestContext.Current.CancellationToken));
        JsonSettingsFileStore recovering = new(directory.FilePath, new()
        {
            CorruptFileBehavior = JsonSettingsCorruptFileBehavior.UseDefault,
            DefaultFactory = () => new JsonObject { ["recovered"] = true },
            Migration = () => throw new InvalidOperationException("Corruption must not invoke migration.")
        });
        Assert.True(recovering.Read(TestContext.Current.CancellationToken)["recovered"]!.GetValue<bool>());
        Assert.Equal(content, File.ReadAllText(directory.FilePath));
    }

    [Fact]
    public async Task AsyncWriteReadAndUpdatePreserveTransactionResults()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        await store.WriteAsync(new JsonObject { ["count"] = 2 }, TestContext.Current.CancellationToken);
        JsonObject result = await store.UpdateAsync(document => { document["count"] = 3; return document; }, TestContext.Current.CancellationToken);
        Assert.Equal(3, result["count"]!.GetValue<int>());
        Assert.Equal(3, (await store.ReadAsync(TestContext.Current.CancellationToken))["count"]!.GetValue<int>());
    }

    [Fact]
    public async Task ConcurrentThreadsAndCanonicalAliasesDoNotLoseUpdates()
    {
        using SettingsDirectory directory = new();
        string alias = Path.Combine(directory.DirectoryPath, ".", "settings.json");
        await Task.WhenAll(Enumerable.Range(0, 32).Select(index => Task.Run(() =>
        {
            JsonSettingsFileStore store = new(index % 2 == 0 ? directory.FilePath : alias);
            store.Update(document =>
            {
                int count = document["count"]?.GetValue<int>() ?? 0;
                Thread.Sleep(2);
                document["count"] = count + 1;
                return document;
            });
        })));
        Assert.Equal(32, new JsonSettingsFileStore(directory.FilePath).Read(TestContext.Current.CancellationToken)["count"]!.GetValue<int>());
    }

    [Fact]
    public async Task CrossProcessUpdatesAreSerialized()
    {
        using SettingsDirectory directory = new();
        Process[] workers = Enumerable.Range(0, 3).Select(_ => StartWorker("--settings-worker", directory.FilePath, "15")).ToArray();
        try
        {
            foreach (Process worker in workers)
            {
                await worker.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
                Assert.Equal(0, worker.ExitCode);
            }

            Assert.Equal(45, new JsonSettingsFileStore(directory.FilePath).Read(TestContext.Current.CancellationToken)["count"]!.GetValue<int>());
        }
        finally
        {
            foreach (Process worker in workers)
            {
                if (!worker.HasExited) { worker.Kill(entireProcessTree: true); }
                worker.Dispose();
            }
        }
    }

    [Fact]
    public async Task AbandonedWindowsMutexIsRecovered()
    {
        if (!OperatingSystem.IsWindows()) { return; }
        using SettingsDirectory directory = new();
        using Process worker = StartWorker("--settings-abandon", directory.FilePath);
        try
        {
            Assert.Equal("locked", await worker.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));
            using Mutex retainedHandle = new(false, @"Local\Shmuelie.Dsc.JsonSettings." +
                DscFileUtilities.ComputeSha256Hex(Encoding.UTF8.GetBytes(Path.GetFullPath(directory.FilePath).ToUpperInvariant())));
            worker.Kill(entireProcessTree: true);
            await worker.WaitForExitAsync(TestContext.Current.CancellationToken);
            JsonSettingsFileStore store = new(directory.FilePath);
            store.Write(new JsonObject { ["recovered"] = true }, TestContext.Current.CancellationToken);
            Assert.True(store.Read(TestContext.Current.CancellationToken)["recovered"]!.GetValue<bool>());
        }
        finally
        {
            if (!worker.HasExited) { worker.Kill(entireProcessTree: true); }
        }
    }

    [Fact]
    public async Task ContendedLockTimesOutAndCancellationInterruptsWaiting()
    {
        using SettingsDirectory directory = new();
        using ManualResetEventSlim entered = new();
        using ManualResetEventSlim release = new();
        Task transaction = Task.Run(() => new JsonSettingsFileStore(directory.FilePath).Update(document =>
        {
            entered.Set();
            Assert.True(release.Wait(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken));
            return document;
        }));
        Assert.True(entered.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        try
        {
            JsonSettingsFileStore impatient = new(directory.FilePath, new() { LockTimeout = TimeSpan.FromMilliseconds(80) });
            await Assert.ThrowsAsync<TimeoutException>(() => impatient.ReadAsync(TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<TimeoutException>(() => impatient.WriteAsync(new JsonObject(), TestContext.Current.CancellationToken));
            using CancellationTokenSource cancellation = new(TimeSpan.FromMilliseconds(80));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new JsonSettingsFileStore(directory.FilePath).ReadAsync(cancellation.Token));
        }
        finally
        {
            release.Set();
            await transaction;
        }
    }

    [Fact]
    public void UpdaterFailureLeavesOriginalFileUnchangedAndReleasesLock()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        store.Write(new JsonObject { ["count"] = 1 }, TestContext.Current.CancellationToken);
        string original = File.ReadAllText(directory.FilePath);
        Assert.Throws<InvalidOperationException>(() => store.Update(document =>
        {
            document["count"] = 2;
            throw new InvalidOperationException("rejected");
        }, TestContext.Current.CancellationToken));
        Assert.Equal(original, File.ReadAllText(directory.FilePath));
        store.Update(document => { document["count"] = 3; return document; }, TestContext.Current.CancellationToken);
        Assert.Equal(3, store.Read(TestContext.Current.CancellationToken)["count"]!.GetValue<int>());
    }

    [Fact]
    public void OwnerOnlyPermissionsAreApplied()
    {
        using SettingsDirectory directory = new();
        new JsonSettingsFileStore(directory.FilePath, new() { OwnerOnlyPermissions = true })
            .Write(new JsonObject { ["private"] = true }, TestContext.Current.CancellationToken);
        if (OperatingSystem.IsWindows())
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            FileSecurity security = new FileInfo(directory.FilePath).GetAccessControl();
            Assert.True(security.AreAccessRulesProtected);
            Assert.Equal(identity.User, security.GetOwner(typeof(SecurityIdentifier)));
            AuthorizationRuleCollection rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier));
            Assert.Single(rules.Cast<FileSystemAccessRule>());
            Assert.Equal(identity.User, rules[0]!.IdentityReference);
        }
        else
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(directory.FilePath));
        }
    }

    [Fact]
    public async Task AtomicReplacementNeverExposesPartialJsonToUnlockedReaders()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        string payload = new('x', 64 * 1024);
        store.Write(new JsonObject { ["payload"] = payload, ["count"] = 0 }, TestContext.Current.CancellationToken);
        Task writer = Task.Run(() =>
        {
            for (int i = 1; i <= 20; i++)
            {
                store.Write(new JsonObject { ["payload"] = payload, ["count"] = i });
            }
        }, TestContext.Current.CancellationToken);
        int reads = 0;
        do
        {
            using FileStream stream = new(directory.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using JsonDocument document = JsonDocument.Parse(stream);
            Assert.Equal(payload, document.RootElement.GetProperty("payload").GetString());
            reads++;
        } while (!writer.IsCompleted);
        await writer;
        Assert.True(reads > 0);
        Assert.Equal(20, store.Read(TestContext.Current.CancellationToken)["count"]!.GetValue<int>());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2147483648)]
    public void InvalidTimeoutIsRejected(double milliseconds)
    {
        using SettingsDirectory directory = new();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new JsonSettingsFileStore(directory.FilePath, new() { LockTimeout = TimeSpan.FromMilliseconds(milliseconds) }));
    }

    [Fact]
    public void ZeroTimeoutAcquiresAnAvailableLock()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath, new() { LockTimeout = TimeSpan.Zero });
        store.Write(new JsonObject { ["count"] = 1 }, TestContext.Current.CancellationToken);
        Assert.Equal(1, store.Read(TestContext.Current.CancellationToken)["count"]!.GetValue<int>());
    }

    [Fact]
    public async Task PreCanceledOperationsLeaveFileUnchangedAndDoNotInvokeUpdater()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        store.Write(new JsonObject { ["count"] = 1 }, TestContext.Current.CancellationToken);
        string original = File.ReadAllText(directory.FilePath);
        using CancellationTokenSource canceled = new();
        canceled.Cancel();
        bool invoked = false;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.UpdateAsync(document =>
        {
            invoked = true;
            return document;
        }, canceled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.WriteAsync(new JsonObject(), canceled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.ReadAsync(canceled.Token));
        Assert.False(invoked);
        Assert.Equal(original, File.ReadAllText(directory.FilePath));
    }

    [Fact]
    public void NullFactoryOrUpdaterResultsFailWithoutCreatingFile()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore noDefaults = new(directory.FilePath, new() { DefaultFactory = () => null! });
        Assert.Throws<InvalidOperationException>(() => noDefaults.Read(TestContext.Current.CancellationToken));
        JsonSettingsFileStore store = new(directory.FilePath);
        Assert.Throws<InvalidOperationException>(() => store.Update(_ => null!, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(directory.FilePath));
    }

    private static Process StartWorker(params string[] arguments)
    {
        ProcessStartInfo start = new("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        foreach (string argument in arguments) { start.ArgumentList.Add(argument); }
        return Process.Start(start)!;
    }
}