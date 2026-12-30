using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class NpmPackageHandlerTests
{
    private const string SampleListJson = """
        {
          "dependencies": {
            "typescript": { "version": "5.8.2" },
            "@libredsc/dsc-language-server": { "version": "1.2.3" }
          }
        }
        """;

    [Fact]
    public void MatchesVersion_SupportsExactCaretTildeAndWildcards()
    {
        Assert.True(NpmPackageHandler.MatchesVersion("1.2.3", "1.2.3"));
        Assert.True(NpmPackageHandler.MatchesVersion("1.2.3", "^1.0.0"));
        Assert.False(NpmPackageHandler.MatchesVersion("2.0.0", "^1.0.0"));
        Assert.True(NpmPackageHandler.MatchesVersion("1.2.9", "~1.2.3"));
        Assert.False(NpmPackageHandler.MatchesVersion("1.3.0", "~1.2.3"));
        Assert.True(NpmPackageHandler.MatchesVersion("1.2.5", "1.2.*"));
        Assert.True(NpmPackageHandler.MatchesVersion("1.9.0", "1.x"));
        Assert.False(NpmPackageHandler.MatchesVersion("2.0.0", "1.x"));
    }

    [Fact]
    public async Task GetTestSetDeleteExport_ScopedUnscopedPinnedRegistryWhatIf()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("npm", "/usr/bin/npm")
            .WithCommand("npm.cmd", "/usr/bin/npm")
            // 1. Test absent scoped package (npm list returns exit 1 with empty dependencies)
            .EnqueueResult(1, """{"dependencies":{}}""")
            // 2. WhatIf set (calls Test -> Get)
            .EnqueueResult(0, """{"dependencies":{}}""")
            // 3. Actual set with custom registry & pinned version
            .EnqueueResult(0, """{"dependencies":{}}""")
            .EnqueueResult(0, "added 1 package\n")
            .EnqueueResult(0, SampleListJson)
            // 4. Idempotent test (unpinned)
            .EnqueueResult(0, SampleListJson)
            // 5. Export
            .EnqueueResult(0, SampleListJson)
            // 6. Delete
            .EnqueueResult(0, SampleListJson)
            .EnqueueResult(0, "removed 1 package\n");

        DscResourceHost host = DevToolsHostFactory.Create(runner);
        NpmPackageProperties desired = new()
        {
            Name = "@libredsc/dsc-language-server",
            Version = "1.2.3",
            Registry = "https://registry.npmjs.org/",
        };
        string payload = JsonSerializer.Serialize(desired, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageProperties);

        // Test absent
        StringWriter testOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package", "test"], new StringReader(payload), testOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"_exist\":false", testOut.ToString(), StringComparison.Ordinal);

        // WhatIf set does not invoke install
        int beforeWhatIfCount = runner.Invocations.Count;
        StringWriter whatIfOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package", "set", "--what-if"], new StringReader(payload), whatIfOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(beforeWhatIfCount + 1, runner.Invocations.Count);
        Assert.Contains("\"installedVersion\":\"1.2.3\"", whatIfOut.ToString(), StringComparison.Ordinal);

        // Actual set invokes npm install -g --registry <url> <name>@<version>
        StringWriter setOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package", "set"], new StringReader(payload), setOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["install", "-g", "--registry", "https://registry.npmjs.org/", "@libredsc/dsc-language-server@1.2.3"]));

        // Unpinned test passes for any installed version
        string unpinnedPayload = JsonSerializer.Serialize(new NpmPackageProperties { Name = "typescript" }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageProperties);
        StringWriter unpinnedOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package", "test"], new StringReader(unpinnedPayload), unpinnedOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", unpinnedOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // Export returns both packages
        StringWriter exportOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package", "export"], TextReader.Null, exportOut, new StringWriter(), TestContext.Current.CancellationToken));
        string exportText = exportOut.ToString();
        Assert.Contains("@libredsc/dsc-language-server", exportText, StringComparison.Ordinal);
        Assert.Contains("typescript", exportText, StringComparison.Ordinal);

        // Delete invokes npm uninstall -g
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package", "delete"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["uninstall", "-g", "@libredsc/dsc-language-server"]));
    }

    [Fact]
    public async Task MissingNpm_GetReportsAbsent_SetFailsClosed()
    {
        FakeProcessRunner runner = new();
        DscResourceHost host = DevToolsHostFactory.Create(runner);
        string payload = JsonSerializer.Serialize(new NpmPackageProperties { Name = "typescript" }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageProperties);

        StringWriter getOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["npm-package", "get"], new StringReader(payload), getOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"_exist\":false", getOut.ToString(), StringComparison.Ordinal);

        StringWriter setErr = new();
        Assert.Equal(DscHostExitCodes.Error, await host.RunAsync(["npm-package", "set"], new StringReader(payload), new StringWriter(), setErr, TestContext.Current.CancellationToken));
        Assert.Contains("npm", setErr.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RejectsOptionLikePackageName()
    {
        FakeProcessRunner runner = new FakeProcessRunner().WithCommand("npm", "/usr/bin/npm");
        DscResourceHost host = DevToolsHostFactory.Create(runner);
        string payload = """{"name":"--global"}""";

        Assert.Equal(DscHostExitCodes.InvalidInput, await host.RunAsync(["npm-package", "get"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
    }
}