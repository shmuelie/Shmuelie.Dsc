using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Settings.Tests;

public sealed class SettingsProperties : IDscJsonSchemaProvider
{
    public static string JsonSchema => """{"type":"object","properties":{"theme":{"type":["string","null"]},"count":{"type":"integer"}}}""";

    [JsonPropertyName("theme")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Theme { get; init; }

    [JsonPropertyName("count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Count { get; init; }

    [JsonPropertyName("nested")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NestedProperties? Nested { get; init; }

    [JsonPropertyName("ignored")]
    [JsonIgnore]
    public string? Ignored { get; init; }

    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Path { get; init; }

    [JsonPropertyName("items")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? Items { get; init; }
}

public sealed class NestedProperties
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; }
}

[JsonSerializable(typeof(SettingsProperties))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;

internal sealed class SettingsHandler(JsonSettingsFileStore store) :
    JsonSettingsResourceHandlerBase<SettingsProperties>(SettingsJsonContext.Default.SettingsProperties)
{
    public override string ResourceType => "Contoso/Settings";
    public override string CommandName => "settings";
    public override string Description => "Test settings.";
    protected override JsonSettingsFileStore GetFileStore(SettingsProperties desired) => store;
}

internal sealed class SectionSettingsHandler(JsonSettingsFileStore store) :
    JsonSettingsResourceHandlerBase<SettingsProperties>(SettingsJsonContext.Default.SettingsProperties)
{
    public override string ResourceType => "Contoso/Settings";
    public override string CommandName => "settings";
    public override string Description => "Test section settings.";
    protected override JsonSettingsFileStore GetFileStore(SettingsProperties desired) => store;
    protected override System.Text.Json.Nodes.JsonObject GetSettingsObject(System.Text.Json.Nodes.JsonObject document, SettingsProperties desired) =>
        document["application"] as System.Text.Json.Nodes.JsonObject ??
        (System.Text.Json.Nodes.JsonObject)(document["application"] = new System.Text.Json.Nodes.JsonObject());
    protected override IReadOnlySet<string> GetManagedPropertyNames(SettingsProperties desired, IReadOnlySet<string> suppliedPropertyNames) =>
        suppliedPropertyNames.Where(name => name != "path").ToHashSet(StringComparer.Ordinal);
    protected override SettingsProperties GetActualState(System.Text.Json.Nodes.JsonObject settings, SettingsProperties desired)
    {
        SettingsProperties actual = base.GetActualState(settings, desired);
        return new SettingsProperties { Theme = actual.Theme, Count = actual.Count, Path = desired.Path };
    }

    protected override void ValidateSettings(System.Text.Json.Nodes.JsonObject settings, SettingsProperties desired)
    {
        if (settings["count"]?.GetValue<int>() < 0)
        {
            throw new DscResourceInputException("Count cannot be negative.");
        }
    }
}

internal static class TestInputs
{
    public static JsonElement Input(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static DscResourceContext Context(DscExecutionKind kind = DscExecutionKind.Actual) =>
        new("Contoso/Settings", kind, (_, _, _) => Task.CompletedTask, (_, _, _) => Task.CompletedTask);
}

internal sealed class SettingsDirectory : IDisposable
{
    public SettingsDirectory()
    {
        DirectoryPath = Path.Combine(Environment.CurrentDirectory, ".settings-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
    }

    public string DirectoryPath { get; }
    public string FilePath => Path.Combine(DirectoryPath, "settings.json");
    public void Dispose()
    {
        Directory.Delete(DirectoryPath, recursive: true);
    }
}