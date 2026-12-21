using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class EdgeLocalStateFlagsHandler
    : DscResourceHandlerBase<EdgeLocalStateFlagsProperties>
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "EdgeLocalStateFlags",
          "type": "object",
          "additionalProperties": false,
          "required": ["localStatePath", "flagsFile"],
          "properties": {
            "localStatePath": {
              "type": "string",
              "minLength": 1,
              "description": "Path to Microsoft Edge's Local State JSON file."
            },
            "flagsFile": {
              "type": "string",
              "minLength": 1,
              "description": "Path to a JSON file containing an array of expected experiment flag strings."
            },
            "inSync": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether browser.enabled_labs_experiments matches the expected flag set."
            }
          }
        }
        """;

    private static readonly JsonSerializerOptions CompactRelaxedJson = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public EdgeLocalStateFlagsHandler()
        : base(ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsProperties)
    {
    }

    public override string ResourceType => EdgeLocalStateFlagsResource.ResourceType;

    public override string CommandName => "edge-local-state-flags";

    public override string Description => "Manage browser.enabled_labs_experiments flags in Microsoft Edge Local State.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Edge", "Flags"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal static bool FlagSetsEqual(IReadOnlyList<string> actual, IReadOnlyList<string> expected)
    {
        if (actual.Count != expected.Count)
        {
            return false;
        }

        string[] sortedActual = [.. actual];
        string[] sortedExpected = [.. expected];
        Array.Sort(sortedActual, StringComparer.Ordinal);
        Array.Sort(sortedExpected, StringComparer.Ordinal);

        for (int i = 0; i < sortedActual.Length; i++)
        {
            if (!string.Equals(sortedActual[i], sortedExpected[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    protected override Task<EdgeLocalStateFlagsProperties> GetCoreAsync(
        EdgeLocalStateFlagsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        bool inSync = EvaluateInSync(desired);
        return Task.FromResult(new EdgeLocalStateFlagsProperties
        {
            LocalStatePath = desired.LocalStatePath,
            FlagsFile = desired.FlagsFile,
            InSync = inSync,
        });
    }

    protected override async Task<DscResourceTestResult<EdgeLocalStateFlagsProperties>> TestCoreAsync(
        EdgeLocalStateFlagsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        EdgeLocalStateFlagsProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.InSync == true;
        return new DscResourceTestResult<EdgeLocalStateFlagsProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["inSync"]);
    }

    protected override async Task<DscResourceSetResult<EdgeLocalStateFlagsProperties>> SetCoreAsync(
        EdgeLocalStateFlagsProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string resolvedLocalState = Path.GetFullPath(desired.LocalStatePath);
        string resolvedFlags = Path.GetFullPath(desired.FlagsFile);
        List<string>? expected = LoadExpectedFlags(resolvedFlags, desired.FlagsFile);
        if (expected is null)
        {
            throw new FileNotFoundException($"Edge flags file '{desired.FlagsFile}' does not exist.", resolvedFlags);
        }

        EdgeLocalStateFlagsProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (before.InSync == true)
        {
            return new DscResourceSetResult<EdgeLocalStateFlagsProperties>(before, before, []);
        }

        EdgeLocalStateFlagsProperties after = new()
        {
            LocalStatePath = desired.LocalStatePath,
            FlagsFile = desired.FlagsFile,
            InSync = true,
        };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<EdgeLocalStateFlagsProperties>(before, after, ["inSync"]);
        }

        JsonObject doc = File.Exists(resolvedLocalState)
            ? LoadLocalStateDocument(resolvedLocalState, desired.LocalStatePath)!
            : new JsonObject();

        JsonObject browser;
        JsonNode? existingBrowser = doc["browser"];
        if (existingBrowser is null)
        {
            browser = new JsonObject();
            doc["browser"] = browser;
        }
        else if (existingBrowser is JsonObject browserObj)
        {
            browser = browserObj;
        }
        else
        {
            throw new FormatException($"Property 'browser' in '{desired.LocalStatePath}' must be a JSON object.");
        }

        JsonArray flagsArray = new();
        foreach (string flag in expected)
        {
            flagsArray.Add((JsonNode?)JsonValue.Create(flag));
        }

        browser["enabled_labs_experiments"] = flagsArray;
        DscFileUtilities.WriteAllTextUtf8NoBomAtomic(resolvedLocalState, doc.ToJsonString(CompactRelaxedJson));

        return new DscResourceSetResult<EdgeLocalStateFlagsProperties>(before, after, ["inSync"]);
    }

    private static bool EvaluateInSync(EdgeLocalStateFlagsProperties desired)
    {
        string resolvedLocalState = Path.GetFullPath(desired.LocalStatePath);
        string resolvedFlags = Path.GetFullPath(desired.FlagsFile);
        List<string>? expected = LoadExpectedFlags(resolvedFlags, desired.FlagsFile);
        if (expected is null)
        {
            return false;
        }

        JsonObject? doc = LoadLocalStateDocument(resolvedLocalState, desired.LocalStatePath);
        if (doc is null || doc["browser"] is not JsonObject browser)
        {
            return false;
        }

        if (browser["enabled_labs_experiments"] is not JsonArray experiments)
        {
            return false;
        }

        List<string> actual = [];
        foreach (JsonNode? item in experiments)
        {
            if (item is not JsonValue val || !val.TryGetValue(out string? str))
            {
                return false;
            }

            actual.Add(str);
        }

        return FlagSetsEqual(actual, expected);
    }

    private static List<string>? LoadExpectedFlags(string resolvedPath, string displayPath)
    {
        if (!File.Exists(resolvedPath))
        {
            return null;
        }

        string raw = File.ReadAllText(resolvedPath);
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new FormatException($"Edge flags file '{displayPath}' is empty.");
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(raw);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Edge flags file '{displayPath}' contains invalid JSON: {ex.Message}", ex);
        }

        if (parsed is not JsonArray array)
        {
            throw new FormatException($"Edge flags file '{displayPath}' must contain a JSON array of strings.");
        }

        List<string> flags = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonNode? item in array)
        {
            if (item is not JsonValue val || !val.TryGetValue(out string? str) || string.IsNullOrWhiteSpace(str))
            {
                throw new FormatException($"Edge flags file '{displayPath}' must contain only non-empty string entries.");
            }

            if (seen.Add(str))
            {
                flags.Add(str);
            }
        }

        return flags;
    }

    private static JsonObject? LoadLocalStateDocument(string resolvedPath, string displayPath)
    {
        if (!File.Exists(resolvedPath))
        {
            return null;
        }

        string raw = File.ReadAllText(resolvedPath);
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new FormatException($"Edge Local State file '{displayPath}' is empty.");
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(raw);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Edge Local State file '{displayPath}' contains invalid JSON: {ex.Message}", ex);
        }

        if (parsed is not JsonObject obj)
        {
            throw new FormatException($"Edge Local State file '{displayPath}' must contain a JSON object.");
        }

        return obj;
    }

    private static void ValidateInput(EdgeLocalStateFlagsProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.LocalStatePath))
        {
            throw new DscResourceInputException("Property 'localStatePath' is required and cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(desired.FlagsFile))
        {
            throw new DscResourceInputException("Property 'flagsFile' is required and cannot be empty.");
        }
    }
}