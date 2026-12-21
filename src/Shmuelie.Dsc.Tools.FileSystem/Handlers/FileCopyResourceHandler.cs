using System.Globalization;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.FileSystem;

namespace Shmuelie.Dsc.Tools.FileSystem.Handlers;

internal sealed class FileCopyResourceHandler : DscResourceHandlerBase<FileCopyProperties>
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "FileCopy",
          "description": "Copies a file when missing or when its SHA-256 hash differs from source.",
          "type": "object",
          "required": ["destination", "source"],
          "properties": {
            "destination": {
              "type": "string",
              "minLength": 1,
              "description": "Target file path."
            },
            "source": {
              "type": "string",
              "minLength": 1,
              "description": "Source file path to copy from."
            },
            "backupExisting": {
              "type": "boolean",
              "default": false,
              "description": "Whether to move an existing drifted destination file to a timestamped backup before overwriting."
            },
            "inSync": {
              "type": "boolean",
              "readOnly": true,
              "description": "Reports whether the destination exists and matches the source SHA-256 hash."
            }
          },
          "additionalProperties": false
        }
        """;

    public FileCopyResourceHandler()
        : base(ShmuelieFileSystemResourcesJsonSerializerContext.Default.FileCopyProperties)
    {
    }

    public override string ResourceType => FileCopyResource.ResourceType;

    public override string CommandName => "file-copy";

    public override string Description => "Copies a file when missing or when its SHA-256 hash differs from source.";

    public override IReadOnlyList<string> Tags => ["filesystem", "file", "copy"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    protected override Task<FileCopyProperties> GetCoreAsync(
        FileCopyProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        bool inSync = IsInSync(desired, out _, out _);
        return Task.FromResult(new FileCopyProperties
        {
            Destination = desired.Destination,
            Source = desired.Source,
            BackupExisting = desired.BackupExisting ?? false,
            InSync = inSync
        });
    }

    protected override Task<DscResourceTestResult<FileCopyProperties>> TestCoreAsync(
        FileCopyProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        bool inSync = IsInSync(desired, out _, out _);
        FileCopyProperties actual = new()
        {
            Destination = desired.Destination,
            Source = desired.Source,
            BackupExisting = desired.BackupExisting ?? false,
            InSync = inSync
        };

        return Task.FromResult(new DscResourceTestResult<FileCopyProperties>(
            actual,
            inSync,
            inSync ? [] : ["inSync"]));
    }

    protected override async Task<DscResourceSetResult<FileCopyProperties>> SetCoreAsync(
        FileCopyProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        bool inSync = IsInSync(desired, out string src, out string dst);
        bool backupExisting = desired.BackupExisting ?? false;

        FileCopyProperties before = new()
        {
            Destination = desired.Destination,
            Source = desired.Source,
            BackupExisting = backupExisting,
            InSync = inSync
        };

        if (!File.Exists(src))
        {
            throw new FileNotFoundException($"Source file '{desired.Source}' does not exist or is not a file.", src);
        }

        if (Directory.Exists(dst))
        {
            throw new InvalidOperationException($"Cannot copy to '{desired.Destination}' because a directory exists at that path.");
        }

        if (inSync)
        {
            return new DscResourceSetResult<FileCopyProperties>(before, before, []);
        }

        if (File.Exists(dst) && backupExisting)
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
            string backupPath = $"{dst}.bak.{timestamp}";
            int suffix = 0;
            while (File.Exists(backupPath) || Directory.Exists(backupPath))
            {
                suffix++;
                backupPath = $"{dst}.bak.{timestamp}.{suffix.ToString(CultureInfo.InvariantCulture)}";
            }

            await context.TraceAsync(DscMessageLevel.Information, $"Backing up '{dst}' to '{backupPath}'.", cancellationToken).ConfigureAwait(false);
            if (context.ExecutionType == DscExecutionKind.Actual)
            {
                File.Move(dst, backupPath);
            }
        }

        await context.TraceAsync(DscMessageLevel.Information, $"Copying '{src}' to '{dst}'.", cancellationToken).ConfigureAwait(false);
        if (context.ExecutionType == DscExecutionKind.Actual)
        {
            string? parent = Path.GetDirectoryName(dst);
            if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.Copy(src, dst, overwrite: true);
        }

        FileCopyProperties after = before with { InSync = true };
        return new DscResourceSetResult<FileCopyProperties>(before, after, ["inSync"]);
    }

    private static bool IsInSync(FileCopyProperties desired, out string src, out string dst)
    {
        dst = DirectoryResourceHandler.ResolvePath(desired.Destination, "destination");
        src = DirectoryResourceHandler.ResolvePath(desired.Source, "source");

        if (!File.Exists(src) || !File.Exists(dst))
        {
            return false;
        }

        string srcHash = DscFileUtilities.ComputeSha256Hex(src);
        string dstHash = DscFileUtilities.ComputeSha256Hex(dst);
        return string.Equals(srcHash, dstHash, StringComparison.OrdinalIgnoreCase);
    }
}