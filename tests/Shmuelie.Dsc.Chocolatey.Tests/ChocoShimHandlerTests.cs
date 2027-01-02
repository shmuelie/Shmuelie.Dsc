using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;
using Shmuelie.Dsc.Tools.Chocolatey;

namespace Shmuelie.Dsc.Chocolatey.Tests;

public sealed class ChocoShimHandlerTests
{
    private const string Root = @"C:\Chocolatey";
    private const string Target = @"C:\Apps\demo.exe";
    private static readonly string Shim = Path.Combine(Root, "bin", "demo.exe");
    private static readonly string Shimgen = Path.Combine(Root, "tools", "shimgen.exe");
    private static readonly ChocoShimProperties Desired = new() { Name = "demo", TargetPath = Target, InstallDirectory = Root };

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, "--version")]
    [InlineData(true, "--profile \"work folder\" & literal")]
    public async Task Set_CreatesConsoleGuiAndCommandShims_AndVerifiesMetadata(bool gui, string? command)
    {
        Fixture fixture = new();
        ChocoShimProperties desired = Desired with { Gui = gui, Command = command };
        Result result = await fixture.RunAsync("set", desired);

        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.True(result.State!.Exist);
        Assert.Equal(Shim, result.State.ShimPath);
        Assert.Equal(Target, result.State.ResolvedTargetPath);
        Assert.Equal(gui, result.State.Gui);
        Assert.Equal(command ?? string.Empty, result.State.Command);
        Assert.Equal(["_exist"], result.Diff);
        List<string> expected = ["--output", Shim, "--path", Target];
        if (command is not null)
        {
            expected.AddRange(["--command", command]);
        }

        if (gui)
        {
            expected.Add("--gui");
        }

        Assert.Equal(expected, fixture.Runner.Calls[0].Arguments);
        Assert.Equal(Shimgen, fixture.Runner.Calls[0].Executable);
        Assert.Equal(["--shimgen-noop"], fixture.Runner.Calls[1].Arguments);
        Assert.True(fixture.Platform.FileExists(Shim));
    }

    [Fact]
    public async Task Set_CompliantShim_IsNoOpWithoutShimgenOrTargetOnDisk()
    {
        Fixture fixture = new(existing: true);
        fixture.Platform.Files.Remove(Shimgen);
        fixture.Platform.Files.Remove(Target);
        Result result = await fixture.RunAsync("set", Desired with { TargetPath = @"c:/apps/../Apps/DEMO.exe" });

        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.Empty(result.Diff);
        Assert.Single(fixture.Runner.Calls);
        Assert.Equal(Shim, fixture.Runner.Calls[0].Executable);
        Assert.Empty(fixture.Platform.Deleted);
    }

    [Theory]
    [InlineData("targetPath")]
    [InlineData("gui")]
    [InlineData("command")]
    public async Task TestAndSet_DetectAndRepairInspectableDrift(string property)
    {
        Fixture fixture = new(existing: true);
        fixture.Runner.ActualTarget = property == "targetPath" ? @"C:\Apps\old.exe" : Target;
        fixture.Runner.ActualGui = property == "gui";
        fixture.Runner.ActualCommand = property == "command" ? "--old" : string.Empty;

        Result test = await fixture.RunAsync("test", Desired);
        Assert.Equal(DscHostExitCodes.Success, test.Exit);
        Assert.Equal([property], test.Diff);

        Result set = await fixture.RunAsync("set", Desired);
        Assert.Equal(DscHostExitCodes.Success, set.Exit);
        Assert.Equal([property], set.Diff);
        Assert.Equal(Target, set.State!.ResolvedTargetPath);
        Assert.False(set.State.Gui);
        Assert.Equal(string.Empty, set.State.Command);
        Assert.Single(fixture.Runner.Calls, call => call.Executable == Shimgen);

        Result after = await fixture.RunAsync("test", Desired);
        Assert.Empty(after.Diff);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetAbsentAndDelete_RemoveOnlyTheSelectedShim_AndAreIdempotent(bool delete)
    {
        Fixture fixture = new(existing: true);
        string unrelated = Path.Combine(Root, "bin", "other.exe");
        fixture.Platform.Files.Add(unrelated);
        ChocoShimProperties input = Desired with { TargetPath = null, Exist = delete ? null : false };
        Result result = await fixture.RunAsync(delete ? "delete" : "set", input);

        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.False(fixture.Platform.FileExists(Shim));
        Assert.Equal([Shim], fixture.Platform.Deleted);
        Assert.True(fixture.Platform.FileExists(unrelated));
        Assert.DoesNotContain(fixture.Runner.Calls, call => call.Executable == Shimgen);
        if (!delete)
        {
            Assert.False(result.State!.Exist);
            Assert.Equal(["_exist"], result.Diff);
        }

        Result repeated = await fixture.RunAsync(delete ? "delete" : "set", input);
        Assert.Equal(DscHostExitCodes.Success, repeated.Exit);
        Assert.Single(fixture.Platform.Deleted);
    }

    [Fact]
    public async Task Set_MissingShimgen_FailsClearlyWithoutMutation()
    {
        Fixture fixture = new();
        fixture.Platform.Files.Remove(Shimgen);
        Result result = await fixture.RunAsync("set", Desired);

        Assert.Equal(DscHostExitCodes.Error, result.Exit);
        Assert.Contains("shimgen.exe", result.Error);
        Assert.Contains(Shimgen, result.Error);
        Assert.Empty(fixture.Runner.Calls);
        Assert.False(fixture.Platform.FileExists(Shim));
    }

    [Fact]
    public async Task Set_MissingTargetExecutable_FailsClearlyWithoutMutation()
    {
        Fixture fixture = new();
        fixture.Platform.Files.Remove(Target);
        Result result = await fixture.RunAsync("set", Desired);

        Assert.Equal(DscHostExitCodes.Error, result.Exit);
        Assert.Contains("targetPath", result.Error);
        Assert.Contains(Target, result.Error);
        Assert.Empty(fixture.Runner.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TestAndSet_TargetRequiredForPresence_RejectMissingTarget(bool test)
    {
        Fixture fixture = new();
        Result result = await fixture.RunAsync(test ? "test" : "set", Desired with { TargetPath = null });

        Assert.Equal(DscHostExitCodes.InvalidInput, result.Exit);
        Assert.Contains("targetPath", result.Error);
        Assert.Empty(fixture.Runner.Calls);
    }

    [Theory]
    [InlineData("create")]
    [InlineData("update")]
    [InlineData("remove")]
    [InlineData("delete")]
    public async Task WhatIf_SimulatesEveryMutation_WithoutChangingFiles(string operation)
    {
        bool existing = operation != "create";
        Fixture fixture = new(existing);
        fixture.Runner.ActualTarget = @"C:\Apps\old.exe";
        bool remove = operation is "remove" or "delete";
        Result result = await fixture.RunAsync(
            operation == "delete" ? "delete" : "set",
            Desired with { Exist = !remove, Gui = true, Command = "--version" },
            whatIf: true);

        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.Equal(existing, fixture.Platform.FileExists(Shim));
        Assert.Empty(fixture.Platform.Deleted);
        Assert.DoesNotContain(fixture.Runner.Calls, call => call.Executable == Shimgen);
        if (operation != "delete")
        {
            Assert.Equal(!remove, result.State!.Exist);
            Assert.Equal(Shim, result.State.ShimPath);
            Assert.NotEmpty(result.Diff);
            if (!remove)
            {
                Assert.Equal(Target, result.State.ResolvedTargetPath);
                Assert.True(result.State.Gui);
                Assert.Equal("--version", result.State.Command);
            }
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-option")]
    [InlineData("demo.exe")]
    [InlineData("demo.EXE")]
    [InlineData(@"..\demo")]
    [InlineData("dir/demo")]
    [InlineData("demo\nnext")]
    [InlineData("demo\0")]
    [InlineData("demo:stream")]
    [InlineData("demo.")]
    [InlineData(" demo")]
    public async Task Get_InvalidNames_AreRejectedBeforeFilesystemOrProcessActions(string name)
    {
        Fixture fixture = new();
        Result result = await fixture.RunAsync("get", Desired with { Name = name });

        Assert.Equal(DscHostExitCodes.InvalidInput, result.Exit);
        Assert.Contains("name", result.Error);
        Assert.Empty(fixture.Runner.Calls);
        Assert.Empty(fixture.Platform.Deleted);
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"name":null}""")]
    [InlineData("""{"name":"demo","targetPath":"relative.exe"}""")]
    [InlineData("""{"name":"demo","targetPath":""}""")]
    [InlineData("""{"name":"demo","targetPath":"C:\\Apps\\demo.exe","installDirectory":"relative"}""")]
    [InlineData("""{"name":"demo","targetPath":"C:\\Apps\\demo.exe","command":"a\nb"}""")]
    public async Task Set_InvalidInput_IsRejected(string json)
    {
        Fixture fixture = new();
        Result result = await fixture.RunJsonAsync("set", json);
        Assert.Equal(DscHostExitCodes.InvalidInput, result.Exit);
        Assert.Empty(fixture.Runner.Calls);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("test")]
    [InlineData("set")]
    [InlineData("delete")]
    public async Task NonWindows_AllOperationsAreUnsupported(string operation)
    {
        Fixture fixture = new();
        fixture.Platform.IsWindows = false;
        Result result = await fixture.RunAsync(operation, Desired);

        Assert.Equal(DscHostExitCodes.Unsupported, result.Exit);
        Assert.Contains("Windows", result.Error);
        Assert.Empty(fixture.Runner.Calls);
        Assert.Empty(fixture.Platform.Deleted);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("failed")]
    [InlineData("unparseable")]
    [InlineData("throws")]
    public async Task GetTestAndSet_UnavailableMetadata_FallBackToExistenceWithoutInventingTarget(string mode)
    {
        Fixture fixture = new(existing: true);
        fixture.Runner.MetadataMode = mode;
        Result get = await fixture.RunAsync("get", Desired with { TargetPath = null });
        Assert.Equal(DscHostExitCodes.Success, get.Exit);
        Assert.True(get.State!.Exist);
        Assert.Equal(Shim, get.State.ShimPath);
        Assert.Null(get.State.ResolvedTargetPath);
        Assert.Null(get.State.TargetPath);
        Assert.Null(get.State.Gui);
        Assert.Null(get.State.Command);

        Result test = await fixture.RunAsync("test", Desired);
        Result set = await fixture.RunAsync("set", Desired);
        Assert.Equal(DscHostExitCodes.Success, test.Exit);
        Assert.Empty(test.Diff);
        Assert.Equal(DscHostExitCodes.Success, set.Exit);
        Assert.Empty(set.Diff);
        Assert.DoesNotContain(fixture.Runner.Calls, call => call.Executable == Shimgen);
    }

    [Fact]
    public async Task Test_PartialMetadata_ComparesOnlyInspectableFields()
    {
        Fixture fixture = new(existing: true);
        fixture.Runner.MetadataMode = "target-only";
        Result result = await fixture.RunAsync("test", Desired with { Gui = true, Command = "--unknown" });

        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.Empty(result.Diff);
        Assert.Equal(Target, result.State!.ResolvedTargetPath);
        Assert.Null(result.State.Gui);
        Assert.Null(result.State.Command);
    }

    [Fact]
    public async Task Test_ChocolateyNoopLogWithNonzeroExit_StillDetectsDrift()
    {
        Fixture fixture = new(existing: true);
        fixture.Runner.MetadataMode = "chocolatey-noop";
        fixture.Runner.ActualTarget = @"C:\Apps\old.exe";
        fixture.Runner.ActualGui = true;
        fixture.Runner.ActualCommand = "--old";

        Result result = await fixture.RunAsync("test", Desired);
        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.Equal(["targetPath", "gui", "command"], result.Diff);
        Assert.Equal(@"C:\Apps\old.exe", result.State!.ResolvedTargetPath);
        Assert.True(result.State.Gui);
        Assert.Equal("--old", result.State.Command);
    }

    [Theory]
    [InlineData("explicit", Root)]
    [InlineData("process", @"D:\ProcessChocolatey")]
    [InlineData("machine", @"D:\MachineChocolatey")]
    [InlineData("blank-process", @"D:\MachineChocolatey")]
    [InlineData("default", @"C:\ProgramData\chocolatey")]
    public async Task Get_ResolvesInstallRootInPrecedenceOrder(string mode, string expected)
    {
        Fixture fixture = new();
        if (mode is "explicit" or "process")
        {
            fixture.Platform.SetEnvironmentVariable("ChocolateyInstall", @"D:\ProcessChocolatey", EnvironmentVariableTarget.Process);
        }

        if (mode == "blank-process")
        {
            fixture.Platform.SetEnvironmentVariable("ChocolateyInstall", " ", EnvironmentVariableTarget.Process);
        }

        if (mode != "default")
        {
            fixture.Platform.SetEnvironmentVariable("ChocolateyInstall", @"D:\MachineChocolatey", EnvironmentVariableTarget.Machine);
        }

        Result result = await fixture.RunAsync("get", Desired with { InstallDirectory = mode == "explicit" ? Root : null, TargetPath = null });
        Assert.Equal(DscHostExitCodes.Success, result.Exit);
        Assert.Equal(expected, result.State!.InstallDirectory);
        Assert.Equal(Path.Combine(expected, "bin", "demo.exe"), result.State.ShimPath);
        Assert.False(result.State.Exist);
        Assert.Empty(fixture.Runner.Calls);
    }

    [Theory]
    [InlineData("failure")]
    [InlineData("missing-output")]
    [InlineData("wrong-metadata")]
    public async Task Set_GeneratorFailuresAndUnverifiedResults_Fail(string mode)
    {
        Fixture fixture = new();
        fixture.Runner.GenerationMode = mode;
        Result result = await fixture.RunAsync("set", Desired);

        Assert.Equal(DscHostExitCodes.Error, result.Exit);
        Assert.Contains(mode == "failure" ? "shimgen.exe failed" : "did not reach the desired state", result.Error);
        Assert.Single(fixture.Runner.Calls, call => call.Executable == Shimgen);
    }

    [Fact]
    public void ParseMetadata_HandlesQuotedPathsAnsiAndNumericGui()
    {
        (string? target, string? command, bool? gui) = ChocoShimHandler.ParseMetadata(
            "\u001b[32mTarget = \"C:\\Apps\\demo.exe\"\u001b[0m\r\nCommand: '--profile \"work folder\"'\r\nIsGui: 1");
        Assert.Equal(Target, target);
        Assert.Equal("--profile \"work folder\"", command);
        Assert.True(gui);
    }

    private sealed class Fixture
    {
        public Fixture(bool existing = false)
        {
            Platform.Files.UnionWith([Shimgen, Target]);
            if (existing)
            {
                Platform.Files.Add(Shim);
            }

            Runner = new FakeRunner(Platform);
            Host = ChocolateyHostFactory.Create(Platform, Runner);
        }

        public FakePlatform Platform { get; } = new();

        public FakeRunner Runner { get; }

        private DscResourceHost Host { get; }

        public Task<Result> RunAsync(string operation, ChocoShimProperties desired, bool whatIf = false) =>
            RunJsonAsync(operation, JsonSerializer.Serialize(desired, ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoShimProperties), whatIf);

        public async Task<Result> RunJsonAsync(string operation, string json, bool whatIf = false)
        {
            StringWriter output = new();
            StringWriter error = new();
            string[] arguments = whatIf ? ["choco-shim", operation, "--what-if"] : ["choco-shim", operation];
            int exit = await Host.RunAsync(arguments, new StringReader(json), output, error, TestContext.Current.CancellationToken);
            string[] lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            ChocoShimProperties? state = lines.Length == 0 ? null
                : JsonSerializer.Deserialize(lines[0], ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoShimProperties);
            string[] diff = lines.Length < 2 ? [] : JsonSerializer.Deserialize(lines[1], ShmuelieChocolateyResourcesJsonSerializerContext.Default.IReadOnlyListString)!.ToArray();
            string errorText = error.ToString();
            if (exit != DscHostExitCodes.Success)
            {
                using JsonDocument errorDocument = JsonDocument.Parse(errorText.Split('\n', StringSplitOptions.RemoveEmptyEntries)[^1]);
                errorText = errorDocument.RootElement.GetProperty("error").GetString()!;
            }

            return new Result(exit, state, diff, errorText);
        }
    }

    private sealed record Result(int Exit, ChocoShimProperties? State, string[] Diff, string Error);

    private sealed class FakePlatform : IChocolateyPlatform
    {
        private readonly Dictionary<(string, EnvironmentVariableTarget), string?> _environment = [];

        public bool IsWindows { get; set; } = true;

        public HashSet<string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<string> Deleted { get; } = [];

        public bool FileExists(string path) => Files.Contains(path);

        public void DeleteFile(string path)
        {
            Deleted.Add(path);
            Files.Remove(path);
        }

        public string? GetEnvironmentVariable(string name, EnvironmentVariableTarget target) => _environment.GetValueOrDefault((name, target));

        public void SetEnvironmentVariable(string name, string? value, EnvironmentVariableTarget target) => _environment[(name, target)] = value;
    }

    private sealed class FakeRunner(FakePlatform platform) : IDscToolProcessRunner
    {
        public List<(string Executable, string[] Arguments)> Calls { get; } = [];

        public string ActualTarget { get; set; } = Target;

        public string ActualCommand { get; set; } = string.Empty;

        public bool ActualGui { get; set; }

        public string MetadataMode { get; set; } = "normal";

        public string GenerationMode { get; set; } = "normal";

        public void RefreshProcessPath()
        {
        }

        public string? ResolveExecutable(string executableName) => null;

        public Task<DscToolProcessResult> RunAsync(
            string executablePath, IReadOnlyList<string> arguments, TimeSpan? timeout, CancellationToken cancellationToken)
        {
            Calls.Add((executablePath, [.. arguments]));
            if (executablePath == Shimgen)
            {
                if (GenerationMode == "failure")
                {
                    return Task.FromResult(new DscToolProcessResult(1, "", "failed generation", true));
                }

                if (GenerationMode != "missing-output")
                {
                    platform.Files.Add(Shim);
                }

                ActualTarget = GenerationMode == "wrong-metadata" ? @"C:\Apps\wrong.exe" : arguments[3];
                ActualCommand = arguments.Contains("--command") ? arguments[5] : string.Empty;
                ActualGui = arguments.Contains("--gui");
                return Task.FromResult(new DscToolProcessResult(0, "", "", true));
            }

            Assert.Equal(Shim, executablePath);
            Assert.Equal(["--shimgen-noop"], arguments);
            if (MetadataMode == "throws")
            {
                throw new IOException("Metadata unavailable");
            }

            string metadata = $"Target: {ActualTarget}\nCommand: {ActualCommand}\nIsGui: {ActualGui}";
            return Task.FromResult(MetadataMode switch
            {
                "missing" => new DscToolProcessResult(-1, "", "", false),
                "failed" => new DscToolProcessResult(1, "", "unsupported", true),
                "unparseable" => new DscToolProcessResult(0, "No usable metadata", "", true),
                "target-only" => new DscToolProcessResult(0, $"Target: {ActualTarget}", "", true),
                "chocolatey-noop" => new DscToolProcessResult(-1, "",
                    $"[shim]: Set up Shim to run with the following parameters:\r\n  path to executable: {ActualTarget}\r\n  working directory: C:\\Apps\r\n  is gui? {ActualGui}\r\n  wait for exit? False\r\n  command (optional): {ActualCommand}\r\n[shim]: Arguments are '--old'", true),
                _ => new DscToolProcessResult(0, metadata, "", true),
            });
        }
    }
}