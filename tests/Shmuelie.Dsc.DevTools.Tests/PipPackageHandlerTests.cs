using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class PipPackageHandlerTests
{
    private const string SamplePipListJson = """
        [
          {"name": "PyYAML", "version": "6.0.2"},
          {"name": "typing_extensions", "version": "4.12.2"}
        ]
        """;

    [Fact]
    public void NormalizePep503Name_NormalizesSeparatorsAndCase()
    {
        Assert.Equal("typing-extensions", PipPackageHandler.NormalizePep503Name("typing_extensions"));
        Assert.Equal("zope-interface", PipPackageHandler.NormalizePep503Name("Zope.Interface"));
        Assert.Equal("foo-bar", PipPackageHandler.NormalizePep503Name("foo--_..BAR"));
    }

    [Fact]
    public async Task GetTestSetDeleteExport_Pep503PinnedIndexUrlWhatIf()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("python", "/usr/bin/python3")
            .WithCommand("python3", "/usr/bin/python3")
            // 1. Test PEP 503 match for typing-extensions vs typing_extensions
            .EnqueueResult(0, SamplePipListJson)
            // 2. Test version mismatch
            .EnqueueResult(0, SamplePipListJson)
            // 3. WhatIf set for absent package
            .EnqueueResult(0, SamplePipListJson)
            // 4. Actual set with pinned version & indexUrl
            .EnqueueResult(0, SamplePipListJson)
            .EnqueueResult(0, "Successfully installed requests-2.32.3\n")
            .EnqueueResult(0, """[{"name":"requests","version":"2.32.3"}]""")
            // 5. Export
            .EnqueueResult(0, SamplePipListJson)
            // 6. Removal via _exist: false
            .EnqueueResult(0, SamplePipListJson)
            .EnqueueResult(0, "Successfully uninstalled PyYAML-6.0.2\n")
            .EnqueueResult(0, """[{"name":"typing_extensions","version":"4.12.2"}]""");

        DscResourceHost host = DevToolsHostFactory.Create(runner);

        // PEP 503 unpinned match
        string pepPayload = JsonSerializer.Serialize(new PipPackageProperties { Name = "typing-extensions" }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageProperties);
        StringWriter pepOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package", "test"], new StringReader(pepPayload), pepOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", pepOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // Pinned version mismatch
        string mismatchPayload = JsonSerializer.Serialize(new PipPackageProperties { Name = "pyyaml", Version = "6.0.1" }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageProperties);
        StringWriter mismatchOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package", "test"], new StringReader(mismatchPayload), mismatchOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("[\"version\"]", mismatchOut.ToString(), StringComparison.Ordinal);

        // WhatIf install
        PipPackageProperties installProps = new()
        {
            Name = "requests",
            Version = "2.32.3",
            IndexUrl = "https://pypi.example.org/simple",
        };
        string installPayload = JsonSerializer.Serialize(installProps, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageProperties);
        int countBeforeWhatIf = runner.Invocations.Count;
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package", "set", "--what-if"], new StringReader(installPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(countBeforeWhatIf + 1, runner.Invocations.Count);

        // Actual install
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package", "set"], new StringReader(installPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["-m", "pip", "install", "--index-url", "https://pypi.example.org/simple", "requests==2.32.3"]));

        // Export
        StringWriter exportOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package", "export"], TextReader.Null, exportOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("PyYAML", exportOut.ToString(), StringComparison.Ordinal);
        Assert.Contains("typing_extensions", exportOut.ToString(), StringComparison.Ordinal);

        // Removal via _exist: false
        string removePayload = JsonSerializer.Serialize(new PipPackageProperties { Name = "pyyaml", Exist = false }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package", "set"], new StringReader(removePayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["-m", "pip", "uninstall", "-y", "pyyaml"]));
    }

    [Fact]
    public async Task MissingPythonOrPip_GetReportsAbsent_SetFailsClosed()
    {
        FakeProcessRunner noPython = new();
        DscResourceHost host = DevToolsHostFactory.Create(noPython);
        string payload = JsonSerializer.Serialize(new PipPackageProperties { Name = "requests" }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageProperties);

        StringWriter getOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["pip-package", "get"], new StringReader(payload), getOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"_exist\":false", getOut.ToString(), StringComparison.Ordinal);
        Assert.True(noPython.RefreshCount >= 1);

        Assert.Equal(DscHostExitCodes.Error, await host.RunAsync(["pip-package", "set"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));

        // Python present but pip module absent
        FakeProcessRunner noPip = new FakeProcessRunner()
            .WithCommand("python", "/usr/bin/python3")
            .WithCommand("python3", "/usr/bin/python3")
            .EnqueueResult(1, "", "/usr/bin/python3: No module named pip");
        DscResourceHost hostNoPip = DevToolsHostFactory.Create(noPip);
        StringWriter noPipOut = new();
        Assert.Equal(DscHostExitCodes.Success, await hostNoPip.RunAsync(["pip-package", "get"], new StringReader(payload), noPipOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"_exist\":false", noPipOut.ToString(), StringComparison.Ordinal);
    }
}