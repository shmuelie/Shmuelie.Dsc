using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for DSC configuration documents and operation results.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DscConfigurationDocument))]
[JsonSerializable(typeof(DscConfigurationGetResult))]
[JsonSerializable(typeof(DscConfigurationTestResult))]
[JsonSerializable(typeof(DscConfigurationSetResult))]
[JsonSerializable(typeof(DscConfigurationResource))]
[JsonSerializable(typeof(DscGroupResource))]
[JsonSerializable(typeof(DscIncludeResource))]
[JsonSerializable(typeof(DscIncludeProperties))]
[JsonSerializable(typeof(DscConfigurationDirectives))]
[JsonSerializable(typeof(DscResourceDirectives))]
[JsonSerializable(typeof(DscCopy))]
[JsonSerializable(typeof(DscUserFunction))]
[JsonSerializable(typeof(DscUserFunctionDefinition))]
[JsonSerializable(typeof(DscUserFunctionParameter))]
[JsonSerializable(typeof(DscUserFunctionOutput))]
[JsonSerializable(typeof(DscParameter))]
[JsonSerializable(typeof(DscOutput))]
[JsonSerializable(typeof(DscRestartRequired))]
[JsonSerializable(typeof(DscRestartProcess))]
[JsonSerializable(typeof(DscResourceResult<DscGetResponse>))]
[JsonSerializable(typeof(DscResourceResult<DscTestResponse>))]
[JsonSerializable(typeof(DscResourceResult<DscSetResponse>))]
[JsonSerializable(typeof(DscResult<DscGetResponse>))]
[JsonSerializable(typeof(DscResult<DscTestResponse>))]
[JsonSerializable(typeof(DscResult<DscSetResponse>))]
[JsonSerializable(typeof(DscLeafResult<DscGetResponse>))]
[JsonSerializable(typeof(DscLeafResult<DscTestResponse>))]
[JsonSerializable(typeof(DscLeafResult<DscSetResponse>))]
[JsonSerializable(typeof(DscChildResults<DscGetResponse>))]
[JsonSerializable(typeof(DscChildResults<DscTestResponse>))]
[JsonSerializable(typeof(DscChildResults<DscSetResponse>))]
[JsonSerializable(typeof(IReadOnlyList<DscResourceResult<DscGetResponse>>))]
[JsonSerializable(typeof(IReadOnlyList<DscResourceResult<DscTestResponse>>))]
[JsonSerializable(typeof(IReadOnlyList<DscResourceResult<DscSetResponse>>))]
[JsonSerializable(typeof(DscGetResponse))]
[JsonSerializable(typeof(DscTestResponse))]
[JsonSerializable(typeof(DscSetResponse))]
[JsonSerializable(typeof(DscResourceMessage))]
[JsonSerializable(typeof(DscMetadata))]
[JsonSerializable(typeof(DscExecutionInformation))]
[JsonSerializable(typeof(DscOperation))]
[JsonSerializable(typeof(DscExecutionKind))]
[JsonSerializable(typeof(DscSecurityContextKind))]
[JsonSerializable(typeof(DscMessageLevel))]
[JsonSerializable(typeof(DscResourceDiscoveryMode))]
[JsonSerializable(typeof(DscCopyMode))]
[JsonSerializable(typeof(DscDataType))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, JsonElement>))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, DscParameter>))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, DscOutput>))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, DscUserFunctionDefinition>))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(Dictionary<string, JsonElement>))]
public sealed partial class DscJsonSerializerContext : JsonSerializerContext;