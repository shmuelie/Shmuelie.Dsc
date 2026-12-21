using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;

namespace Shmuelie.Dsc.Tools.Windows;

internal sealed class RegistryJsonStringHandler(
    IWindowsPlatform platform,
    IWindowsRegistryStore registryStore)
    : DscResourceHandlerBase<RegistryJsonStringProperties>(
        ShmuelieWindowsResourcesJsonSerializerContext.Default.RegistryJsonStringProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "RegistryJsonString",
          "type": "object",
          "additionalProperties": false,
          "required": ["keyPath", "valueName", "jsonFile"],
          "properties": {
            "keyPath": {
              "type": "string",
              "minLength": 1,
              "description": "Windows registry key path (for example, HKCU:\\Software\\Example)."
            },
            "valueName": {
              "type": "string",
              "minLength": 1,
              "description": "Registry value name under keyPath."
            },
            "jsonFile": {
              "type": "string",
              "minLength": 1,
              "description": "Path to the source JSON file to minify and write as REG_SZ."
            },
            "inSync": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether the registry value currently equals the compressed JSON."
            }
          }
        }
        """;

    private static readonly JsonSerializerOptions CompactRelaxedJson = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public override string ResourceType => RegistryJsonStringResource.ResourceType;

    public override string CommandName => "registry-json-string";

    public override string Description => "Serialize a JSON file as a compressed REG_SZ string value in the Windows registry.";

    public override IReadOnlyList<string> Tags => ["Windows", "Registry", "Json"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal static string CompressJsonFile(string filePath)
    {
        string resolved = Path.GetFullPath(filePath);
        if (!File.Exists(resolved))
        {
            throw new FileNotFoundException($"JSON source file '{filePath}' does not exist.", resolved);
        }

        string raw = File.ReadAllText(resolved);
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new FormatException($"JSON source file '{filePath}' is empty.");
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(raw);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"JSON source file '{filePath}' contains invalid JSON: {ex.Message}", ex);
        }

        return parsed is null ? "null" : parsed.ToJsonString(CompactRelaxedJson);
    }

    protected override Task<RegistryJsonStringProperties> GetCoreAsync(
        RegistryJsonStringProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);
        bool inSync = EvaluateInSync(desired);

        return Task.FromResult(new RegistryJsonStringProperties
        {
            KeyPath = desired.KeyPath,
            ValueName = desired.ValueName,
            JsonFile = desired.JsonFile,
            InSync = inSync,
        });
    }

    protected override async Task<DscResourceTestResult<RegistryJsonStringProperties>> TestCoreAsync(
        RegistryJsonStringProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        RegistryJsonStringProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.InSync == true;
        return new DscResourceTestResult<RegistryJsonStringProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["inSync"]);
    }

    protected override async Task<DscResourceSetResult<RegistryJsonStringProperties>> SetCoreAsync(
        RegistryJsonStringProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);

        string expected = CompressJsonFile(desired.JsonFile);
        RegistryJsonStringProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (before.InSync == true)
        {
            return new DscResourceSetResult<RegistryJsonStringProperties>(before, before, []);
        }

        RegistryJsonStringProperties after = new()
        {
            KeyPath = desired.KeyPath,
            ValueName = desired.ValueName,
            JsonFile = desired.JsonFile,
            InSync = true,
        };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<RegistryJsonStringProperties>(before, after, ["inSync"]);
        }

        registryStore.SetStringValue(desired.KeyPath, desired.ValueName, expected);
        return new DscResourceSetResult<RegistryJsonStringProperties>(before, after, ["inSync"]);
    }

    private bool EvaluateInSync(RegistryJsonStringProperties desired)
    {
        string resolved = Path.GetFullPath(desired.JsonFile);
        if (!File.Exists(resolved))
        {
            return false;
        }

        string expected = CompressJsonFile(resolved);
        string? actual = registryStore.GetStringValue(desired.KeyPath, desired.ValueName);
        return actual is not null && string.Equals(actual, expected, StringComparison.Ordinal);
    }

    private static void ValidateInput(RegistryJsonStringProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.KeyPath))
        {
            throw new DscResourceInputException("Property 'keyPath' is required and cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(desired.ValueName))
        {
            throw new DscResourceInputException("Property 'valueName' is required and cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(desired.JsonFile))
        {
            throw new DscResourceInputException("Property 'jsonFile' is required and cannot be empty.");
        }

        _ = NativeWindowsRegistryStore.ParseKeyPath(desired.KeyPath);
    }
}