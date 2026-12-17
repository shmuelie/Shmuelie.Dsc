using System.Text.Json;
using Corvus.Text.Json.Validator;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.SchemaConformance.Tests;

public sealed class OperationResultConformanceTests
{
    private static readonly JsonSchema ConfigGetSchema = SchemaValidator.LoadSchema("bundled/outputs/config/get.json");
    private static readonly JsonSchema ConfigTestSchema = SchemaValidator.LoadSchema("bundled/outputs/config/test.json");
    private static readonly JsonSchema ConfigSetSchema = SchemaValidator.LoadSchema("bundled/outputs/config/set.json");
    private static readonly JsonSchema ResourceGetSchema = SchemaValidator.LoadSchema("bundled/outputs/resource/get.json");
    private static readonly JsonSchema ResourceTestSchema = SchemaValidator.LoadSchema("bundled/outputs/resource/test.json");
    private static readonly JsonSchema ResourceSetSchema = SchemaValidator.LoadSchema("bundled/outputs/resource/set.json");

    private static DscMetadata CreateResultMetadata(DscOperation operation) => new()
    {
        MicrosoftDsc = new DscExecutionInformation
        {
            Version = "3.3.0",
            Operation = operation,
            ExecutionType = DscExecutionKind.Actual,
            StartDatetime = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
            EndDatetime = new DateTimeOffset(2026, 1, 15, 12, 0, 1, TimeSpan.Zero),
            Duration = "PT1S",
            SecurityContext = DscSecurityContextKind.Restricted
        }
    };

    private static DscMetadata CreateResourceMetadata() => new()
    {
        MicrosoftDsc = new DscExecutionInformation
        {
            Duration = "PT1S"
        }
    };

    [Fact]
    public void ConfigurationGetResultConformsToSchema()
    {
        DscConfigurationGetResult result = new()
        {
            Metadata = CreateResultMetadata(DscOperation.Get),
            Results =
            [
                new DscResourceResult<DscGetResponse>
                {
                    Metadata = CreateResourceMetadata(),
                    Name = "echo",
                    Type = "Microsoft.DSC.Debug/Echo",
                    Result = new DscLeafResult<DscGetResponse>(
                        new DscGetResponse
                        {
                            ActualState = JsonDocument.Parse("""{"output":"hello"}""").RootElement.Clone()
                        })
                },
                new DscResourceResult<DscGetResponse>
                {
                    Metadata = CreateResourceMetadata(),
                    Name = "group",
                    Type = "Microsoft.DSC/Group",
                    Result = new DscChildResults<DscGetResponse>(
                    [
                        new DscResourceResult<DscGetResponse>
                        {
                            Metadata = CreateResourceMetadata(),
                            Name = "nested",
                            Type = "Microsoft.DSC.Debug/Echo",
                            Result = new DscLeafResult<DscGetResponse>(
                                new DscGetResponse
                                {
                                    ActualState = JsonDocument.Parse("""{"output":"nested"}""").RootElement.Clone()
                                })
                        }
                    ])
                }
            ],
            Messages =
            [
                new DscResourceMessage
                {
                    Name = "echo",
                    Type = "Microsoft.DSC.Debug/Echo",
                    Message = "Echoed value.",
                    Level = DscMessageLevel.Information
                }
            ],
            HadErrors = false
        };

        string json = JsonSerializer.Serialize(result, DscJsonSerializerContext.Default.DscConfigurationGetResult);
        SchemaValidator.AssertValid(ConfigGetSchema, json, nameof(ConfigurationGetResultConformsToSchema));
    }

    [Fact]
    public void ConfigurationTestResultConformsToSchema()
    {
        DscConfigurationTestResult result = new()
        {
            Metadata = CreateResultMetadata(DscOperation.Test),
            Results =
            [
                new DscResourceResult<DscTestResponse>
                {
                    Metadata = CreateResourceMetadata(),
                    Name = "reg",
                    Type = "Microsoft.Windows/Registry",
                    Result = new DscLeafResult<DscTestResponse>(
                        new DscTestResponse
                        {
                            DesiredState = JsonDocument.Parse("""{"keyPath":"HKCU\\Software\\Example","valueName":"Enabled"}""").RootElement.Clone(),
                            ActualState = JsonDocument.Parse("""{"keyPath":"HKCU\\Software\\Example"}""").RootElement.Clone(),
                            InDesiredState = false,
                            DifferingProperties = ["valueName"]
                        })
                }
            ],
            Messages = [],
            HadErrors = false
        };

        string json = JsonSerializer.Serialize(result, DscJsonSerializerContext.Default.DscConfigurationTestResult);
        SchemaValidator.AssertValid(ConfigTestSchema, json, nameof(ConfigurationTestResultConformsToSchema));
    }

    [Fact]
    public void ConfigurationSetResultConformsToSchema()
    {
        DscConfigurationSetResult result = new()
        {
            Metadata = CreateResultMetadata(DscOperation.Set),
            Results =
            [
                new DscResourceResult<DscSetResponse>
                {
                    Metadata = CreateResourceMetadata(),
                    Name = "reg",
                    Type = "Microsoft.Windows/Registry",
                    Result = new DscLeafResult<DscSetResponse>(
                        new DscSetResponse
                        {
                            BeforeState = JsonDocument.Parse("""{"keyPath":"HKCU\\Software\\Example"}""").RootElement.Clone(),
                            AfterState = JsonDocument.Parse("""{"keyPath":"HKCU\\Software\\Example","valueName":"Enabled"}""").RootElement.Clone(),
                            ChangedProperties = ["valueName"]
                        })
                }
            ],
            Messages = [],
            HadErrors = false
        };

        string json = JsonSerializer.Serialize(result, DscJsonSerializerContext.Default.DscConfigurationSetResult);
        SchemaValidator.AssertValid(ConfigSetSchema, json, nameof(ConfigurationSetResultConformsToSchema));
    }

    [Fact]
    public void ResourceOperationResponsesConformToSchemas()
    {
        DscGetResponse getResponse = new()
        {
            ActualState = JsonDocument.Parse("""{"output":"hello"}""").RootElement.Clone()
        };
        string getJson = JsonSerializer.Serialize(getResponse, DscJsonSerializerContext.Default.DscGetResponse);
        SchemaValidator.AssertValid(ResourceGetSchema, getJson, nameof(DscGetResponse));

        DscTestResponse testResponse = new()
        {
            DesiredState = JsonDocument.Parse("""{"output":"hello"}""").RootElement.Clone(),
            ActualState = JsonDocument.Parse("""{"output":"hello"}""").RootElement.Clone(),
            InDesiredState = true,
            DifferingProperties = []
        };
        string testJson = JsonSerializer.Serialize(testResponse, DscJsonSerializerContext.Default.DscTestResponse);
        SchemaValidator.AssertValid(ResourceTestSchema, testJson, nameof(DscTestResponse));

        DscSetResponse setResponse = new()
        {
            BeforeState = JsonDocument.Parse("""{"output":"old"}""").RootElement.Clone(),
            AfterState = JsonDocument.Parse("""{"output":"new"}""").RootElement.Clone(),
            ChangedProperties = ["output"]
        };
        string setJson = JsonSerializer.Serialize(setResponse, DscJsonSerializerContext.Default.DscSetResponse);
        SchemaValidator.AssertValid(ResourceSetSchema, setJson, nameof(DscSetResponse));
    }

    [Fact]
    public void InvalidOperationResultsAreRejectedBySchemas()
    {
        SchemaValidator.AssertInvalid(ConfigGetSchema, """{"results":[]}""", "Missing required config get properties");
        SchemaValidator.AssertInvalid(ConfigTestSchema, """{"results":[],"messages":[],"hadErrors":false}""", "Missing required config test metadata");
        SchemaValidator.AssertInvalid(ConfigSetSchema, """{"metadata":{},"results":[],"messages":[],"hadErrors":"no"}""", "Wrong hadErrors type");
        SchemaValidator.AssertInvalid(ResourceGetSchema, """{}""", "Missing actualState on resource get");
        SchemaValidator.AssertInvalid(ResourceTestSchema, """{"actualState":{}}""", "Missing desiredState/inDesiredState/differingProperties on resource test");
        SchemaValidator.AssertInvalid(ResourceSetSchema, """{"beforeState":{}}""", "Missing afterState on resource set");
    }
}