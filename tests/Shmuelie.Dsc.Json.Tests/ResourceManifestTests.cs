using System.Text.Json;

namespace Shmuelie.Dsc.Json.Tests;

public sealed class ResourceManifestTests
{
    private const string ManifestSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/resource/manifest.json";

    [Fact]
    public void CommandBasedManifestRoundTripsWithEquality()
    {
        const string json = """
        {
          "$schema": "https://aka.ms/dsc/schemas/v3/bundled/resource/manifest.json",
          "type": "Microsoft.Windows/Registry",
          "version": "1.0.0",
          "description": "Manage Windows Registry keys and values",
          "tags": ["Windows", "Registry"],
          "get": {
            "executable": "registry",
            "args": ["config", "get", { "jsonInputArg": "--input", "mandatory": true }]
          },
          "set": {
            "executable": "registry",
            "args": ["config", "set", { "jsonInputArg": "--input", "mandatory": true }, { "whatIfArg": "-w" }],
            "implementsPretest": true,
            "handlesExist": true,
            "return": "state",
            "whatIfReturns": "state"
          },
          "test": {
            "executable": "registry",
            "args": ["config", "test", { "jsonInputArg": "--input", "mandatory": true }],
            "return": "stateAndDiff"
          },
          "delete": {
            "executable": "registry",
            "args": ["config", "delete", { "jsonInputArg": "--input", "mandatory": true }, { "whatIfArg": "-w" }]
          },
          "export": {
            "executable": "registry",
            "args": ["config", "export"],
            "supportsFiltering": true
          },
          "exitCodes": {
            "0": "Success",
            "1": "Invalid parameter",
            "3": "Registry error"
          },
          "schema": {
            "command": {
              "executable": "registry",
              "args": ["schema"]
            }
          }
        }
        """;

        DscResourceManifest? parsed = JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscResourceManifest);
        Assert.NotNull(parsed);
        Assert.Equal("Microsoft.Windows/Registry", parsed.Type);
        Assert.Equal("1.0.0", parsed.Version);
        Assert.Equal(["Windows", "Registry"], parsed.Tags);
        Assert.NotNull(parsed.Get);
        Assert.Equal(3, parsed.Get.Args!.Count);
        Assert.Equal(new DscStringCommandArgument("config"), parsed.Get.Args[0]);
        Assert.Equal(new DscJsonInputCommandArgument { JsonInputArg = "--input", Mandatory = true }, parsed.Get.Args[2]);
        Assert.Equal(new DscWhatIfCommandArgument("-w"), parsed.Set!.Args![3]);
        Assert.True(parsed.Set.ImplementsPretest);
        Assert.True(parsed.Set.HandlesExist);
        Assert.Equal(DscReturnKind.State, parsed.Set.Return);
        Assert.Equal(DscReturnKind.State, parsed.Set.WhatIfReturns);
        Assert.Equal(DscReturnKind.StateAndDiff, parsed.Test!.Return);
        Assert.True(parsed.Export!.SupportsFiltering);
        Assert.Equal("Registry error", parsed.ExitCodes!["3"]);
        Assert.Equal("registry", parsed.ResourceSchema!.Command!.Executable);

        string roundTripJson = JsonSerializer.Serialize(parsed, DscJsonSerializerContext.Default.DscResourceManifest);
        DscResourceManifest? reparsed = JsonSerializer.Deserialize(roundTripJson, DscJsonSerializerContext.Default.DscResourceManifest);
        Assert.Equal(parsed, reparsed);
        Assert.Equal(parsed.GetHashCode(), reparsed!.GetHashCode());
    }

    [Fact]
    public void EmbeddedSchemaAndAdapterManifestsRoundTrip()
    {
        const string adapterJson = """
        {
          "$schema": "https://aka.ms/dsc/schemas/v3/bundled/resource/manifest.json",
          "type": "Contoso.Adapter/Custom",
          "version": "0.2.0",
          "kind": "adapter",
          "adapter": {
            "inputKind": "single",
            "list": {
              "executable": "custom-adapter",
              "args": ["list"]
            }
          },
          "get": {
            "executable": "custom-adapter",
            "args": [
              "get",
              { "adaptedContentArg": "--adapted" },
              { "resourcePathArg": "--path", "includeQuotes": true },
              { "resourceTypeArg": "--type" },
              { "resourceVersionArg": "--version" }
            ],
            "input": "stdin",
            "requireSecurityContext": "elevated"
          },
          "set": {
            "executable": "custom-adapter",
            "input": "stdin"
          },
          "test": {
            "executable": "custom-adapter",
            "input": "stdin"
          },
          "validate": {
            "executable": "custom-adapter",
            "args": ["validate"],
            "input": "stdin"
          },
          "resolve": {
            "executable": "custom-adapter",
            "args": ["resolve"],
            "input": "env"
          },
          "schema": {
            "embedded": {
              "type": "object",
              "properties": {
                "name": { "type": "string" }
              },
              "required": ["name"]
            }
          }
        }
        """;

        DscResourceManifest? parsed = JsonSerializer.Deserialize(adapterJson, DscJsonSerializerContext.Default.DscResourceManifest);
        Assert.NotNull(parsed);
        Assert.Equal(DscResourceKind.Adapter, parsed.Kind);
        Assert.Equal(DscAdapterInputKind.Single, parsed.Adapter!.InputKind);
        Assert.Equal("custom-adapter", parsed.Adapter.List!.Executable);
        Assert.Equal(DscInputKind.Stdin, parsed.Get!.Input);
        Assert.Equal(DscSecurityContextKind.Elevated, parsed.Get.RequireSecurityContext);
        Assert.Equal(new DscAdaptedContentCommandArgument("--adapted"), parsed.Get.Args![1]);
        Assert.Equal(new DscResourcePathCommandArgument { ResourcePathArg = "--path", IncludeQuotes = true }, parsed.Get.Args[2]);
        Assert.Equal(new DscResourceTypeCommandArgument("--type"), parsed.Get.Args[3]);
        Assert.Equal(new DscResourceVersionCommandArgument("--version"), parsed.Get.Args[4]);
        Assert.Equal(DscInputKind.Env, parsed.Resolve!.Input);
        Assert.Equal("object", parsed.ResourceSchema!.Embedded!.Value.GetProperty("type").GetString());

        string serialized = JsonSerializer.Serialize(parsed, DscJsonSerializerContext.Default.DscResourceManifest);
        DscResourceManifest? reparsed = JsonSerializer.Deserialize(serialized, DscJsonSerializerContext.Default.DscResourceManifest);
        Assert.Equal(parsed, reparsed);
        Assert.Equal(parsed.GetHashCode(), reparsed!.GetHashCode());
    }

    [Fact]
    public void JsonRpcManifestAndForwardCompatibleExtensionsRoundTrip()
    {
        const string jsonRpcJson = """
        {
          "$schema": "https://aka.ms/dsc/schemas/v3/bundled/resource/manifest.json",
          "type": "Contoso.Rpc/Widget",
          "version": "1.2.3",
          "kind": "resource",
          "jsonrpc": {
            "executable": "contoso-rpc",
            "args": ["--stdio"],
            "initializeTimeoutMS": 5000,
            "requestTimeoutMS": 30000,
            "shutdownTimeoutMS": 2000
          },
          "get": {
            "args": [{ "futureArg": "--experimental", "enabled": true }]
          },
          "set": {
            "implementsPretest": false,
            "return": "state"
          },
          "futureField": {
            "nested": [1, 2, 3]
          }
        }
        """;

        DscResourceManifest? parsed = JsonSerializer.Deserialize(jsonRpcJson, DscJsonSerializerContext.Default.DscResourceManifest);
        Assert.NotNull(parsed);
        Assert.NotNull(parsed.JsonRpc);
        Assert.Equal("contoso-rpc", parsed.JsonRpc.Executable);
        Assert.Equal(["--stdio"], parsed.JsonRpc.Args);
        Assert.Equal(5000ul, parsed.JsonRpc.InitializeTimeoutMs);
        Assert.Equal(30000ul, parsed.JsonRpc.RequestTimeoutMs);
        Assert.Equal(2000ul, parsed.JsonRpc.ShutdownTimeoutMs);
        Assert.Null(parsed.Get!.Executable);
        DscCustomCommandArgument customArg = Assert.IsType<DscCustomCommandArgument>(Assert.Single(parsed.Get.Args!));
        Assert.Equal("--experimental", customArg.RawValue.GetProperty("futureArg").GetString());
        Assert.NotNull(parsed.ExtensionData);
        Assert.True(parsed.ExtensionData.ContainsKey("futureField"));

        string serialized = JsonSerializer.Serialize(parsed, DscJsonSerializerContext.Default.DscResourceManifest);
        DscResourceManifest? reparsed = JsonSerializer.Deserialize(serialized, DscJsonSerializerContext.Default.DscResourceManifest);
        Assert.Equal(parsed, reparsed);
        Assert.Equal(parsed.GetHashCode(), reparsed!.GetHashCode());
    }

    [Fact]
    public void ManifestListRoundTrips()
    {
        DscResourceManifestList list = new()
        {
            Resources =
            [
                new DscResourceManifest
                {
                    Schema = ManifestSchemaUri,
                    Type = "Contoso/First",
                    Version = "1.0.0"
                },
                new DscResourceManifest
                {
                    Schema = ManifestSchemaUri,
                    Type = "Contoso/Second",
                    Version = "2.0.0",
                    Kind = DscResourceKind.Exporter
                }
            ]
        };

        string serialized = JsonSerializer.Serialize(list, DscJsonSerializerContext.Default.DscResourceManifestList);
        DscResourceManifestList? reparsed = JsonSerializer.Deserialize(serialized, DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.Equal(list, reparsed);
        Assert.Equal(list.GetHashCode(), reparsed!.GetHashCode());
    }
}