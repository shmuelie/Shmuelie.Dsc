using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Settings;

/// <summary>
/// Stores a JSON object using cross-process locking and same-directory atomic replacement.
/// All cooperating callers must use the same canonical path; symlink and hard-link aliases are not resolved.
/// </summary>
public sealed class JsonSettingsFileStore
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private readonly TimeSpan _lockTimeout;
    private readonly bool _writeIndented;
    private readonly bool _ownerOnlyPermissions;
    private readonly JsonSettingsCorruptFileBehavior _missingBehavior;
    private readonly JsonSettingsCorruptFileBehavior _emptyBehavior;
    private readonly JsonSettingsCorruptFileBehavior _corruptBehavior;
    private readonly Func<JsonObject> _defaultFactory;
    private readonly Func<JsonObject?>? _migration;
    private readonly string _mutexName;

    /// <summary>Initializes a store, taking a snapshot of its options.</summary>
    public JsonSettingsFileStore(string path, JsonSettingsFileStoreOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        options ??= new JsonSettingsFileStoreOptions();
        ArgumentNullException.ThrowIfNull(options.DefaultFactory);
        if (options.LockTimeout < TimeSpan.Zero || options.LockTimeout.TotalMilliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "LockTimeout must be between zero and Int32.MaxValue milliseconds.");
        }

        if (!Enum.IsDefined(options.MissingFileBehavior) || !Enum.IsDefined(options.EmptyFileBehavior) ||
            !Enum.IsDefined(options.CorruptFileBehavior))
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Invalid file recovery behavior.");
        }

        FilePath = Path.GetFullPath(path);
        string lockKey = OperatingSystem.IsWindows() ? FilePath.ToUpperInvariant() : FilePath;
        _mutexName = @"Local\Shmuelie.Dsc.JsonSettings." +
            DscFileUtilities.ComputeSha256Hex(Utf8NoBom.GetBytes(lockKey));
        _lockTimeout = options.LockTimeout;
        _writeIndented = options.WriteIndented;
        _ownerOnlyPermissions = options.OwnerOnlyPermissions;
        _missingBehavior = options.MissingFileBehavior;
        _emptyBehavior = options.EmptyFileBehavior;
        _corruptBehavior = options.CorruptFileBehavior;
        _defaultFactory = options.DefaultFactory;
        _migration = options.Migration;
    }

    /// <summary>Gets the fully qualified settings path.</summary>
    public string FilePath { get; }

    /// <summary>Reads the document under the cross-process lock without writing defaults or migrations.</summary>
    public JsonObject Read(CancellationToken cancellationToken = default)
    {
        using IDisposable lease = AcquireLock(cancellationToken);
        return ReadCore();
    }

    /// <summary>Atomically writes the document under the cross-process lock.</summary>
    public void Write(JsonObject document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        using IDisposable lease = AcquireLock(cancellationToken);
        WriteCore(document, cancellationToken);
    }

    /// <summary>
    /// Reads, invokes the synchronous updater, and atomically writes its result while holding one lock.
    /// The updater must not recursively access the same store.
    /// </summary>
    public JsonObject Update(Func<JsonObject, JsonObject> update, CancellationToken cancellationToken = default)
        => UpdateCore(update, null, cancellationToken);

    private JsonObject UpdateCore(Func<JsonObject, JsonObject> update, Func<bool>? shouldWrite, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(update);
        using IDisposable lease = AcquireLock(cancellationToken);
        JsonObject result = update(ReadCore()) ?? throw new InvalidOperationException("The updater returned null.");
        if (shouldWrite is null || shouldWrite())
        {
            WriteCore(result, cancellationToken);
        }
        return result;
    }

    /// <summary>Runs a locked read on a worker thread.</summary>
    public Task<JsonObject> ReadAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => Read(cancellationToken), cancellationToken);

    /// <summary>Runs a locked atomic write on a worker thread.</summary>
    public Task WriteAsync(JsonObject document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Task.Run(() => Write(document, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Runs a complete read-modify-write transaction on one worker thread so Windows mutex ownership
    /// never crosses an asynchronous continuation. The updater executes synchronously under the lock.
    /// </summary>
    public Task<JsonObject> UpdateAsync(Func<JsonObject, JsonObject> update, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        return Task.Run(() => Update(update, cancellationToken), cancellationToken);
    }

    internal Task<JsonObject> UpdateAsync(
        Func<JsonObject, JsonObject> update, Func<bool> shouldWrite, CancellationToken cancellationToken) =>
        Task.Run(() => UpdateCore(update, shouldWrite, cancellationToken), cancellationToken);

    private JsonObject ReadCore()
    {
        string text;
        try
        {
            text = File.ReadAllText(FilePath, Utf8NoBom);
        }
        catch (FileNotFoundException)
        {
            return Recover(_missingBehavior, true, new FileNotFoundException("Settings file does not exist.", FilePath));
        }
        catch (DirectoryNotFoundException)
        {
            return Recover(_missingBehavior, true, new FileNotFoundException("Settings file does not exist.", FilePath));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return Recover(_emptyBehavior, true, new JsonException("Settings file is empty."));
        }

        try
        {
            return JsonNode.Parse(text) as JsonObject ?? throw new JsonException("Settings must have a JSON object root.");
        }
        catch (JsonException exception)
        {
            return Recover(_corruptBehavior, false, exception);
        }
    }

    private JsonObject Recover(JsonSettingsCorruptFileBehavior behavior, bool migrate, Exception exception)
    {
        if (behavior == JsonSettingsCorruptFileBehavior.Throw)
        {
            throw exception;
        }

        return (migrate ? _migration?.Invoke() : null) ?? _defaultFactory() ??
            throw new InvalidOperationException("The default factory returned null.");
    }

    private void WriteCore(JsonObject document, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, $".{Path.GetFileName(FilePath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            FileStreamOptions streamOptions = new()
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None
            };
            if (_ownerOnlyPermissions && !OperatingSystem.IsWindows())
            {
                streamOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            FileStream output;
            if (_ownerOnlyPermissions && OperatingSystem.IsWindows())
            {
                using WindowsIdentity identity = WindowsIdentity.GetCurrent();
                FileSecurity security = new();
                security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
                security.SetOwner(identity.User!);
                security.AddAccessRule(new FileSystemAccessRule(identity.User!, FileSystemRights.FullControl, AccessControlType.Allow));
                output = new FileInfo(temporaryPath).Create(FileMode.CreateNew, FileSystemRights.FullControl,
                    FileShare.None, 4096, FileOptions.None, security);
            }
            else
            {
                output = new FileStream(temporaryPath, streamOptions);
            }

            using (FileStream stream = output)
            {
                using Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = _writeIndented });
                document.WriteTo(writer);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            Stopwatch elapsed = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    File.Move(temporaryPath, FilePath, overwrite: true);
                    break;
                }
                catch (Exception exception) when (OperatingSystem.IsWindows() &&
                    exception is IOException or UnauthorizedAccessException &&
                    (exception.HResult & 0xffff) is 5 or 32 or 33 &&
                    elapsed.Elapsed < _lockTimeout)
                {
                    // Windows readers can transiently prevent replacement even when they share deletion.
                    if (cancellationToken.WaitHandle.WaitOne(WaitInterval(elapsed)))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }
                }
            }
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private IDisposable AcquireLock(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Stopwatch elapsed = Stopwatch.StartNew();
        if (OperatingSystem.IsWindows())
        {
            Mutex mutex = new(false, _mutexName);
            try
            {
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    bool acquired;
                    try
                    {
                        acquired = mutex.WaitOne(WaitInterval(elapsed));
                    }
                    catch (AbandonedMutexException)
                    {
                        acquired = true;
                    }

                    if (acquired)
                    {
                        return new MutexLease(mutex);
                    }

                    ThrowIfTimedOut(elapsed);
                }
            }
            catch
            {
                mutex.Dispose();
                throw;
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                // Keep the lock file: deleting it can let a third process lock a different inode.
                return new FileStream(FilePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                ThrowIfTimedOut(elapsed);
                if (cancellationToken.WaitHandle.WaitOne(WaitInterval(elapsed)))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }
    }

    private int WaitInterval(Stopwatch elapsed) =>
        (int)Math.Clamp(Math.Ceiling((_lockTimeout - elapsed.Elapsed).TotalMilliseconds), 0, 50);

    private void ThrowIfTimedOut(Stopwatch elapsed)
    {
        if (elapsed.Elapsed >= _lockTimeout)
        {
            throw new TimeoutException($"Timed out acquiring the settings lock for '{FilePath}'.");
        }
    }

    private sealed class MutexLease(Mutex mutex) : IDisposable
    {
        public void Dispose()
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }
}