using System.Text.Json;
using System.Text.Json.Nodes;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class DevToolsConfigHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-devtools-tests-" + Guid.NewGuid().ToString("N"));

    public DevToolsConfigHandlerTests()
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

    private static DscResourceContext CreateContext(string resourceType, bool whatIf = false) =>
        new(
            resourceType,
            whatIf ? DscExecutionKind.WhatIf : DscExecutionKind.Actual,
            (_, _, _) => Task.CompletedTask,
            (_, _, _) => Task.CompletedTask);

    private static JsonElement ToElement<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.SerializeToElement(value, typeInfo);

    [Fact]
    public async Task ClaudeMcpServers_ReadsClaudeJsonDirectly_NormalizesNamesAndConfigs_AndReplacesDriftedServer()
    {
        string sourceFile = Path.Combine(_root, "mcp-servers.json");
        string claudeConfig = Path.Combine(_root, ".claude.json");

        File.WriteAllText(sourceFile, """
            {
              "servers": {
                "Microsoft Learn": { "command": "npx", "args": [] },
                "Azure  DevOps": { "type": "http", "url": "https://example.invalid/mcp" },
                "gamma": { "type": "http", "url": "https://new.invalid/mcp" }
              }
            }
            """);

        // Microsoft-Learn matches after name + config normalization; Azure-DevOps has drifted URL; gamma is absent.
        File.WriteAllText(claudeConfig, """
            {
              "mcpServers": {
                "Microsoft-Learn": { "type": "stdio", "command": "npx" },
                "Azure-DevOps": { "url": "https://old.invalid/mcp", "type": "http" }
              }
            }
            """);

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("claude", "/usr/bin/claude")
            .EnqueueResult(0, "Removed Azure-DevOps\n")
            .EnqueueResult(0, "Added Azure-DevOps\n")
            .EnqueueResult(0, "Added gamma\n");

        ClaudeMcpServersHandler handler = new(runner);
        JsonElement input = ToElement(
            new ClaudeMcpServersProperties { SourceFile = sourceFile, ClaudeConfigPath = claudeConfig },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersProperties);

        // Test reads ~/.claude.json directly without invoking 'claude mcp list'
        DscTestResponse test = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(test.InDesiredState);
        Assert.Equal(["inSync"], test.DifferingProperties);
        Assert.Empty(runner.Invocations);

        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("inSync").GetBoolean());
        Assert.Equal(["inSync"], set.ChangedProperties);

        // Only Azure-DevOps (remove + add-json) and gamma (add-json) should be invoked; Microsoft-Learn was already in sync!
        Assert.Equal(3, runner.Invocations.Count);
        Assert.Equal(["mcp", "remove", "Azure-DevOps", "--scope", "user"], runner.Invocations[0].Arguments);
        Assert.Equal("add-json", runner.Invocations[1].Arguments[1]);
        Assert.Equal("Azure-DevOps", runner.Invocations[1].Arguments[2]);
        Assert.Equal("add-json", runner.Invocations[2].Arguments[1]);
        Assert.Equal("gamma", runner.Invocations[2].Arguments[2]);
    }

    [Fact]
    public async Task ClaudeMcpServers_NormalizedNameCollision_ThrowsFormatException()
    {
        string sourceFile = Path.Combine(_root, "mcp-collision.json");
        File.WriteAllText(sourceFile, """
            {
              "servers": {
                "My Server": { "command": "npx" },
                "My-Server": { "command": "node" }
              }
            }
            """);

        ClaudeMcpServersHandler handler = new(new FakeProcessRunner());
        JsonElement input = ToElement(
            new ClaudeMcpServersProperties { SourceFile = sourceFile, ClaudeConfigPath = Path.Combine(_root, "empty.json") },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersProperties);

        await Assert.ThrowsAsync<FormatException>(
            () => handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ClaudeMcpServers_MissingCli_TestFalseWhenAbsent_SetThrows()
    {
        string sourceFile = Path.Combine(_root, "mcp-missing-cli.json");
        File.WriteAllText(sourceFile, """{"servers":{"demo":{"command":"node"}}}""");

        ClaudeMcpServersHandler handler = new(new FakeProcessRunner());
        JsonElement input = ToElement(
            new ClaudeMcpServersProperties { SourceFile = sourceFile, ClaudeConfigPath = Path.Combine(_root, "missing.json") },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersProperties);

        DscTestResponse test = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(test.InDesiredState);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task VsCodeUserProfile_CreatesStorageEntryDirsAndSymlinks_PreservingUnrelatedData()
    {
        string sourceDir = Path.Combine(_root, "vscode-src");
        string userDataDir = Path.Combine(_root, "vscode-user");
        Directory.CreateDirectory(sourceDir);
        File.WriteAllText(Path.Combine(sourceDir, "settings.json"), "{}");
        File.WriteAllText(Path.Combine(sourceDir, "keybindings.json"), "[]");
        File.WriteAllText(Path.Combine(sourceDir, "extensions.json"), "[]");

        string storagePath = Path.Combine(userDataDir, "globalStorage", "storage.json");
        Directory.CreateDirectory(Path.GetDirectoryName(storagePath)!);
        File.WriteAllText(storagePath, """{"theme":"dark","userDataProfiles":[{"location":"existing1","name":"Other"}]}""");

        VsCodeUserProfileHandler handler = new();
        JsonElement input = ToElement(
            new VsCodeUserProfileProperties { Name = "Work", SourceDir = sourceDir, UserDataDir = userDataDir },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileProperties);

        DscTestResponse before = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(before.InDesiredState);

        // What-If must not touch storage.json or create profile dir
        DscSetResponse dryRun = await handler.SetAsync(input, CreateContext(handler.ResourceType, whatIf: true), TestContext.Current.CancellationToken);
        Assert.True(dryRun.AfterState.GetProperty("configured").GetBoolean());
        Assert.False(Directory.Exists(Path.Combine(userDataDir, "profiles")));

        // Actual Set
        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        string? location = set.AfterState.GetProperty("location").GetString();
        Assert.False(string.IsNullOrWhiteSpace(location));
        Assert.Equal(8, location!.Length);

        // Unrelated properties and profiles preserved
        JsonObject storageDoc = JsonNode.Parse(File.ReadAllText(storagePath))!.AsObject();
        Assert.Equal("dark", storageDoc["theme"]!.GetValue<string>());
        Assert.Equal(2, storageDoc["userDataProfiles"]!.AsArray().Count);

        // Test and second Set are idempotent
        DscTestResponse after = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(after.InDesiredState);

        DscSetResponse idempotent = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Empty(idempotent.ChangedProperties!);

        // Explicit location colliding with another profile throws
        JsonElement collisionInput = ToElement(
            new VsCodeUserProfileProperties { Name = "Work", SourceDir = sourceDir, UserDataDir = userDataDir, Location = "existing1" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileProperties);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.SetAsync(collisionInput, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EdgeLocalStateFlags_OrderInsensitiveComparison_AndPreservesOtherKeys()
    {
        string flagsFile = Path.Combine(_root, "edge-flags.json");
        string localState = Path.Combine(_root, "Local State");

        File.WriteAllText(flagsFile, """["flag-b@1","flag-a@2","flag-b@1"]""");
        File.WriteAllText(localState, """{"profile":{"info_cache":{}},"browser":{"last_redirect_origin":"x"}}""");

        EdgeLocalStateFlagsHandler handler = new();
        JsonElement input = ToElement(
            new EdgeLocalStateFlagsProperties { LocalStatePath = localState, FlagsFile = flagsFile },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsProperties);

        DscTestResponse before = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(before.InDesiredState);

        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("inSync").GetBoolean());
        Assert.Equal(["inSync"], set.ChangedProperties);

        // Verify unrelated keys preserved and UTF-8 without BOM
        byte[] rawBytes = File.ReadAllBytes(localState);
        Assert.False(rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF);
        JsonObject doc = JsonNode.Parse(File.ReadAllText(localState))!.AsObject();
        Assert.Equal("x", doc["browser"]!["last_redirect_origin"]!.GetValue<string>());
        Assert.Equal(2, doc["browser"]!["enabled_labs_experiments"]!.AsArray().Count);

        // Reversed order in Local State is still compliant
        File.WriteAllText(localState, """{"browser":{"enabled_labs_experiments":["flag-a@2","flag-b@1"]}}""");
        DscTestResponse reordered = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(reordered.InDesiredState);
    }

    [Fact]
    public async Task NpmUserConfig_CreatesUpdatesPreservesUnrelatedLines_AndRejectsDirectory()
    {
        string npmrc = Path.Combine(_root, ".npmrc");
        File.WriteAllText(npmrc, "save-exact=true\r\nregistry=https://old.invalid/\r\n");

        NpmUserConfigHandler handler = new();
        JsonElement input = ToElement(
            new NpmUserConfigProperties
            {
                Path = npmrc,
                Registry = "https://registry.npmjs.org/",
                AuthLines =
                [
                    "  @contoso:registry=https://pkgs.example.invalid/npm/registry/  ",
                    "//pkgs.example.invalid/npm/registry/:_authToken=${NPM_TOKEN}",
                    "@contoso:registry=https://pkgs.example.invalid/npm/registry/",
                ],
            },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigProperties);

        DscTestResponse before = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(before.InDesiredState);

        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("inSync").GetBoolean());
        Assert.Equal(["inSync"], set.ChangedProperties);

        string updated = File.ReadAllText(npmrc);
        Assert.Contains("save-exact=true\r\n", updated);
        Assert.Contains("registry=https://registry.npmjs.org/\r\n", updated);
        Assert.Contains("@contoso:registry=https://pkgs.example.invalid/npm/registry/\r\n", updated);
        Assert.Contains("//pkgs.example.invalid/npm/registry/:_authToken=${NPM_TOKEN}\r\n", updated);

        DscTestResponse after = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(after.InDesiredState);

        DscSetResponse idempotent = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Empty(idempotent.ChangedProperties!);

        string dirPath = Path.Combine(_root, "not-a-file");
        Directory.CreateDirectory(dirPath);
        await Assert.ThrowsAsync<IOException>(
            () => handler.SetAsync(
                ToElement(
                    new NpmUserConfigProperties { Path = dirPath, Registry = "https://registry.npmjs.org/" },
                    ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigProperties),
                CreateContext(handler.ResourceType),
                TestContext.Current.CancellationToken));
    }
}