using System.Text.Json;

namespace Shmuelie.Dsc.Json.Tests;

public sealed class OperationTests
{
    public static TheoryData<string, int> TestInputsForParsing()
    {
        TheoryData<string, int> data = new()
        {
            { TestInputs.PathFor("test.json"), 1 }
        };
        if (TestInputs.ExternalSamplesDirectory is { } directory)
        {
            data.Add(Path.Combine(directory, "test-sample.json"), 1);
        }

        return data;
    }

    [Fact]
    public void GetResultDeserializesPartialFailureMessagesAndMetadata()
    {
        DscConfigurationGetResult? result = JsonSerializer.Deserialize(
            TestInputs.Read("get.json"),
            DscJsonSerializerContext.Default.DscConfigurationGetResult);

        Assert.NotNull(result);
        Assert.True(result.HadErrors);
        DscResourceMessage message = Assert.Single(result.Messages);
        Assert.Equal(DscMessageLevel.Warning, message.Level);
        Assert.Contains("could not", message.Message, StringComparison.Ordinal);
        Assert.True(result.Outputs!["partial"].GetBoolean());
        Assert.Equal("3.2.3", result.Metadata!.MicrosoftDsc!.Version);
        Assert.Equal(DscOperation.Get, result.Metadata.MicrosoftDsc.Operation);

        DscChildResults<DscGetResponse> group = Assert.IsType<DscChildResults<DscGetResponse>>(result.Results[0].Result);
        DscLeafResult<DscGetResponse> leaf = Assert.IsType<DscLeafResult<DscGetResponse>>(group.Results[0].Result);
        Assert.True(leaf.Response.ActualState.GetProperty("installed").GetBoolean());
    }

    [Fact]
    public void TestResultDeserializesDriftAndEmptyGroups()
    {
        DscConfigurationTestResult? result = JsonSerializer.Deserialize(
            TestInputs.Read("test.json"),
            DscJsonSerializerContext.Default.DscConfigurationTestResult);

        Assert.NotNull(result);
        Assert.False(result.HadErrors);
        Assert.Equal(DscOperation.Test, result.ExecutionInformation!.Operation);

        DscChildResults<DscTestResponse> include = Assert.IsType<DscChildResults<DscTestResponse>>(result.Results[0].Result);
        DscChildResults<DscTestResponse> nested = Assert.IsType<DscChildResults<DscTestResponse>>(include.Results[0].Result);
        DscChildResults<DscTestResponse> empty = Assert.IsType<DscChildResults<DscTestResponse>>(include.Results[1].Result);

        Assert.Empty(empty.Results);
        Assert.True(Assert.IsType<DscLeafResult<DscTestResponse>>(nested.Results[0].Result).Response.InDesiredState);
        DscTestResponse drifted = Assert.IsType<DscLeafResult<DscTestResponse>>(nested.Results[1].Result).Response;
        Assert.False(drifted.InDesiredState);
        Assert.Equal("value", Assert.Single(drifted.DifferingProperties));
    }

    [Fact]
    public void SetResultDeserializesWhatIfAndChangedProperties()
    {
        DscConfigurationSetResult? result = JsonSerializer.Deserialize(
            TestInputs.Read("set.json"),
            DscJsonSerializerContext.Default.DscConfigurationSetResult);

        Assert.NotNull(result);
        Assert.Equal(DscExecutionKind.WhatIf, result.ExecutionInformation!.ExecutionType);
        Assert.True(result.ExecutionInformation.WhatIf!.Value.GetBoolean());

        DscChildResults<DscSetResponse> group = Assert.IsType<DscChildResults<DscSetResponse>>(result.Results[0].Result);
        DscSetResponse first = Assert.IsType<DscLeafResult<DscSetResponse>>(group.Results[0].Result).Response;
        DscSetResponse second = Assert.IsType<DscLeafResult<DscSetResponse>>(group.Results[1].Result).Response;
        DscSetResponse third = Assert.IsType<DscLeafResult<DscSetResponse>>(group.Results[2].Result).Response;
        DscSetResponse fourth = Assert.IsType<DscLeafResult<DscSetResponse>>(group.Results[3].Result).Response;

        Assert.Equal("value", Assert.Single(first.ChangedProperties!));
        Assert.Null(second.ChangedProperties);
        Assert.Null(third.ChangedProperties);
        Assert.Empty(fourth.ChangedProperties!);
        Assert.Equal(JsonValueKind.Null, second.BeforeState.ValueKind);
        Assert.False(third.BeforeState.GetBoolean());
        Assert.True(third.AfterState.GetBoolean());
    }

    [Theory]
    [MemberData(nameof(TestInputsForParsing))]
    public void DeserializesTestFixturesAndOptionalOriginalSample(string path, int expectedRootResults)
    {
        DscConfigurationTestResult? result = JsonSerializer.Deserialize(
            File.ReadAllText(path),
            DscJsonSerializerContext.Default.DscConfigurationTestResult);

        Assert.NotNull(result);
        Assert.Equal(expectedRootResults, result.Results.Count);
    }
}