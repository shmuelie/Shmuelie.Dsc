using System.Collections;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Shmuelie.Dsc.ResourceGen.Build.Tests;

public sealed class GenerateDscResourcesTaskTests
{
    [Fact]
    public void IncrementalBuildSkipsUpToDateReRunsOnEditAndPrunesRemovedSchemas()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dsc-msbuild-test-{Guid.NewGuid():N}");
        string outDir = Path.Combine(tempDir, "obj", "DscResourceGen");
        string stampFile = Path.Combine(outDir, "DscResourceGen.stamp.json");
        Directory.CreateDirectory(tempDir);

        try
        {
            string alphaPath = Path.Combine(tempDir, "alpha.schema.json");
            string betaPath = Path.Combine(tempDir, "beta.schema.json");
            File.WriteAllText(alphaPath, """{"type":"object","required":["id"],"properties":{"id":{"type":"string"}}}""");
            File.WriteAllText(betaPath, """{"type":"object","required":["flag"],"properties":{"flag":{"type":"boolean"}}}""");

            ITaskItem alphaItem = CreateSchemaItem(alphaPath, "Contoso.One/Alpha");
            ITaskItem betaItem = CreateSchemaItem(betaPath, "Contoso.Two/Beta");

            // 1. Initial build generates files
            GenerateDscResourcesTask first = CreateTask([alphaItem, betaItem], [], outDir, stampFile);
            Assert.True(first.Execute());
            Assert.True(first.DidGenerate);
            Assert.True(first.GeneratedFiles.Length >= 4);
            Assert.Contains(first.GeneratedFiles, static f => f.ItemSpec.EndsWith("AlphaResource.g.cs", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(first.GeneratedFiles, static f => f.ItemSpec.EndsWith("BetaResource.g.cs", StringComparison.OrdinalIgnoreCase));

            // 2. Second build with identical inputs skips regeneration
            GenerateDscResourcesTask second = CreateTask([alphaItem, betaItem], [], outDir, stampFile);
            Assert.True(second.Execute());
            Assert.False(second.DidGenerate);
            Assert.Equal(first.GeneratedFiles.Length, second.GeneratedFiles.Length);

            // 3. Editing schema triggers regeneration with new property
            File.WriteAllText(alphaPath, """{"type":"object","required":["id"],"properties":{"id":{"type":"string"},"label":{"type":"string"}}}""");
            GenerateDscResourcesTask third = CreateTask([alphaItem, betaItem], [], outDir, stampFile);
            Assert.True(third.Execute());
            Assert.True(third.DidGenerate);
            string alphaPropsPath = third.GeneratedFiles.Single(static f => f.ItemSpec.EndsWith("AlphaProperties.g.cs", StringComparison.OrdinalIgnoreCase)).ItemSpec;
            Assert.Contains("public string? Label { get; init; }", File.ReadAllText(alphaPropsPath), StringComparison.Ordinal);

            // 4. Removing Beta schema prunes stale Beta *.g.cs files
            GenerateDscResourcesTask fourth = CreateTask([alphaItem], [], outDir, stampFile);
            Assert.True(fourth.Execute());
            Assert.True(fourth.DidGenerate);
            Assert.DoesNotContain(fourth.GeneratedFiles, static f => f.ItemSpec.EndsWith("BetaResource.g.cs", StringComparison.OrdinalIgnoreCase));
            Assert.Empty(Directory.EnumerateFiles(outDir, "*Beta*.g.cs", SearchOption.AllDirectories));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void SupportsDscResourceManifestFilesDirectly()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dsc-msbuild-manifest-{Guid.NewGuid():N}");
        string outDir = Path.Combine(tempDir, "obj", "DscResourceGen");
        string stampFile = Path.Combine(outDir, "DscResourceGen.stamp.json");
        Directory.CreateDirectory(tempDir);

        try
        {
            string manifestPath = Path.Combine(tempDir, "thing.dsc.resource.json");
            File.WriteAllText(manifestPath, """
                {
                  "$schema": "https://aka.ms/dsc/schemas/v3/bundled/resource/manifest.json",
                  "type": "Contoso.Items/Thing",
                  "version": "1.0.0",
                  "description": "Manages things.",
                  "schema": {
                    "embedded": {
                      "type": "object",
                      "required": ["name"],
                      "properties": {
                        "name": { "type": "string" }
                      }
                    }
                  }
                }
                """);

            GenerateDscResourcesTask task = CreateTask([], [new TaskItem(manifestPath)], outDir, stampFile);
            Assert.True(task.Execute());
            Assert.True(task.DidGenerate);
            Assert.Contains(task.GeneratedFiles, static f => f.ItemSpec.EndsWith("ThingResource.g.cs", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static ITaskItem CreateSchemaItem(string path, string resourceType)
    {
        TaskItem item = new(path);
        item.SetMetadata("ResourceType", resourceType);
        return item;
    }

    private static GenerateDscResourcesTask CreateTask(
        ITaskItem[] schemas,
        ITaskItem[] manifests,
        string outDir,
        string stampFile)
    {
        return new GenerateDscResourcesTask
        {
            BuildEngine = new StubBuildEngine(),
            Schemas = schemas,
            Manifests = manifests,
            OutputDirectory = outDir,
            StampFile = stampFile,
            RootNamespace = "TaskTest.Dsc",
            ContextName = "TaskTestJsonContext"
        };
    }

    private sealed class StubBuildEngine : IBuildEngine
    {
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;
        public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs) => false;
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public void LogErrorEvent(BuildErrorEventArgs e) { }
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogWarningEvent(BuildWarningEventArgs e) { }
    }
}