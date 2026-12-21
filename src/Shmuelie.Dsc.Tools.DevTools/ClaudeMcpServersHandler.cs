using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed partial class ClaudeMcpServersHandler(IDscToolProcessRunner processRunner)
    : DscResourceHandlerBase<ClaudeMcpServersProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "ClaudeMcpServers",
          "type": "object",
          "additionalProperties": false,
          "required": ["sourceFile"],
          "properties": {
            "sourceFile": {
              "type": "string",
              "minLength": 1,
              "description": "Path to the shared MCP servers JSON file containing a top-level 'servers' object."
            },
            "claudeConfigPath": {
              "type": "string",
              "description": "Optional path override for Claude Code's user configuration file (defaults to ~/.claude.json)."
            },
            "inSync": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether all desired MCP servers are registered with matching normalized configuration."
            }
          }
        }
        """;

    private static readonly JsonSerializerOptions CompactRelaxedJson = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public override string ResourceType => ClaudeMcpServersResource.ResourceType;

    public override string CommandName => "claude-mcp-servers";

    public override string Description => "Synchronize MCP server definitions into Claude Code user scope.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Claude", "Mcp"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal static JsonObject NormalizeServerConfig(JsonObject serverConfig)
    {
        JsonObject normalized = new();
        bool hasType = false;
        bool hasCommand = false;
        bool hasUrl = false;

        foreach (KeyValuePair<string, JsonNode?> kvp in serverConfig)
        {
            if (string.Equals(kvp.Key, "args", StringComparison.Ordinal))
            {
                if (kvp.Value is null || (kvp.Value is JsonArray arr && arr.Count == 0))
                {
                    continue;
                }
            }

            if (string.Equals(kvp.Key, "type", StringComparison.Ordinal))
            {
                if (kvp.Value is null)
                {
                    continue;
                }

                hasType = true;
            }

            if (string.Equals(kvp.Key, "command", StringComparison.Ordinal))
            {
                hasCommand = true;
            }

            if (string.Equals(kvp.Key, "url", StringComparison.Ordinal))
            {
                hasUrl = true;
            }

            normalized[kvp.Key] = kvp.Value?.DeepClone();
        }

        if (!hasType && (hasCommand || !hasUrl))
        {
            normalized["type"] = "stdio";
        }

        return normalized;
    }

    internal static string NormalizeServerName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            throw new DscResourceInputException("MCP server name must not be empty.");
        }

        string normalized = WhitespaceRunRegex().Replace(rawName.Trim(), "-");
        DscToolProcessRunner.ValidateShellSafeArgument(normalized, "serverName");
        return normalized;
    }

    protected override Task<ClaudeMcpServersProperties> GetCoreAsync(
        ClaudeMcpServersProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        bool inSync = EvaluateInSync(desired);
        return Task.FromResult(new ClaudeMcpServersProperties
        {
            SourceFile = desired.SourceFile,
            ClaudeConfigPath = desired.ClaudeConfigPath,
            InSync = inSync,
        });
    }

    protected override async Task<DscResourceTestResult<ClaudeMcpServersProperties>> TestCoreAsync(
        ClaudeMcpServersProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ClaudeMcpServersProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.InSync == true;
        return new DscResourceTestResult<ClaudeMcpServersProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["inSync"]);
    }

    protected override async Task<DscResourceSetResult<ClaudeMcpServersProperties>> SetCoreAsync(
        ClaudeMcpServersProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string resolvedSource = Path.GetFullPath(desired.SourceFile);
        List<(string Name, JsonObject Config)>? desiredServers = LoadDesiredServers(resolvedSource, desired.SourceFile);
        if (desiredServers is null)
        {
            throw new FileNotFoundException($"MCP servers source file '{desired.SourceFile}' does not exist.", resolvedSource);
        }

        ClaudeMcpServersProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (before.InSync == true)
        {
            return new DscResourceSetResult<ClaudeMcpServersProperties>(before, before, []);
        }

        ClaudeMcpServersProperties after = new()
        {
            SourceFile = desired.SourceFile,
            ClaudeConfigPath = desired.ClaudeConfigPath,
            InSync = true,
        };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<ClaudeMcpServersProperties>(before, after, ["inSync"]);
        }

        string claude = DevToolsHostFactory.ResolveWithRefresh(processRunner, "claude")
            ?? throw new InvalidOperationException("claude CLI is not installed or not found on PATH.");

        Dictionary<string, JsonObject> registered = LoadRegisteredServers(desired.ClaudeConfigPath);

        foreach ((string name, JsonObject config) in desiredServers)
        {
            bool isRegistered = registered.TryGetValue(name, out JsonObject? actualConfig);
            JsonObject expectedNormalized = NormalizeServerConfig(config);
            bool isMatch = isRegistered
                && actualConfig is not null
                && DscFileUtilities.JsonNodeDeepEquals(expectedNormalized, NormalizeServerConfig(actualConfig));

            if (isMatch)
            {
                continue;
            }

            if (isRegistered)
            {
                DscToolProcessResult removeResult = await processRunner.RunAsync(
                    claude,
                    ["mcp", "remove", name, "--scope", "user"],
                    timeout: null,
                    cancellationToken).ConfigureAwait(false);

                if (!removeResult.Found || removeResult.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        $"Removing drifted Claude MCP server '{name}' failed (exit {removeResult.ExitCode}): {DevToolsHostFactory.CombineOutput(removeResult).Trim()}");
                }
            }

            string payloadJson = config.ToJsonString(CompactRelaxedJson);
            DscToolProcessResult addResult = await processRunner.RunAsync(
                claude,
                ["mcp", "add-json", name, payloadJson, "--scope", "user"],
                timeout: null,
                cancellationToken).ConfigureAwait(false);

            if (!addResult.Found || addResult.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"Adding Claude MCP server '{name}' failed (exit {addResult.ExitCode}): {DevToolsHostFactory.CombineOutput(addResult).Trim()}");
            }
        }

        return new DscResourceSetResult<ClaudeMcpServersProperties>(before, after, ["inSync"]);
    }

    private static bool EvaluateInSync(ClaudeMcpServersProperties desired)
    {
        string resolvedSource = Path.GetFullPath(desired.SourceFile);
        List<(string Name, JsonObject Config)>? desiredServers = LoadDesiredServers(resolvedSource, desired.SourceFile);
        if (desiredServers is null)
        {
            return false;
        }

        Dictionary<string, JsonObject> registered = LoadRegisteredServers(desired.ClaudeConfigPath);

        foreach ((string name, JsonObject config) in desiredServers)
        {
            if (!registered.TryGetValue(name, out JsonObject? actualConfig))
            {
                return false;
            }

            if (!DscFileUtilities.JsonNodeDeepEquals(NormalizeServerConfig(config), NormalizeServerConfig(actualConfig)))
            {
                return false;
            }
        }

        return true;
    }

    private static List<(string Name, JsonObject Config)>? LoadDesiredServers(string resolvedPath, string displayPath)
    {
        if (!File.Exists(resolvedPath))
        {
            return null;
        }

        string raw = File.ReadAllText(resolvedPath);
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new FormatException($"MCP servers source file '{displayPath}' is empty.");
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(raw);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"MCP servers source file '{displayPath}' contains invalid JSON: {ex.Message}", ex);
        }

        if (root is not JsonObject rootObj)
        {
            throw new FormatException($"MCP servers source file '{displayPath}' must contain a JSON object.");
        }

        if (rootObj["servers"] is not JsonObject serversObj)
        {
            throw new FormatException($"MCP servers source file '{displayPath}' must contain a 'servers' JSON object.");
        }

        List<(string Name, JsonObject Config)> result = [];
        HashSet<string> seenNames = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonNode?> kvp in serversObj)
        {
            if (string.IsNullOrWhiteSpace(kvp.Key))
            {
                throw new FormatException($"MCP server name in '{displayPath}' must not be empty.");
            }

            if (kvp.Value is not JsonObject serverObj)
            {
                throw new FormatException($"MCP server '{kvp.Key}' in '{displayPath}' must be a JSON object.");
            }

            string normalizedName = NormalizeServerName(kvp.Key);
            if (!seenNames.Add(normalizedName))
            {
                throw new FormatException(
                    $"MCP servers source file '{displayPath}' contains duplicate server entries after normalizing to '{normalizedName}'.");
            }

            result.Add((normalizedName, serverObj));
        }

        return result;
    }

    private static Dictionary<string, JsonObject> LoadRegisteredServers(string? claudeConfigPath)
    {
        string resolved = ResolveClaudeConfigPath(claudeConfigPath);
        Dictionary<string, JsonObject> configs = new(StringComparer.Ordinal);
        if (!File.Exists(resolved))
        {
            return configs;
        }

        string raw = File.ReadAllText(resolved);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return configs;
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(raw);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Claude config file '{resolved}' contains invalid JSON: {ex.Message}", ex);
        }

        if (root is not JsonObject rootObj)
        {
            throw new FormatException($"Claude config file '{resolved}' must contain a JSON object.");
        }

        if (rootObj["mcpServers"] is JsonObject mcpObj)
        {
            foreach (KeyValuePair<string, JsonNode?> kvp in mcpObj)
            {
                if (kvp.Value is JsonObject serverObj)
                {
                    configs[kvp.Key] = serverObj;
                }
            }
        }

        return configs;
    }

    private static string ResolveClaudeConfigPath(string? claudeConfigPath)
    {
        if (!string.IsNullOrWhiteSpace(claudeConfigPath))
        {
            return Path.GetFullPath(claudeConfigPath);
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".claude.json");
    }

    private static void ValidateInput(ClaudeMcpServersProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.SourceFile))
        {
            throw new DscResourceInputException("Property 'sourceFile' is required and cannot be empty.");
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRunRegex();
}