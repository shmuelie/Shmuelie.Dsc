using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class GitHubCliHandlerTests
{
    private static readonly DscResourceContext ActualContext = new(
        "test",
        DscExecutionKind.Actual,
        (_, _, _) => Task.CompletedTask,
        (_, _, _) => Task.CompletedTask);

    private static readonly DscResourceContext WhatIfContext = new(
        "test",
        DscExecutionKind.WhatIf,
        (_, _, _) => Task.CompletedTask,
        (_, _, _) => Task.CompletedTask);

    // -------------------------------------------------------------------------
    // GitHubCliConfig (#113)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GitHubCliConfig_GetTestSet_GlobalAndPerHost()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            .EnqueueResult(0, "https\n")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "ssh\n");

        GitHubCliConfigHandler handler = new(runner);
        JsonElement input = JsonSerializer.SerializeToElement(
            new GitHubCliConfigProperties { Key = "git_protocol", Value = "ssh", Host = "github.com" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigProperties);

        DscSetResponse setResult = await handler.SetAsync(input, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal("https", setResult.BeforeState.GetProperty("value").GetString());
        Assert.Equal("ssh", setResult.AfterState.GetProperty("value").GetString());
        Assert.Equal(["value"], setResult.ChangedProperties);

        Assert.Equal(3, runner.Invocations.Count);
        Assert.Equal(["config", "get", "git_protocol", "--host", "github.com"], runner.Invocations[0].Arguments);
        Assert.Equal(["config", "set", "git_protocol", "ssh", "--host", "github.com"], runner.Invocations[1].Arguments);
        Assert.Equal(["config", "get", "git_protocol", "--host", "github.com"], runner.Invocations[2].Arguments);
    }

    [Fact]
    public async Task GitHubCliConfig_WhatIf_AndCompliantNoOp()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            .EnqueueResult(0, "\n")
            .EnqueueResult(0, "code --wait\n");

        GitHubCliConfigHandler handler = new(runner);
        JsonElement input = JsonSerializer.SerializeToElement(
            new GitHubCliConfigProperties { Key = "editor", Value = "code --wait" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigProperties);

        DscSetResponse whatIf = await handler.SetAsync(input, WhatIfContext, TestContext.Current.CancellationToken);
        Assert.False(whatIf.BeforeState.GetProperty("_exist").GetBoolean());
        Assert.True(whatIf.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal("code --wait", whatIf.AfterState.GetProperty("value").GetString());
        Assert.Equal(["_exist", "value"], whatIf.ChangedProperties);
        Assert.Single(runner.Invocations);

        DscSetResponse noOp = await handler.SetAsync(input, ActualContext, TestContext.Current.CancellationToken);
        Assert.Empty(noOp.ChangedProperties!);
        Assert.Equal(2, runner.Invocations.Count);
    }

    [Fact]
    public async Task GitHubCliConfig_DeleteAndExistFalse_ClearsSetting()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            .EnqueueResult(0, "vim\n")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "\n")
            .EnqueueResult(0, "vim\n")
            .EnqueueResult(0, "");

        GitHubCliConfigHandler handler = new(runner);
        JsonElement clearInput = JsonSerializer.SerializeToElement(
            new GitHubCliConfigProperties { Key = "editor", Exist = false },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigProperties);

        DscSetResponse cleared = await handler.SetAsync(clearInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.True(cleared.BeforeState.GetProperty("_exist").GetBoolean());
        Assert.False(cleared.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal(["_exist"], cleared.ChangedProperties);
        Assert.Equal(["config", "set", "editor", ""], runner.Invocations[1].Arguments);

        await handler.DeleteAsync(clearInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal(["config", "set", "editor", ""], runner.Invocations[4].Arguments);
    }

    [Fact]
    public async Task GitHubCliConfig_Export_SupportsGlobalAndPartialHostFilter()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            .EnqueueResult(0, "git_protocol=https\neditor=\nprompt=enabled\n")
            .EnqueueResult(0, "git_protocol=ssh\n");

        IDscResourceHandler handler = new GitHubCliConfigHandler(runner);

        DscConfigurationDocument globalDoc = await handler.ExportAsync(null, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal(2, globalDoc.Resources.Count);
        Assert.Equal("git_protocol", globalDoc.Resources[0].Properties!.Value.GetProperty("key").GetString());
        Assert.Equal("https", globalDoc.Resources[0].Properties!.Value.GetProperty("value").GetString());
        Assert.Equal("prompt", globalDoc.Resources[1].Properties!.Value.GetProperty("key").GetString());

        using JsonDocument hostFilter = JsonDocument.Parse("""{"host":"ghe.example.com"}""");
        DscConfigurationDocument hostDoc = await handler.ExportAsync(hostFilter.RootElement, ActualContext, TestContext.Current.CancellationToken);
        Assert.Single(hostDoc.Resources);
        Assert.Equal("ghe.example.com", hostDoc.Resources[0].Properties!.Value.GetProperty("host").GetString());
        Assert.Equal(["config", "list", "--host", "ghe.example.com"], runner.Invocations[1].Arguments);
    }

    [Fact]
    public async Task GitHubCliConfig_MissingGh_ReportsAbsentOnGetAndThrowsOnSet()
    {
        FakeProcessRunner runner = new();
        GitHubCliConfigHandler handler = new(runner);
        JsonElement input = JsonSerializer.SerializeToElement(
            new GitHubCliConfigProperties { Key = "prompt", Value = "disabled" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigProperties);

        DscGetResponse get = await handler.GetAsync(input, ActualContext, TestContext.Current.CancellationToken);
        Assert.False(get.ActualState.GetProperty("_exist").GetBoolean());
        Assert.True(runner.RefreshCount >= 1);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.SetAsync(input, ActualContext, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GitHubCliConfig_RejectsInvalidInput()
    {
        GitHubCliConfigHandler handler = new(new FakeProcessRunner());

        JsonElement flagKey = JsonSerializer.SerializeToElement(
            new GitHubCliConfigProperties { Key = "--host", Value = "x" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigProperties);
        await Assert.ThrowsAsync<DscResourceInputException>(() =>
            handler.GetAsync(flagKey, ActualContext, TestContext.Current.CancellationToken));

        JsonElement missingValue = JsonSerializer.SerializeToElement(
            new GitHubCliConfigProperties { Key = "editor" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigProperties);
        await Assert.ThrowsAsync<DscResourceInputException>(() =>
            handler.TestAsync(missingValue, ActualContext, TestContext.Current.CancellationToken));
    }

    // -------------------------------------------------------------------------
    // GitHubCliExtension (#114)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GitHubCliExtension_InstallPinRepinAndRemove()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            // 1. Install absent with --pin
            .EnqueueResult(0, "")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "gh copilot\tgithub/gh-copilot\tv1.0.0\n")
            // 2. Re-pin when version differs (--pin + --force)
            .EnqueueResult(0, "gh copilot\tgithub/gh-copilot\tv1.0.0\n")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "gh copilot\tgithub/gh-copilot\tv1.1.1\n")
            // 3. Remove via _exist: false
            .EnqueueResult(0, "gh copilot\tgithub/gh-copilot\tv1.1.1\n")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "");

        GitHubCliExtensionHandler handler = new(runner);

        JsonElement installInput = JsonSerializer.SerializeToElement(
            new GitHubCliExtensionProperties { Repository = "github/gh-copilot", Pin = "v1.0.0" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliExtensionProperties);
        DscSetResponse installed = await handler.SetAsync(installInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.False(installed.BeforeState.GetProperty("_exist").GetBoolean());
        Assert.True(installed.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal("v1.0.0", installed.AfterState.GetProperty("version").GetString());
        Assert.Equal(["extension", "install", "github/gh-copilot", "--pin", "v1.0.0"], runner.Invocations[1].Arguments);

        JsonElement repinInput = JsonSerializer.SerializeToElement(
            new GitHubCliExtensionProperties { Repository = "github/gh-copilot", Pin = "v1.1.1" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliExtensionProperties);
        DscSetResponse repinned = await handler.SetAsync(repinInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal(["pin"], repinned.ChangedProperties);
        Assert.Equal("v1.1.1", repinned.AfterState.GetProperty("version").GetString());
        Assert.Equal(["extension", "install", "github/gh-copilot", "--pin", "v1.1.1", "--force"], runner.Invocations[4].Arguments);

        JsonElement removeInput = JsonSerializer.SerializeToElement(
            new GitHubCliExtensionProperties { Repository = "github/gh-copilot", Exist = false },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliExtensionProperties);
        DscSetResponse removed = await handler.SetAsync(removeInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.False(removed.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal(["extension", "remove", "copilot"], runner.Invocations[7].Arguments);
    }

    [Fact]
    public async Task GitHubCliExtension_ExportAndDelete_WorkAsExpected()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            .EnqueueResult(0, "\u001b[32mgh copilot\u001b[0m\tgithub/gh-copilot\tv1.1.1\ngh dash\tdlvh/gh-dash\tv4.10.0\n")
            .EnqueueResult(0, "gh dash\tdlvh/gh-dash\tv4.10.0\n")
            .EnqueueResult(0, "");

        GitHubCliExtensionHandler handler = new(runner);

        DscConfigurationDocument exported = await handler.ExportAsync(null, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal(2, exported.Resources.Count);
        Assert.Equal("github/gh-copilot", exported.Resources[0].Properties!.Value.GetProperty("repository").GetString());
        Assert.Equal("copilot", exported.Resources[0].Properties!.Value.GetProperty("name").GetString());
        Assert.Equal("v4.10.0", exported.Resources[1].Properties!.Value.GetProperty("version").GetString());

        JsonElement deleteInput = JsonSerializer.SerializeToElement(
            new GitHubCliExtensionProperties { Repository = "dlvh/gh-dash" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliExtensionProperties);
        await handler.DeleteAsync(deleteInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal(["extension", "remove", "dash"], runner.Invocations[2].Arguments);
    }

    // -------------------------------------------------------------------------
    // GitHubCliAlias (#115)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GitHubCliAlias_HandlesRegularSubcommandAndShellAliases()
    {
        string yaml = """
            co: pr checkout
            "issue mine": 'issue list --assignee "@me"'
            igrep: '!gh issue list --label="$1" | grep "$2"'
            """;

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("gh", "/usr/bin/gh")
            // 1. Compliant subcommand alias
            .EnqueueResult(0, yaml)
            // 2. Shell alias with leading `!` normalized without double-prefixing
            .EnqueueResult(0, yaml)
            // 3. Set new shell alias
            .EnqueueResult(0, yaml)
            .EnqueueResult(0, "")
            .EnqueueResult(0, yaml + "\nwhoami: '!gh api user --jq .login'\n")
            // 4. Delete alias
            .EnqueueResult(0, yaml)
            .EnqueueResult(0, "")
            // 5. Export
            .EnqueueResult(0, yaml);

        GitHubCliAliasHandler handler = new(runner);

        JsonElement subcommandInput = JsonSerializer.SerializeToElement(
            new GitHubCliAliasProperties { Name = "issue mine", Expansion = "issue list --assignee \"@me\"" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasProperties);
        DscTestResponse subTest = await handler.TestAsync(subcommandInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.True(subTest.InDesiredState);

        JsonElement bangShellInput = JsonSerializer.SerializeToElement(
            new GitHubCliAliasProperties { Name = "igrep", Expansion = "!gh issue list --label=\"$1\" | grep \"$2\"" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasProperties);
        DscTestResponse shellTest = await handler.TestAsync(bangShellInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.True(shellTest.InDesiredState);
        Assert.True(shellTest.ActualState.GetProperty("shell").GetBoolean());
        Assert.Equal("gh issue list --label=\"$1\" | grep \"$2\"", shellTest.ActualState.GetProperty("expansion").GetString());

        JsonElement newShellInput = JsonSerializer.SerializeToElement(
            new GitHubCliAliasProperties { Name = "whoami", Expansion = "gh api user --jq .login", Shell = true },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasProperties);
        DscSetResponse setResult = await handler.SetAsync(newShellInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.True(setResult.AfterState.GetProperty("_exist").GetBoolean());
        Assert.True(setResult.AfterState.GetProperty("shell").GetBoolean());
        Assert.Equal(["alias", "set", "whoami", "gh api user --jq .login", "--clobber", "--shell"], runner.Invocations[3].Arguments);

        JsonElement deleteInput = JsonSerializer.SerializeToElement(
            new GitHubCliAliasProperties { Name = "co" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasProperties);
        await handler.DeleteAsync(deleteInput, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal(["alias", "delete", "co"], runner.Invocations[6].Arguments);

        DscConfigurationDocument exported = await handler.ExportAsync(null, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal(3, exported.Resources.Count);
    }

    [Fact]
    public async Task GitHubCliAlias_RejectsMultilineExpansion()
    {
        GitHubCliAliasHandler handler = new(new FakeProcessRunner());
        JsonElement multiline = JsonSerializer.SerializeToElement(
            new GitHubCliAliasProperties { Name = "multi", Expansion = "echo one\necho two", Shell = true },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasProperties);

        await Assert.ThrowsAsync<DscResourceInputException>(() =>
            handler.TestAsync(multiline, ActualContext, TestContext.Current.CancellationToken));
    }

    // -------------------------------------------------------------------------
    // GitHubCliGitCredential (#116)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GitHubCliGitCredential_ConfiguresDefaultAndEnterpriseHosts()
    {
        const string ghHelper = "!'C:\\Program Files\\GitHub CLI\\gh.exe' auth git-credential";

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("git", "/usr/bin/git")
            .WithCommand("gh", "/usr/bin/gh")
            // 1. Default github.com missing -> set with gh auth setup-git --hostname github.com
            .EnqueueResult(1, "", "")
            .EnqueueResult(0, "")
            .EnqueueResult(0, $"\n{ghHelper}\n")
            .EnqueueResult(0, $"\n{ghHelper}\n")
            // 2. Enterprise host with force: true
            .EnqueueResult(1, "", "")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "\n!/usr/bin/gh auth git-credential\n");

        GitHubCliGitCredentialHandler handler = new(runner);

        JsonElement defaultHost = JsonSerializer.SerializeToElement(
            new GitHubCliGitCredentialProperties(),
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliGitCredentialProperties);
        DscSetResponse defaultSet = await handler.SetAsync(defaultHost, ActualContext, TestContext.Current.CancellationToken);
        Assert.False(defaultSet.BeforeState.GetProperty("_exist").GetBoolean());
        Assert.True(defaultSet.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal("github.com", defaultSet.AfterState.GetProperty("hostname").GetString());
        Assert.Equal(["auth", "setup-git", "--hostname", "github.com"], runner.Invocations[1].Arguments);

        JsonElement gheHost = JsonSerializer.SerializeToElement(
            new GitHubCliGitCredentialProperties { Hostname = "ghe.example.com", Force = true },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliGitCredentialProperties);
        DscSetResponse gheSet = await handler.SetAsync(gheHost, ActualContext, TestContext.Current.CancellationToken);
        Assert.True(gheSet.AfterState.GetProperty("_exist").GetBoolean());
        Assert.Equal(["auth", "setup-git", "--hostname", "ghe.example.com", "--force"], runner.Invocations[5].Arguments);
    }

    [Fact]
    public async Task GitHubCliGitCredential_DeletePreservesUnrelatedHelpersAndCleansEmptyReset()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("git", "/usr/bin/git")
            // Host 1: only empty reset + gh helper -> unsets both gh helper and empty reset
            .EnqueueResult(0, "\n!/usr/bin/gh auth git-credential\n")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "")
            // Host 2: unrelated manager + empty reset + gh helper -> unsets ONLY gh helper, keeps empty reset & manager
            .EnqueueResult(0, "\nmanager\n!/usr/bin/gh auth git-credential\n")
            .EnqueueResult(0, "");

        GitHubCliGitCredentialHandler handler = new(runner);

        JsonElement hostOnlyGh = JsonSerializer.SerializeToElement(
            new GitHubCliGitCredentialProperties { Hostname = "solo.example.com" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliGitCredentialProperties);
        await handler.DeleteAsync(hostOnlyGh, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal(3, runner.Invocations.Count);
        Assert.Equal(["config", "--global", "--unset-all", "credential.https://solo.example.com.helper", @"auth[[:space:]]+git-credential"], runner.Invocations[1].Arguments);
        Assert.Equal(["config", "--global", "--unset-all", "credential.https://solo.example.com.helper", "^$"], runner.Invocations[2].Arguments);

        JsonElement hostShared = JsonSerializer.SerializeToElement(
            new GitHubCliGitCredentialProperties { Hostname = "shared.example.com" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliGitCredentialProperties);
        await handler.DeleteAsync(hostShared, ActualContext, TestContext.Current.CancellationToken);
        Assert.Equal(5, runner.Invocations.Count);
        Assert.Equal(["config", "--global", "--unset-all", "credential.https://shared.example.com.helper", @"auth[[:space:]]+git-credential"], runner.Invocations[4].Arguments);
    }

    [Fact]
    public async Task GitHubCliGitCredential_Export_DeduplicatesGistAndIgnoresNonGhHelpers()
    {
        string regexpOutput = string.Join(
            '\n',
            "credential.https://github.com.helper ",
            @"credential.https://github.com.helper !'C:\Program Files\GitHub CLI\gh.exe' auth git-credential",
            "credential.https://gist.github.com.helper ",
            @"credential.https://gist.github.com.helper !'C:\Program Files\GitHub CLI\gh.exe' auth git-credential",
            "credential.https://ghe.example.com.helper !/usr/bin/gh auth git-credential",
            "credential.https://dev.azure.com.helper manager");

        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("git", "/usr/bin/git")
            .EnqueueResult(0, regexpOutput);

        GitHubCliGitCredentialHandler handler = new(runner);
        DscConfigurationDocument exported = await handler.ExportAsync(null, ActualContext, TestContext.Current.CancellationToken);

        Assert.Equal(2, exported.Resources.Count);
        Assert.Equal("github.com", exported.Resources[0].Properties!.Value.GetProperty("hostname").GetString());
        Assert.Equal("ghe.example.com", exported.Resources[1].Properties!.Value.GetProperty("hostname").GetString());
    }
}