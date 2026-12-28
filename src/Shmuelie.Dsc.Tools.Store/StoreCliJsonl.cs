using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.Store;

internal sealed class StoreCliItem
{
    [JsonPropertyName("storeId")]
    public string? StoreId { get; set; }

    [JsonPropertyName("packageId")]
    public string? PackageId { get; set; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("publisher")]
    public string? Publisher { get; set; }

    [JsonPropertyName("version")]
    public string? Version { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }
}

internal sealed class StoreCliCompleted
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("count")]
    public int? Count { get; set; }

    [JsonPropertyName("partial")]
    public bool? Partial { get; set; }
}

internal sealed class StoreCliError
{
    [JsonPropertyName("code")]
    public string? Code { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Disallow)]
[JsonSerializable(typeof(StoreCliItem))]
[JsonSerializable(typeof(StoreCliCompleted))]
[JsonSerializable(typeof(StoreCliError))]
internal sealed partial class StoreCliJsonlContext : JsonSerializerContext;

internal sealed record StoreCliParsedOutput(
    IReadOnlyList<StoreCliItem> Items,
    StoreCliCompleted? Completed,
    IReadOnlyList<string> Errors);

internal static class StoreCliJsonlParser
{
    public static StoreCliParsedOutput ParseAndValidate(DscToolProcessResult result, string commandLabel)
    {
        string combined = StoreHostFactory.CombineOutput(result);
        if (!result.Found)
        {
            throw new InvalidOperationException($"Failed to invoke store.exe for '{commandLabel}': {combined.Trim()}");
        }

        if (LooksLikeUnsupportedFormatOption(combined) && result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"The installed store.exe CLI does not support '--format jsonl' required by Shmuelie.Dsc.Store. Update the Microsoft Store app and retry. Details: {combined.Trim()}");
        }

        string cleanStdout = DscToolProcessRunner.StripAnsiSequences(result.StandardOutput);
        string[] lines = cleanStdout.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        List<StoreCliItem> items = [];
        StoreCliCompleted? completed = null;
        List<string> errors = [];
        int parsedEnvelopes = 0;

        foreach (string line in lines)
        {
            if (line.Length == 0 || line[0] != '{')
            {
                continue;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(line);
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                string? envelopeType = root.TryGetProperty("type", out JsonElement typeProp) && typeProp.ValueKind == JsonValueKind.String
                    ? typeProp.GetString()
                    : null;
                if (string.IsNullOrEmpty(envelopeType))
                {
                    continue;
                }

                parsedEnvelopes++;
                bool hasData = root.TryGetProperty("data", out JsonElement dataProp) && dataProp.ValueKind == JsonValueKind.Object;

                if (StringComparer.OrdinalIgnoreCase.Equals(envelopeType, "item") && hasData)
                {
                    StoreCliItem? item = dataProp.Deserialize(StoreCliJsonlContext.Default.StoreCliItem);
                    if (item is not null)
                    {
                        items.Add(item);
                    }
                }
                else if (StringComparer.OrdinalIgnoreCase.Equals(envelopeType, "completed") && hasData)
                {
                    completed = dataProp.Deserialize(StoreCliJsonlContext.Default.StoreCliCompleted);
                }
                else if (StringComparer.OrdinalIgnoreCase.Equals(envelopeType, "error"))
                {
                    StoreCliError? err = hasData
                        ? dataProp.Deserialize(StoreCliJsonlContext.Default.StoreCliError)
                        : root.Deserialize(StoreCliJsonlContext.Default.StoreCliError);
                    string msg = !string.IsNullOrWhiteSpace(err?.Message)
                        ? (string.IsNullOrWhiteSpace(err.Code) ? err.Message : $"{err.Code}: {err.Message}")
                        : line;
                    errors.Add(msg);
                }
            }
            catch (JsonException)
            {
                // Ignore non-JSON preamble/banner lines; validated below when exit code != 0 or no envelopes found.
            }
        }

        if (parsedEnvelopes == 0 && !string.IsNullOrWhiteSpace(cleanStdout) && result.ExitCode == 0)
        {
            throw new InvalidOperationException(
                $"store.exe '{commandLabel}' did not emit '--format jsonl' JSON Lines output. Update the Microsoft Store app to a build that supports '--format jsonl' and retry.");
        }

        if (result.ExitCode != 0 || errors.Count > 0)
        {
            string detail = errors.Count > 0 ? string.Join("; ", errors) : combined.Trim();
            throw new InvalidOperationException($"store.exe '{commandLabel}' failed (exit {result.ExitCode}): {detail}");
        }

        if (completed is not null
            && !string.IsNullOrWhiteSpace(completed.Status)
            && !StringComparer.OrdinalIgnoreCase.Equals(completed.Status, "succeeded")
            && !StringComparer.OrdinalIgnoreCase.Equals(completed.Status, "success")
            && !StringComparer.OrdinalIgnoreCase.Equals(completed.Status, "ok"))
        {
            throw new InvalidOperationException(
                $"store.exe '{commandLabel}' completed with non-success status '{completed.Status}'.");
        }

        return new StoreCliParsedOutput(items, completed, errors);
    }

    private static bool LooksLikeUnsupportedFormatOption(string output)
    {
        return output.Contains("unknown parameter", StringComparison.OrdinalIgnoreCase)
            && output.Contains("format", StringComparison.OrdinalIgnoreCase);
    }
}