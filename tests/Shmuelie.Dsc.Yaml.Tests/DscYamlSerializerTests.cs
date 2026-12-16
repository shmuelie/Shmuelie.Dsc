using System.Text.Json;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources;
using Shmuelie.Dsc.Resources.Transitional;
using Shmuelie.Dsc.Resources.Windows;

namespace Shmuelie.Dsc.Yaml.Tests;

public sealed class DscYamlSerializerTests
{
    private const string DocumentSchemaUri = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

    [Fact]
    public void DeserializesRealisticDscYamlDocumentWithCommentsMultilineAndDependsOn()
    {
        const string yaml = """
        # Sample DSC v3 configuration
        $schema: https://aka.ms/dsc/schemas/v3/bundled/config/document.json
        metadata:
          Microsoft.DSC:
            securityContext: elevated
        parameters:
          env:
            type: string
            defaultValue: prod
            allowedValues:
              - dev
              - prod
          retries:
            type: int
            defaultValue: 3
        variables:
          enabled: true
          emptyVal: null
          quotedBool: "true"
          quotedNumber: "007"
        resources:
          - name: enableLongPaths
            type: Microsoft.Windows/Registry
            properties:
              keyPath: HKLM\SYSTEM\CurrentControlSet\Control\FileSystem
              valueName: LongPathsEnabled
              valueData:
                DWord: 1
          - name: configureScript
            type: Microsoft.DSC.Transitional/PowerShellScript
            dependsOn:
              - "[resourceId('Microsoft.Windows/Registry', 'enableLongPaths')]"
            properties:
              getScript: |-
                $value = Get-ItemPropertyValue -Path 'HKLM:\SYSTEM' -Name 'LongPathsEnabled'
                @{ result = $value }
              testScript: |
                $true
        """;

        DscConfigurationDocument? doc = DscYamlSerializer.DeserializeDocument(yaml);
        Assert.NotNull(doc);
        Assert.Equal(DocumentSchemaUri, doc.Schema);
        Assert.Equal(DscSecurityContextKind.Elevated, doc.Metadata!.MicrosoftDsc!.SecurityContext);
        Assert.Equal(DscDataType.String, doc.Parameters!["env"].Type);
        Assert.Equal("prod", doc.Parameters["env"].DefaultValue!.Value.GetString());
        Assert.Equal(3, doc.Parameters["retries"].DefaultValue!.Value.GetInt32());
        Assert.True(doc.Variables!["enabled"].GetBoolean());
        Assert.Equal(JsonValueKind.Null, doc.Variables["emptyVal"].ValueKind);
        Assert.Equal("true", doc.Variables["quotedBool"].GetString());
        Assert.Equal("007", doc.Variables["quotedNumber"].GetString());

        Assert.Equal(2, doc.Resources.Count);
        RegistryResource reg = doc.Resources[0].ToResource(DscBuiltinResourcesJsonSerializerContext.Default.RegistryResource);
        Assert.Equal(new RegistryDWordValueData(1), reg.Properties!.ValueData);

        PowerShellScriptResource script = doc.Resources[1].ToResource(DscBuiltinResourcesJsonSerializerContext.Default.PowerShellScriptResource);
        Assert.Equal(["[resourceId('Microsoft.Windows/Registry', 'enableLongPaths')]"], script.DependsOn);
        Assert.Contains("$value = Get-ItemPropertyValue", script.Properties!.GetScript, StringComparison.Ordinal);
        Assert.EndsWith("}", script.Properties.GetScript, StringComparison.Ordinal);
        Assert.Equal("$true\n", script.Properties.TestScript);

        // Full round-trip back to YAML and back to model
        string emitted = DscYamlSerializer.SerializeDocument(doc);
        Assert.Contains("$schema: https://aka.ms/dsc/schemas/v3/bundled/config/document.json", emitted, StringComparison.Ordinal);
        Assert.Contains("getScript: |-", emitted, StringComparison.Ordinal);
        DscConfigurationDocument? roundTripped = DscYamlSerializer.DeserializeDocument(emitted);
        Assert.Equal(doc, roundTripped);
    }

    [Fact]
    public void TypedDocumentAndOperationResultsRoundTripThroughYaml()
    {
        DscTypedConfigurationDocument<RegistryResource> typedDoc = new()
        {
            Schema = DocumentSchemaUri,
            Resources =
            [
                new RegistryResource
                {
                    Name = "reg",
                    Properties = new RegistryProperties
                    {
                        KeyPath = @"HKCU\Software\Example",
                        ValueName = "Greeting",
                        ValueData = new RegistryStringValueData("hello: world # not a comment"),
                        Exist = true
                    }
                }
            ]
        };

        string yaml = DscYamlSerializer.Serialize(
            typedDoc,
            DscBuiltinResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentRegistryResource,
            new DscYamlWriterOptions { EmitDocumentStart = true });
        Assert.StartsWith("---", yaml, StringComparison.Ordinal);

        DscTypedConfigurationDocument<RegistryResource>? reparsed = DscYamlSerializer.Deserialize(
            yaml,
            DscBuiltinResourcesJsonSerializerContext.Default.DscTypedConfigurationDocumentRegistryResource);
        Assert.Equal(typedDoc, reparsed);

        DscConfigurationTestResult testResult = new()
        {
            Metadata = new DscMetadata
            {
                MicrosoftDsc = new DscExecutionInformation
                {
                    Version = "3.3.0",
                    Operation = DscOperation.Test,
                    ExecutionType = DscExecutionKind.Actual,
                    Duration = "PT1S",
                    SecurityContext = DscSecurityContextKind.Restricted
                }
            },
            Results =
            [
                new DscResourceResult<DscTestResponse>
                {
                    Metadata = new DscMetadata { MicrosoftDsc = new DscExecutionInformation { Duration = "PT1S" } },
                    Name = "reg",
                    Type = RegistryResource.ResourceType,
                    Result = new DscLeafResult<DscTestResponse>(new DscTestResponse
                    {
                        DesiredState = JsonDocument.Parse("""{"keyPath":"HKCU\\Software\\Example"}""").RootElement.Clone(),
                        ActualState = JsonDocument.Parse("""{"keyPath":"HKCU\\Software\\Example"}""").RootElement.Clone(),
                        InDesiredState = true,
                        DifferingProperties = []
                    })
                }
            ],
            Messages = [],
            HadErrors = false
        };

        string resultYaml = DscYamlSerializer.Serialize(testResult, DscJsonSerializerContext.Default.DscConfigurationTestResult);
        DscConfigurationTestResult? parsedResult = DscYamlSerializer.DeserializeTestResult(resultYaml);
        Assert.Equal(testResult, parsedResult);
    }

    [Fact]
    public void HandlesFlowCollectionsFoldedScalarsAnchorsAliasesAndEdgeCaseStrings()
    {
        const string yaml = """
        defaults: &base
          enabled: true
          retries: 0x10
        service:
          <<: *base
          name: web
          tags: [alpha, "true", "123", null, { nested: [1, 2.5, false] }]
          emptyObj: {}
          emptyArr: []
          folded: >-
            first line
            second line

            second paragraph
          explicitStr: !!str 42
        """;

        JsonElement root = DscYamlSerializer.ToJsonElement(yaml);
        JsonElement service = root.GetProperty("service");
        Assert.True(service.GetProperty("enabled").GetBoolean());
        Assert.Equal(16, service.GetProperty("retries").GetInt32());
        Assert.Equal("web", service.GetProperty("name").GetString());

        JsonElement tags = service.GetProperty("tags");
        Assert.Equal("alpha", tags[0].GetString());
        Assert.Equal("true", tags[1].GetString());
        Assert.Equal("123", tags[2].GetString());
        Assert.Equal(JsonValueKind.Null, tags[3].ValueKind);
        Assert.Equal(2.5, tags[4].GetProperty("nested")[1].GetDouble());
        Assert.Equal(JsonValueKind.Object, service.GetProperty("emptyObj").ValueKind);
        Assert.Equal(0, service.GetProperty("emptyArr").GetArrayLength());
        Assert.Equal("first line second line\nsecond paragraph", service.GetProperty("folded").GetString());
        Assert.Equal("42", service.GetProperty("explicitStr").GetString());

        // Round-trip edge-case strings via FromJsonElement -> ToJsonElement
        using JsonDocument edgeDoc = JsonDocument.Parse("""{"empty":"","spaces":" padded ","boolStr":"false","numStr":"42","nullStr":"~","expr":"[parameters('x')]","multilineLeading":"  indented\nline2"}""");
        string emitted = DscYamlSerializer.FromJsonElement(edgeDoc.RootElement);
        JsonElement reparsed = DscYamlSerializer.ToJsonElement(emitted);
        Assert.Equal("", reparsed.GetProperty("empty").GetString());
        Assert.Equal(" padded ", reparsed.GetProperty("spaces").GetString());
        Assert.Equal("false", reparsed.GetProperty("boolStr").GetString());
        Assert.Equal("42", reparsed.GetProperty("numStr").GetString());
        Assert.Equal("~", reparsed.GetProperty("nullStr").GetString());
        Assert.Equal("[parameters('x')]", reparsed.GetProperty("expr").GetString());
        Assert.Equal("  indented\nline2", reparsed.GetProperty("multilineLeading").GetString());
    }

    [Fact]
    public void RejectsInvalidYamlWithLineAndColumn()
    {
        DscYamlException tabEx = Assert.Throws<DscYamlException>(() => DscYamlSerializer.ToJsonElement("root:\n\tchild: 1"));
        Assert.Equal(2, tabEx.Line);

        DscYamlException aliasEx = Assert.Throws<DscYamlException>(() => DscYamlSerializer.ToJsonElement("item: *missing"));
        Assert.Equal(1, aliasEx.Line);

        DscYamlException unclosedEx = Assert.Throws<DscYamlException>(() => DscYamlSerializer.ToJsonElement("items: [1, 2"));
        Assert.Equal(1, unclosedEx.Line);
    }
}