using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.FileSystem;

namespace Shmuelie.Dsc.Tools.FileSystem.Handlers;

internal sealed class DirectoryResourceHandler : DscResourceHandlerBase<DirectoryProperties>
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "Directory",
          "description": "Ensures a filesystem directory exists or is absent.",
          "type": "object",
          "required": ["path"],
          "properties": {
            "path": {
              "type": "string",
              "minLength": 1,
              "description": "Filesystem path of the directory."
            },
            "ensure": {
              "type": "boolean",
              "default": true,
              "description": "True to ensure the directory exists; false to ensure it is absent."
            },
            "exists": {
              "type": "boolean",
              "readOnly": true,
              "description": "Reports whether the directory currently exists."
            }
          },
          "additionalProperties": false
        }
        """;

    public DirectoryResourceHandler()
        : base(ShmuelieFileSystemResourcesJsonSerializerContext.Default.DirectoryProperties)
    {
    }

    public override string ResourceType => DirectoryResource.ResourceType;

    public override string CommandName => "directory";

    public override string Description => "Ensures a filesystem directory exists or is absent.";

    public override IReadOnlyList<string> Tags => ["filesystem", "directory"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    protected override Task<DirectoryProperties> GetCoreAsync(
        DirectoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string resolved = ResolvePath(desired.Path, "path");
        bool exists = Directory.Exists(resolved);
        return Task.FromResult(new DirectoryProperties
        {
            Path = desired.Path,
            Ensure = desired.Ensure ?? true,
            Exists = exists
        });
    }

    protected override async Task<DscResourceTestResult<DirectoryProperties>> TestCoreAsync(
        DirectoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string resolved = ResolvePath(desired.Path, "path");
        bool want = desired.Ensure ?? true;
        bool dirExists = Directory.Exists(resolved);
        bool fileExists = File.Exists(resolved);

        DirectoryProperties actual = new()
        {
            Path = desired.Path,
            Ensure = want,
            Exists = dirExists
        };

        bool inDesiredState = want ? dirExists : (!dirExists && !fileExists);
        return await Task.FromResult(new DscResourceTestResult<DirectoryProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["ensure"])).ConfigureAwait(false);
    }

    protected override async Task<DscResourceSetResult<DirectoryProperties>> SetCoreAsync(
        DirectoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string resolved = ResolvePath(desired.Path, "path");
        bool want = desired.Ensure ?? true;
        bool dirExists = Directory.Exists(resolved);
        bool fileExists = File.Exists(resolved);

        DirectoryProperties before = new()
        {
            Path = desired.Path,
            Ensure = want,
            Exists = dirExists
        };

        if (want)
        {
            if (fileExists)
            {
                throw new InvalidOperationException($"Cannot create directory '{desired.Path}' because a file already exists at that path.");
            }

            if (dirExists)
            {
                return new DscResourceSetResult<DirectoryProperties>(before, before, []);
            }

            await context.TraceAsync(DscMessageLevel.Information, $"Creating directory '{resolved}'.", cancellationToken).ConfigureAwait(false);
            if (context.ExecutionType == DscExecutionKind.Actual)
            {
                Directory.CreateDirectory(resolved);
            }

            DirectoryProperties after = before with { Exists = true };
            return new DscResourceSetResult<DirectoryProperties>(before, after, ["ensure"]);
        }

        if (fileExists)
        {
            throw new InvalidOperationException($"Cannot remove directory '{desired.Path}' because the existing item is not a directory.");
        }

        if (!dirExists)
        {
            return new DscResourceSetResult<DirectoryProperties>(before, before, []);
        }

        await context.TraceAsync(DscMessageLevel.Information, $"Removing directory '{resolved}'.", cancellationToken).ConfigureAwait(false);
        if (context.ExecutionType == DscExecutionKind.Actual)
        {
            Directory.Delete(resolved, recursive: true);
        }

        DirectoryProperties removedAfter = before with { Exists = false };
        return new DscResourceSetResult<DirectoryProperties>(before, removedAfter, ["ensure"]);
    }

    internal static string ResolvePath(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DscResourceInputException($"Property '{parameterName}' must be a non-empty filesystem path.");
        }

        if (value.IndexOf('\0') >= 0)
        {
            throw new DscResourceInputException($"Property '{parameterName}' contains an invalid NUL character.");
        }

        try
        {
            return Path.GetFullPath(value);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DscResourceInputException($"Property '{parameterName}' is not a valid filesystem path: {ex.Message}", ex);
        }
    }
}