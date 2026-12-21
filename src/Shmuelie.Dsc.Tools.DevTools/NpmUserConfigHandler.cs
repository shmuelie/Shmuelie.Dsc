using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed partial class NpmUserConfigHandler
    : DscResourceHandlerBase<NpmUserConfigProperties>
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "NpmUserConfig",
          "type": "object",
          "additionalProperties": false,
          "required": ["path", "registry"],
          "properties": {
            "path": {
              "type": "string",
              "minLength": 1,
              "description": "Path to the target .npmrc file."
            },
            "registry": {
              "type": "string",
              "minLength": 1,
              "description": "Default npm registry URL (written as registry=<registry>)."
            },
            "authLines": {
              "type": "array",
              "items": { "type": "string" },
              "description": "Optional additional required .npmrc lines (such as scoped registries or token references)."
            },
            "inSync": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether .npmrc contains the desired registry and all required auth lines."
            }
          }
        }
        """;

    public NpmUserConfigHandler()
        : base(ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigProperties)
    {
    }

    public override string ResourceType => NpmUserConfigResource.ResourceType;

    public override string CommandName => "npm-user-config";

    public override string Description => "Manage a user's .npmrc default registry and required feed/auth lines.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Npm", "Config"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal static List<string> NormalizeAuthLines(IReadOnlyList<string>? authLines)
    {
        List<string> result = [];
        if (authLines is null)
        {
            return result;
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string? line in authLines)
        {
            if (line is null)
            {
                continue;
            }

            if (line.IndexOfAny(['\r', '\n']) >= 0)
            {
                throw new DscResourceInputException("Property 'authLines' entries must not contain line breaks.");
            }

            string trimmed = line.Trim();
            if (trimmed.Length > 0 && seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }

    protected override Task<NpmUserConfigProperties> GetCoreAsync(
        NpmUserConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        (string desiredRegistry, List<string> requiredAuth) = ValidateInput(desired);
        bool inSync = EvaluateInSync(Path.GetFullPath(desired.Path), desiredRegistry, requiredAuth);

        return Task.FromResult(new NpmUserConfigProperties
        {
            Path = desired.Path,
            Registry = desired.Registry,
            AuthLines = desired.AuthLines,
            InSync = inSync,
        });
    }

    protected override async Task<DscResourceTestResult<NpmUserConfigProperties>> TestCoreAsync(
        NpmUserConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        NpmUserConfigProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.InSync == true;
        return new DscResourceTestResult<NpmUserConfigProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["inSync"]);
    }

    protected override async Task<DscResourceSetResult<NpmUserConfigProperties>> SetCoreAsync(
        NpmUserConfigProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        (string desiredRegistry, List<string> requiredAuth) = ValidateInput(desired);
        string resolvedPath = Path.GetFullPath(desired.Path);
        if (Directory.Exists(resolvedPath))
        {
            throw new IOException($"Cannot write .npmrc at '{desired.Path}' because a directory exists at that path.");
        }

        NpmUserConfigProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (before.InSync == true)
        {
            return new DscResourceSetResult<NpmUserConfigProperties>(before, before, []);
        }

        NpmUserConfigProperties after = new()
        {
            Path = desired.Path,
            Registry = desired.Registry,
            AuthLines = desired.AuthLines,
            InSync = true,
        };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<NpmUserConfigProperties>(before, after, ["inSync"]);
        }

        string[] existingLines = [];
        string newline = "\n";
        if (File.Exists(resolvedPath))
        {
            (existingLines, newline) = ReadTextLines(resolvedPath);
        }

        List<string> output = [];
        bool wroteRegistry = false;
        foreach (string line in existingLines)
        {
            if (RegistryLineRegex().IsMatch(line))
            {
                if (!wroteRegistry)
                {
                    output.Add($"registry={desiredRegistry}");
                    wroteRegistry = true;
                }

                continue;
            }

            output.Add(line);
        }

        if (!wroteRegistry)
        {
            output.Insert(0, $"registry={desiredRegistry}");
        }

        HashSet<string> presentLines = new(StringComparer.Ordinal);
        foreach (string line in output)
        {
            presentLines.Add(line.Trim());
        }

        foreach (string authLine in requiredAuth)
        {
            if (presentLines.Add(authLine))
            {
                output.Add(authLine);
            }
        }

        string content = string.Join(newline, output) + newline;
        DscFileUtilities.WriteAllTextUtf8NoBomAtomic(resolvedPath, content);

        return new DscResourceSetResult<NpmUserConfigProperties>(before, after, ["inSync"]);
    }

    private static bool EvaluateInSync(string resolvedPath, string desiredRegistry, List<string> requiredAuth)
    {
        if (!File.Exists(resolvedPath))
        {
            return false;
        }

        (string[] lines, _) = ReadTextLines(resolvedPath);
        bool foundRegistry = false;
        HashSet<string> presentLines = new(StringComparer.Ordinal);

        foreach (string line in lines)
        {
            presentLines.Add(line.Trim());
            Match match = RegistryLineRegex().Match(line);
            if (match.Success)
            {
                foundRegistry = true;
                if (!string.Equals(match.Groups[1].Value.Trim(), desiredRegistry, StringComparison.Ordinal))
                {
                    return false;
                }
            }
        }

        if (!foundRegistry)
        {
            return false;
        }

        foreach (string authLine in requiredAuth)
        {
            if (!presentLines.Contains(authLine))
            {
                return false;
            }
        }

        return true;
    }

    private static (string[] Lines, string NewLine) ReadTextLines(string path)
    {
        string text = File.ReadAllText(path);
        string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        if (text.Length == 0)
        {
            return ([], newline);
        }

        string normalized = text.Replace("\r\n", "\n");
        if (normalized.EndsWith('\n'))
        {
            normalized = normalized[..^1];
        }

        return (normalized.Split('\n'), newline);
    }

    private static (string Registry, List<string> AuthLines) ValidateInput(NpmUserConfigProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.Path))
        {
            throw new DscResourceInputException("Property 'path' is required and cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(desired.Registry))
        {
            throw new DscResourceInputException("Property 'registry' is required and cannot be empty.");
        }

        if (desired.Registry.IndexOfAny(['\r', '\n']) >= 0)
        {
            throw new DscResourceInputException("Property 'registry' must not contain line breaks.");
        }

        return (desired.Registry.Trim(), NormalizeAuthLines(desired.AuthLines));
    }

    [GeneratedRegex(@"^\s*registry\s*=\s*(.*)$")]
    private static partial Regex RegistryLineRegex();
}