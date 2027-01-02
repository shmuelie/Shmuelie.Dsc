using System.Text;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.FileSystem;

namespace Shmuelie.Dsc.Tools.FileSystem.Handlers;

internal sealed class TextFileResourceHandler : DscSchemaResourceHandlerBase<TextFileProperties>
{
    private readonly Func<string, string> _knownFolderResolver;
    private readonly Func<DateTimeOffset> _utcNowProvider;

    public TextFileResourceHandler()
        : this(
            static name => Environment.GetFolderPath(GetSpecialFolder(name), Environment.SpecialFolderOption.DoNotVerify),
            static () => DateTimeOffset.UtcNow)
    {
    }

    internal TextFileResourceHandler(Func<string, string> knownFolderResolver, Func<DateTimeOffset> utcNowProvider)
        : base(ShmuelieFileSystemResourcesJsonSerializerContext.Default.TextFileProperties)
    {
        _knownFolderResolver = knownFolderResolver ?? throw new ArgumentNullException(nameof(knownFolderResolver));
        _utcNowProvider = utcNowProvider ?? throw new ArgumentNullException(nameof(utcNowProvider));
    }

    public override string ResourceType => TextFileResource.ResourceType;

    public override string CommandName => "text-file";

    public override string Description => "Manages inline UTF-8 text files with known-folder resolution, safe link replacement, and optional drift backups.";

    public override IReadOnlyList<string> Tags => ["filesystem", "file", "text"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf | DscResourceCapabilities.Delete;

    public override bool HandlesExist => true;

    protected override Task<TextFileProperties> GetCoreAsync(
        TextFileProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(ReadState(desired, ResolvePath(desired)));
    }

    protected override Task<DscResourceTestResult<TextFileProperties>> TestCoreAsync(
        TextFileProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateContent(desired);
        TextFileProperties actual = ReadState(desired, ResolvePath(desired));
        return Task.FromResult(new DscResourceTestResult<TextFileProperties>(actual, actual.InSync == true, GetDifferences(desired, actual)));
    }

    protected override async Task<DscResourceSetResult<TextFileProperties>> SetCoreAsync(
        TextFileProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateContent(desired);
        string fullPath = ResolvePath(desired);
        TextFileProperties before = ReadState(desired, fullPath);
        if (before.InSync == true)
        {
            return new DscResourceSetResult<TextFileProperties>(before, before, []);
        }

        bool want = desired.Exist ?? true;
        if (want && before.IsSymbolicLink == true && desired.ReplaceSymlink == false)
        {
            throw new InvalidOperationException($"Cannot manage '{fullPath}' because a symbolic link or reparse point exists. Set 'replaceSymlink' to true to unlink it without modifying its target.");
        }

        string? content = want ? NormalizeForWriting(desired.Content!, desired.LineEnding) : null;
        if (want && desired.BackupExisting == true && SymbolicLinkResourceHandler.IsRegularFile(fullPath))
        {
            string backupPath = SymbolicLinkResourceHandler.ResolveDriftBackupPath(fullPath, _utcNowProvider());
            await context.TraceAsync(DscMessageLevel.Information, $"Backing up drifted regular file '{fullPath}' to '{backupPath}'.", cancellationToken).ConfigureAwait(false);
            if (context.ExecutionType == DscExecutionKind.Actual)
            {
                File.Move(fullPath, backupPath);
            }
        }

        await context.TraceAsync(DscMessageLevel.Information, want ? $"Writing UTF-8 text file '{fullPath}'." : $"Removing '{fullPath}'.", cancellationToken).ConfigureAwait(false);
        if (context.ExecutionType == DscExecutionKind.Actual)
        {
            if (before.IsSymbolicLink == true || !want)
            {
                RemoveFileOrLink(fullPath);
            }

            if (want)
            {
                // Replacing the directory entry atomically also breaks hardlinks without writing through them.
                DscFileUtilities.WriteAllTextUtf8NoBomAtomic(fullPath, content!);
            }
        }

        TextFileProperties after = context.ExecutionType == DscExecutionKind.Actual
            ? ReadState(desired, fullPath)
            : before with
            {
                Content = content,
                Exist = want,
                IsSymbolicLink = false,
                ContentSha256 = content is null ? null : DscFileUtilities.ComputeSha256Hex(Encoding.UTF8.GetBytes(content)),
                InSync = true
            };
        return new DscResourceSetResult<TextFileProperties>(before, after, GetDifferences(desired, before));
    }

    protected override async Task DeleteCoreAsync(
        TextFileProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        await SetCoreAsync(desired with { Exist = false }, context, cancellationToken).ConfigureAwait(false);
    }

    private string ResolvePath(TextFileProperties desired)
    {
        if (desired.LineEnding is not (null or "Preserve" or "Lf" or "CrLf"))
        {
            throw new DscResourceInputException("Property 'lineEnding' must be Preserve, Lf, or CrLf.");
        }

        string validatedPath = DirectoryResourceHandler.ResolvePath(desired.Path, "path");
        if (desired.KnownFolder is null)
        {
            return validatedPath;
        }

        _ = GetSpecialFolder(desired.KnownFolder);
        if (Path.IsPathRooted(desired.Path))
        {
            throw new DscResourceInputException("Property 'path' must be relative when 'knownFolder' is specified.");
        }

        string folder = _knownFolderResolver(desired.KnownFolder);
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new DscResourceInputException($"Known folder '{desired.KnownFolder}' resolved to an empty path. Specify an available known folder or an explicit path.");
        }

        string root = DirectoryResourceHandler.ResolvePath(folder, "knownFolder");
        string fullPath = DirectoryResourceHandler.ResolvePath(Path.Combine(root, desired.Path), "path");
        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!fullPath.StartsWith(prefix, comparison))
        {
            throw new DscResourceInputException("Property 'path' must identify a file inside 'knownFolder' and must not escape it.");
        }

        return fullPath;
    }

    private static Environment.SpecialFolder GetSpecialFolder(string name) => name switch
    {
        "MyDocuments" => Environment.SpecialFolder.MyDocuments,
        "Desktop" => Environment.SpecialFolder.Desktop,
        "LocalApplicationData" => Environment.SpecialFolder.LocalApplicationData,
        "ApplicationData" => Environment.SpecialFolder.ApplicationData,
        "CommonApplicationData" => Environment.SpecialFolder.CommonApplicationData,
        "UserProfile" => Environment.SpecialFolder.UserProfile,
        "Startup" => Environment.SpecialFolder.Startup,
        "CommonStartup" => Environment.SpecialFolder.CommonStartup,
        "ProgramFiles" => Environment.SpecialFolder.ProgramFiles,
        "ProgramFilesX86" => Environment.SpecialFolder.ProgramFilesX86,
        _ => throw new DscResourceInputException($"Property 'knownFolder' has unsupported value '{name}'.")
    };

    private static void ValidateContent(TextFileProperties desired)
    {
        if (desired.Exist != false && desired.Content is null)
        {
            throw new DscResourceInputException("Property 'content' is required when '_exist' is true (the default). Use an empty string for an empty file.");
        }
    }

    private static TextFileProperties ReadState(TextFileProperties desired, string fullPath)
    {
        bool isLink = SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(fullPath) is not null;
        FileAttributes? attributes = TryGetAttributes(fullPath);
        isLink |= attributes is { } entryAttributes && (entryAttributes & FileAttributes.ReparsePoint) != 0;
        if (!isLink && attributes is { } directoryAttributes && (directoryAttributes & FileAttributes.Directory) != 0)
        {
            throw new InvalidOperationException($"Cannot manage text file '{fullPath}' because a directory exists at that path.");
        }

        bool exists = isLink || attributes is not null;
        string? content = exists && !isLink ? File.ReadAllText(fullPath, Encoding.UTF8) : null;
        bool inSync = desired.Exist == false
            ? !exists
            : exists && !isLink && desired.Content is not null && ContentEquals(content!, NormalizeForWriting(desired.Content, desired.LineEnding), desired.IgnoreLineEndings == true);

        return desired with
        {
            Content = content,
            IgnoreLineEndings = desired.IgnoreLineEndings ?? false,
            BackupExisting = desired.BackupExisting ?? false,
            ReplaceSymlink = desired.ReplaceSymlink ?? true,
            Exist = exists,
            ResolvedPath = fullPath,
            IsSymbolicLink = isLink,
            ContentSha256 = content is null ? null : DscFileUtilities.ComputeSha256Hex(fullPath),
            InSync = inSync
        };
    }

    private static FileAttributes? TryGetAttributes(string fullPath)
    {
        try
        {
            return File.GetAttributes(fullPath);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static bool ContentEquals(string actual, string desired, bool ignoreLineEndings) =>
        StringComparer.Ordinal.Equals(
            ignoreLineEndings ? NormalizeLf(actual) : actual,
            ignoreLineEndings ? NormalizeLf(desired) : desired);

    private static string NormalizeLf(string content) => content.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string NormalizeForWriting(string content, string? lineEnding) => lineEnding switch
    {
        "Lf" => NormalizeLf(content),
        "CrLf" => NormalizeLf(content).Replace("\n", "\r\n", StringComparison.Ordinal),
        _ => content
    };

    private static IReadOnlyList<string> GetDifferences(TextFileProperties desired, TextFileProperties actual) =>
        actual.InSync == true ? [] :
        desired.Exist == false || actual.Exist != true ? ["_exist"] :
        actual.IsSymbolicLink == true ? ["isSymbolicLink", "content"] : ["content"];

    private static void RemoveFileOrLink(string fullPath)
    {
        bool isLink = SymbolicLinkResourceHandler.TryGetSymbolicLinkTarget(fullPath) is not null;
        FileAttributes? attributes = TryGetAttributes(fullPath);
        isLink |= attributes is { } entryAttributes && (entryAttributes & FileAttributes.ReparsePoint) != 0;
        if (attributes is { } directoryAttributes && (directoryAttributes & FileAttributes.Directory) != 0)
        {
            if (!isLink)
            {
                throw new InvalidOperationException($"Cannot remove text file '{fullPath}' because a directory exists at that path.");
            }

            new DirectoryInfo(fullPath).Delete();
        }
        else if (isLink || attributes is not null)
        {
            new FileInfo(fullPath).Delete();
        }
    }
}