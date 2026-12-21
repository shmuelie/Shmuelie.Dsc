using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.FileSystem;

namespace Shmuelie.Dsc.Tools.FileSystem.Handlers;

internal sealed class SymbolicLinkResourceHandler : DscResourceHandlerBase<SymbolicLinkProperties>
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "SymbolicLink",
          "description": "Creates and verifies a filesystem symbolic link.",
          "type": "object",
          "required": ["path", "target"],
          "properties": {
            "path": {
              "type": "string",
              "minLength": 1,
              "description": "Filesystem path of the symbolic link."
            },
            "target": {
              "type": "string",
              "minLength": 1,
              "description": "Target file or directory path."
            }
          },
          "additionalProperties": false
        }
        """;

    public SymbolicLinkResourceHandler()
        : base(ShmuelieFileSystemResourcesJsonSerializerContext.Default.SymbolicLinkProperties)
    {
    }

    public override string ResourceType => SymbolicLinkResource.ResourceType;

    public override string CommandName => "symbolic-link";

    public override string Description => "Creates and verifies a filesystem symbolic link.";

    public override IReadOnlyList<string> Tags => ["filesystem", "symlink"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    protected override Task<SymbolicLinkProperties> GetCoreAsync(
        SymbolicLinkProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string linkPath = DirectoryResourceHandler.ResolvePath(desired.Path, "path");
        string? actualTarget = TryGetSymbolicLinkTarget(linkPath);
        return Task.FromResult(new SymbolicLinkProperties
        {
            Path = desired.Path,
            Target = actualTarget ?? string.Empty
        });
    }

    protected override Task<DscResourceTestResult<SymbolicLinkProperties>> TestCoreAsync(
        SymbolicLinkProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string linkPath = DirectoryResourceHandler.ResolvePath(desired.Path, "path");
        ValidateTarget(desired.Target);

        string? actualTarget = TryGetSymbolicLinkTarget(linkPath);
        bool inDesiredState = actualTarget is not null
            && TestSymbolicLinkTarget(linkPath, actualTarget, desired.Target);

        SymbolicLinkProperties actual = new()
        {
            Path = desired.Path,
            Target = actualTarget ?? string.Empty
        };

        return Task.FromResult(new DscResourceTestResult<SymbolicLinkProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["target"]));
    }

    protected override async Task<DscResourceSetResult<SymbolicLinkProperties>> SetCoreAsync(
        SymbolicLinkProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string linkPath = DirectoryResourceHandler.ResolvePath(desired.Path, "path");
        ValidateTarget(desired.Target);

        string? actualTarget = TryGetSymbolicLinkTarget(linkPath);
        SymbolicLinkProperties before = new()
        {
            Path = desired.Path,
            Target = actualTarget ?? string.Empty
        };

        if (actualTarget is not null && TestSymbolicLinkTarget(linkPath, actualTarget, desired.Target))
        {
            return new DscResourceSetResult<SymbolicLinkProperties>(before, before, []);
        }

        await context.TraceAsync(DscMessageLevel.Information, $"Creating symbolic link '{linkPath}' -> '{desired.Target}'.", cancellationToken).ConfigureAwait(false);
        if (context.ExecutionType == DscExecutionKind.Actual)
        {
            string? parentDir = Path.GetDirectoryName(linkPath);
            if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            RemoveExistingItem(linkPath);

            string anchoredTarget = Path.GetFullPath(desired.Target, parentDir ?? Environment.CurrentDirectory);
            if (Directory.Exists(anchoredTarget))
            {
                Directory.CreateSymbolicLink(linkPath, desired.Target);
            }
            else
            {
                File.CreateSymbolicLink(linkPath, desired.Target);
            }
        }

        SymbolicLinkProperties after = new()
        {
            Path = desired.Path,
            Target = desired.Target
        };

        return new DscResourceSetResult<SymbolicLinkProperties>(before, after, ["target"]);
    }

    internal static string? TryGetSymbolicLinkTarget(string fullPath)
    {
        FileInfo fileInfo = new(fullPath);
        if (fileInfo.LinkTarget is { } fileLinkTarget)
        {
            return fileLinkTarget;
        }

        DirectoryInfo dirInfo = new(fullPath);
        if (dirInfo.LinkTarget is { } dirLinkTarget)
        {
            return dirLinkTarget;
        }

        return null;
    }

    internal static bool TestSymbolicLinkTarget(string linkPath, string actualTarget, string desiredTarget)
    {
        string link = Path.GetFullPath(linkPath);
        string parent = Path.GetDirectoryName(link) ?? Environment.CurrentDirectory;

        string actual = NormalizeDriveLetter(Path.TrimEndingDirectorySeparator(Path.GetFullPath(actualTarget, parent)));
        string desired = NormalizeDriveLetter(Path.TrimEndingDirectorySeparator(Path.GetFullPath(desiredTarget, parent)));

        if (string.Equals(actual, desired, StringComparison.Ordinal))
        {
            return true;
        }

        if (!string.Equals(actual, desired, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            string? actualRoot = Path.GetPathRoot(actual);
            string? desiredRoot = Path.GetPathRoot(desired);
            if (string.IsNullOrEmpty(actualRoot) || !string.Equals(actualRoot, desiredRoot, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The target roots have different spellings and cannot be compared as directory entries.");
            }

            char[] separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];
            string[] actualParts = actual[actualRoot.Length..].Split(separators, StringSplitOptions.RemoveEmptyEntries);
            string[] desiredParts = desired[actualRoot.Length..].Split(separators, StringSplitOptions.RemoveEmptyEntries);
            if (actualParts.Length != desiredParts.Length)
            {
                return false;
            }

            string currentDir = actualRoot;
            for (int i = 0; i < actualParts.Length; i++)
            {
                if (string.Equals(actualParts[i], desiredParts[i], StringComparison.Ordinal))
                {
                    currentDir = Path.Combine(currentDir, actualParts[i]);
                    continue;
                }

                string[] entryNames = Directory.EnumerateFileSystemEntries(currentDir)
                    .Select(Path.GetFileName)
                    .Where(static n => !string.IsNullOrEmpty(n))
                    .Cast<string>()
                    .ToArray();

                string actualStored = ResolveUnambiguousEntry(currentDir, actualParts[i], entryNames);
                string desiredStored = ResolveUnambiguousEntry(currentDir, desiredParts[i], entryNames);

                if (!string.Equals(actualStored, desiredStored, StringComparison.Ordinal))
                {
                    return false;
                }

                currentDir = Path.Combine(currentDir, actualStored);
            }

            return true;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Cannot determine symbolic-link target case equivalence for '{linkPath}': '{actualTarget}' and '{desiredTarget}'. {ex.Message}",
                ex);
        }
    }

    private static string ResolveUnambiguousEntry(string directory, string part, string[] entryNames)
    {
        string candidate = Path.Combine(directory, part);
        bool existsLiterally = File.Exists(candidate) || Directory.Exists(candidate) || TryGetSymbolicLinkTarget(candidate) is not null;
        if (!existsLiterally)
        {
            throw new InvalidOperationException($"Literal lookup did not identify an entry for '{part}' in '{directory}'.");
        }

        string[] exact = entryNames.Where(n => string.Equals(n, part, StringComparison.Ordinal)).ToArray();
        string[] matches = exact.Length > 0
            ? exact
            : entryNames.Where(n => string.Equals(n, part, StringComparison.OrdinalIgnoreCase)).ToArray();

        if (matches.Length != 1)
        {
            throw new InvalidOperationException($"No unambiguous directory entry for '{part}' in '{directory}'.");
        }

        return matches[0];
    }

    private static string NormalizeDriveLetter(string path)
    {
        if (path.Length >= 3 && path[0] is >= 'a' and <= 'z' && path[1] == ':' && (path[2] == '\\' || path[2] == '/'))
        {
            return char.ToUpperInvariant(path[0]) + path[1..];
        }

        return path;
    }

    private static void RemoveExistingItem(string fullPath)
    {
        FileInfo fileInfo = new(fullPath);
        if (fileInfo.LinkTarget is not null)
        {
            fileInfo.Delete();
            return;
        }

        DirectoryInfo dirInfo = new(fullPath);
        if (dirInfo.LinkTarget is not null)
        {
            dirInfo.Delete();
            return;
        }

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
        else if (Directory.Exists(fullPath))
        {
            Directory.Delete(fullPath, recursive: true);
        }
    }

    private static void ValidateTarget(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            throw new DscResourceInputException("Property 'target' must be a non-empty filesystem path.");
        }

        if (target.IndexOf('\0') >= 0)
        {
            throw new DscResourceInputException("Property 'target' contains an invalid NUL character.");
        }
    }
}