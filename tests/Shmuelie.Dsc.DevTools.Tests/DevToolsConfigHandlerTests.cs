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
    public async Task ClaudeMcpServers_NormalizesImplicitStdioAndEmptyArgs_AndReplacesDriftedServer()
    {
        string sourceFile = Path.Combine(_root, "mcp-servers.json");
        string claudeConfig = Path.Combine(_root, ".claude.json");

        File.WriteAllText(sourceFile, """
            {
              "servers": {
                "alpha": { "command": "npx", "args": [] },
                "beta": { "type": "http", "url": "https://example.invalid/mcp" }
              }
            }
            """);

        // alpha matches after normalization (implicit stdio + empty args omitted), beta has drifted URL
        File.WriteAllText(claudeConfig, """
            {
              "mcpServers": {
                "alpha": { "type": "stdio", "command": "npx" },
                "beta": { "url": "https://old.invalid/mcp", "type": "http" }
              }
            }
            """);

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("claude", "/usr/bin/claude")
            .EnqueueResult(0, "alpha: npx\nbeta: https://old.invalid/mcp\n") // Test
            .EnqueueResult(0, "alpha: npx\nbeta: https://old.invalid/mcp\n") // Set -> before Get
            .EnqueueResult(0, "alpha: npx\nbeta: https://old.invalid/mcp\n") // Set -> QueryListed
            .EnqueueResult(0, "Removed beta\n") // remove beta
            .EnqueueResult(0, "Added beta\n");  // add-json beta

        ClaudeMcpServersHandler handler = new(runner);
        JsonElement input = ToElement(
            new ClaudeMcpServersProperties { SourceFile = sourceFile, ClaudeConfigPath = claudeConfig },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersProperties);

        DscTestResponse test = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(test.InDesiredState);
        Assert.Equal(["inSync"], test.DifferingProperties);

        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("inSync").GetBoolean());
        Assert.Equal(["inSync"], set.ChangedProperties);

        // Only beta should be removed and re-added; alpha was normalized-equal!
        Assert.Equal(["mcp", "remove", "beta", "--scope", "user"], runner.Invocations[3].Arguments);
        Assert.Equal("add-json", runner.Invocations[4].Arguments[1]);
        Assert.Equal("beta", runner.Invocations[4].Arguments[2]);
    }

    [Fact]
    public async Task ClaudeMcpServers_MissingCli_TestFalse_SetThrows()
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