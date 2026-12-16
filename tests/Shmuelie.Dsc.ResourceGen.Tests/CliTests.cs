using System.Text.Json;
using Shmuelie.Dsc.ResourceGen.Discovery;
using Shmuelie.Dsc.ResourceGen.Models;

namespace Shmuelie.Dsc.ResourceGen.Tests;

public sealed class CliTests
{
    private const string SampleSchema = """
        {
          "$schema": "http://json-schema.org/draft-07/schema#",
          "type": "object",
          "required": ["id"],
          "properties": {
            "id": { "type": "string", "description": "Package id" },
            "version": { "type": "string" }
          }
        }
        """;

    [Fact]
    public void GeneratesCSharpToStdoutByDefaultAndFromStdin()
    {
        using StringReader stdin = new(SampleSchema);
        using StringWriter stdout = new();
        using StringWriter stderr = new();

        int exitCode = Program.Execute(
            ["generate", "-r", "Microsoft.WinGet/Package", "-s", "-", "--namespace", "MyApp.Dsc"],
            stdin,
            stdout,
            stderr);

        Assert.Equal(0, exitCode);
        string output = stdout.ToString();
        Assert.Contains("namespace MyApp.Dsc.WinGet;", output, StringComparison.Ordinal);
        Assert.Contains("public sealed record PackageResource : DscConfigurationResourceBase", output, StringComparison.Ordinal);
        Assert.DoesNotContain("public sealed partial class", output, StringComparison.Ordinal);
        Assert.Equal(string.Empty, stderr.ToString());
    }

    [Fact]
    public void GeneratesStructuredJsonBundleToStdoutWhenRequested()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dsc-resgen-cli-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string schemaPath = Path.Combine(tempDir, "pkg.json");
            File.WriteAllText(schemaPath, SampleSchema);

            using StringReader stdin = new(string.Empty);
            using StringWriter stdout = new();
            using StringWriter stderr = new();

            int exitCode = Program.Execute(
                [
                    "generate",
                    "-r", "Microsoft.WinGet/Package",
                    "-s", schemaPath,
                    "-o", "-",
                    "--output-format", "json",
                    "--context-name", "MyResourcesContext"
                ],
                stdin,
                stdout,
                stderr);

            Assert.Equal(0, exitCode);
            StdoutJsonBundle? bundle = JsonSerializer.Deserialize(stdout.ToString(), ResourceGenJsonContext.Default.StdoutJsonBundle);
            Assert.NotNull(bundle);
            Assert.Contains(bundle.Files, static f => f.RelativePath == "WinGet/PackageResource.cs");
            Assert.Contains(bundle.Files, static f => f.RelativePath == "WinGet/PackageProperties.cs");
            Assert.Contains(bundle.Files, static f => f.RelativePath == "MyResourcesContext.cs");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void BatchManifestGeneratesDirectoryFilesWithOverwriteAndDryRun()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dsc-resgen-batch-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string schemaPath = Path.Combine(tempDir, "echo.schema.json");
            File.WriteAllText(schemaPath, """
                {
                  "type": "object",
                  "required": ["output"],
                  "properties": {
                    "output": {}
                  }
                }
                """);

            string manifestPath = Path.Combine(tempDir, "manifest.json");
            File.WriteAllText(manifestPath, """
                {
                  "rootNamespace": "Batch.Dsc",
                  "contextName": "BatchDscContext",
                  "resources": [
                    {
                      "resourceType": "Microsoft.DSC.Debug/Echo",
                      "schemaPath": "echo.schema.json",
                      "className": "Echo"
                    }
                  ]
                }
                """);

            string outDir = Path.Combine(tempDir, "out");
            using StringReader stdin = new(string.Empty);
            using StringWriter dryStdout = new();
            using StringWriter dryStderr = new();

            int dryCode = Program.Execute(
                ["generate", "--manifest", manifestPath, "--output", outDir, "--dry-run"],
                stdin,
                dryStdout,
                dryStderr);
            Assert.Equal(0, dryCode);
            Assert.False(Directory.Exists(outDir));
            Assert.Contains("[dry-run] Would write", dryStderr.ToString(), StringComparison.Ordinal);

            using StringWriter realStdout = new();
            using StringWriter realStderr = new();
            int realCode = Program.Execute(
                ["generate", "--manifest", manifestPath, "--output", outDir],
                new StringReader(string.Empty),
                realStdout,
                realStderr);
            Assert.Equal(0, realCode);
            Assert.Equal(string.Empty, realStdout.ToString());
            Assert.True(File.Exists(Path.Combine(outDir, "Debug", "EchoResource.cs")));
            Assert.True(File.Exists(Path.Combine(outDir, "Debug", "EchoProperties.cs")));
            Assert.True(File.Exists(Path.Combine(outDir, "BatchDscContext.cs")));

            // Re-running without --overwrite must fail cleanly with non-zero exit code.
            using StringWriter conflictStderr = new();
            int conflictCode = Program.Execute(
                ["generate", "--manifest", manifestPath, "--output", outDir],
                new StringReader(string.Empty),
                new StringWriter(),
                conflictStderr);
            Assert.Equal(1, conflictCode);
            Assert.Contains("already exists", conflictStderr.ToString(), StringComparison.Ordinal);

            // Re-running with --overwrite succeeds.
            int overwriteCode = Program.Execute(
                ["generate", "--manifest", manifestPath, "--output", outDir, "--overwrite"],
                new StringReader(string.Empty),
                new StringWriter(),
                new StringWriter());
            Assert.Equal(0, overwriteCode);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void InvalidArgumentsReturnNonZeroAndKeepStdoutEmpty()
    {
        using StringWriter stdout = new();
        using StringWriter stderr = new();

        int exitCode = Program.Execute(["generate"], new StringReader(string.Empty), stdout, stderr);
        Assert.Equal(2, exitCode);
        Assert.Equal(string.Empty, stdout.ToString());
        Assert.Contains("Specify exactly one input source", stderr.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ParsesDscResourceListJsonAndJsonLines()
    {
        const string jsonl = """
            {"type":"Microsoft.Windows/Registry","kind":"resource"}
            {"type":"Microsoft.Windows/WindowsPowerShell","kind":"adapter"}
            """;
        List<DscResourceListEntry> parsedLines = DscCliRunner.ParseResourceList(jsonl);
        Assert.Equal(2, parsedLines.Count);
        Assert.Equal("Microsoft.Windows/Registry", parsedLines[0].Type);
        Assert.Equal("adapter", parsedLines[1].Kind);

        const string jsonArray = """
            [
              {"type":"Microsoft/OSInfo","kind":"resource"}
            ]
            """;
        List<DscResourceListEntry> parsedArray = DscCliRunner.ParseResourceList(jsonArray);
        Assert.Single(parsedArray);
        Assert.Equal("Microsoft/OSInfo", parsedArray[0].Type);
    }
}
