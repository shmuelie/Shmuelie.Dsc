using System.Text;
using System.Text.Json.Nodes;
using Json.Schema;

namespace Shmuelie.Dsc.SchemaConformance.Tests;

internal static class SchemaValidator
{
    public static string SchemasRoot { get; } = Path.Combine(AppContext.BaseDirectory, "Schemas");

    public static JsonSchema LoadSchema(string relativePath)
    {
        string fullPath = Path.Combine(SchemasRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        string text = File.ReadAllText(fullPath);
        return JsonSchema.FromText(text);
    }

    public static EvaluationResults Evaluate(JsonSchema schema, string json)
    {
        JsonNode? node = JsonNode.Parse(json);
        Assert.NotNull(node);

        EvaluationOptions options = new()
        {
            OutputFormat = OutputFormat.List,
            RequireFormatValidation = true
        };
        options.SchemaRegistry.Fetch = uri => throw new InvalidOperationException(
            $"Schema evaluation attempted an external fetch for '{uri}'. All conformance tests must run strictly offline.");

        return schema.Evaluate(node, options);
    }

    public static void AssertValid(JsonSchema schema, string json, string context)
    {
        EvaluationResults results = Evaluate(schema, json);
        if (!results.IsValid)
        {
            Assert.Fail($"{context} failed schema validation:{Environment.NewLine}{FormatErrors(results)}{Environment.NewLine}Payload:{Environment.NewLine}{json}");
        }
    }

    public static void AssertInvalid(JsonSchema schema, string json, string context)
    {
        EvaluationResults results = Evaluate(schema, json);
        if (results.IsValid)
        {
            Assert.Fail($"{context} unexpectedly passed schema validation.{Environment.NewLine}Payload:{Environment.NewLine}{json}");
        }
    }

    private static string FormatErrors(EvaluationResults results)
    {
        StringBuilder sb = new();
        AppendErrors(results, sb);
        return sb.Length > 0 ? sb.ToString() : "Schema evaluation returned IsValid=false with no detailed errors.";
    }

    private static void AppendErrors(EvaluationResults results, StringBuilder sb)
    {
        if (results.Errors is { Count: > 0 })
        {
            foreach (KeyValuePair<string, string> error in results.Errors)
            {
                sb.Append("  - [")
                    .Append(results.InstanceLocation)
                    .Append("] (")
                    .Append(results.EvaluationPath)
                    .Append(") ")
                    .Append(error.Key)
                    .Append(": ")
                    .AppendLine(error.Value);
            }
        }

        if (results.Details is not null)
        {
            foreach (EvaluationResults detail in results.Details)
            {
                if (!detail.IsValid)
                {
                    AppendErrors(detail, sb);
                }
            }
        }
    }
}