using System.Text.Json;

namespace Shmuelie.Dsc.Json.Tests;

public sealed class ValidationTests
{
    [Theory]
    [InlineData("get", "")]
    [InlineData("get", "null")]
    [InlineData("get", "[]")]
    [InlineData("get", "{} {}")]
    [InlineData("get", """{"results":[],"messages":[]}""")]
    [InlineData("get", """{"results":[],"messages":[],"hadErrors":"false"}""")]
    [InlineData("get", """{"results":[],"messages":[{}],"hadErrors":false}""")]
    [InlineData("get", """{"results":[],"messages":[{"name":"a","type":"Example/R","message":"m","level":"unknown"}],"hadErrors":false}""")]
    [InlineData("get", """{"results":[{"name":"a","type":"Example/R","result":null}],"messages":[],"hadErrors":false}""")]
    [InlineData("get", """{"results":[{"name":"a","type":"Example/R","result":{}}],"messages":[],"hadErrors":false}""")]
    [InlineData("test", """{"results":[{"name":"a","type":"Example/R","result":{"desiredState":{},"actualState":{},"differingProperties":[]}}],"messages":[],"hadErrors":false}""")]
    [InlineData("set", """{"results":[{"name":"a","type":"Example/R","result":{"afterState":{}}}],"messages":[],"hadErrors":false}""")]
    [InlineData("configuration", """{"resources":[]}""")]
    [InlineData("configuration", """{"$schema":"schema","resources":[{}]}""")]
    [InlineData("configuration", """{"$schema":"schema","resources":[],"parameters":{"p":{"type":"unknownType"}}}""")]
    [InlineData("configuration", """{"$schema":"schema","resources":[],"executionInformation":{"startDatetime":"not-a-timestamp"}}""")]
    [InlineData("configuration", """{"$schema":"schema","resources":[],"executionInformation":{"restartRequired":[{"process":{"name":"p","id":-1}}]}}""")]
    [InlineData("configuration", """{"$schema":"schema","resources":[{"type":"Example/R","copy":{"name":"c"}}]}""")]
    [InlineData("configuration", """{"$schema":"schema","resources":[],}""")]
    [InlineData("configuration", """/* comment */ {"$schema":"schema","resources":[]}""")]
    public void RejectsMalformedOrSchemaInvalidInputViaSourceGeneratedContext(string kind, string json)
    {
        Assert.Throws<JsonException>(() => DeserializeNonNull(kind, json));
    }

    private static object DeserializeNonNull(string kind, string json) => kind switch
    {
        "configuration" => JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationDocument)
            ?? throw new JsonException("Null configuration."),
        "get" => JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationGetResult)
            ?? throw new JsonException("Null get result."),
        "test" => JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationTestResult)
            ?? throw new JsonException("Null test result."),
        "set" => JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationSetResult)
            ?? throw new JsonException("Null set result."),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}