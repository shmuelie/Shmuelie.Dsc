using System.Text;
using Corvus.Text.Json;
using Corvus.Text.Json.Validator;

namespace Shmuelie.Dsc.SchemaConformance.Tests;

internal static class SchemaValidator
{
    private static readonly JsonSchema.Options StrictOfflineOptions = new(
        allowFileSystemAndHttpResolution: false,
        alwaysAssertFormat: true);

    public static string SchemasRoot { get; } = Path.Combine(AppContext.BaseDirectory, "Schemas");

    public static JsonSchema LoadSchema(string relativePath)
    {
        string fullPath = Path.Combine(SchemasRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return LoadSchemaFromFile(fullPath);
    }

    public static JsonSchema LoadSchemaFromFile(string fullPath)
    {
        return JsonSchema.FromFile(fullPath, StrictOfflineOptions);
    }

    public static JsonSchema LoadSchemaFromText(string schemaJson)
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"shmuelie-dsc-schema-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, schemaJson);
            return JsonSchema.FromFile(tempFile, StrictOfflineOptions);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    public static void AssertValid(JsonSchema schema, string json, string context)
    {
        using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Detailed);
        if (!schema.Validate(json, collector))
        {
            Assert.Fail($"{context} failed schema validation:{Environment.NewLine}{FormatErrors(collector)}{Environment.NewLine}Payload:{Environment.NewLine}{json}");
        }
    }

    public static void AssertInvalid(JsonSchema schema, string json, string context)
    {
        if (schema.Validate(json))
        {
            Assert.Fail($"{context} unexpectedly passed schema validation.{Environment.NewLine}Payload:{Environment.NewLine}{json}");
        }
    }

    private static string FormatErrors(JsonSchemaResultsCollector collector)
    {
        StringBuilder sb = new();
        foreach (JsonSchemaResultsCollector.Result result in collector.EnumerateResults())
        {
            if (!result.IsMatch)
            {
                sb.Append("  - [")
                    .Append(result.GetDocumentEvaluationLocationText())
                    .Append("] (")
                    .Append(result.GetEvaluationLocationText())
                    .Append(") ")
                    .AppendLine(result.GetMessageText());
            }
        }

        return sb.Length > 0 ? sb.ToString() : "Schema evaluation returned IsValid=false with no detailed errors.";
    }
}