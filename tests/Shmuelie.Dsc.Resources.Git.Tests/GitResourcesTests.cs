using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.ExportMatcher;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Git.Tests;

public sealed class GitResourcesTests
{
    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            GitResourcesJsonSerializerContext.Default,
            DscJsonSerializerContext.Default)
    };

    [Fact]
    public void ConstructorSetsResourceTypeAndDeserializeRequiresType()
    {
        Assert.Equal(GitCloneResource.ResourceType, new GitCloneResource { Name = "git" }.Type);
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize("""{"name":"missingType"}""", GitResourcesJsonSerializerContext.Default.GitCloneResource));
    }

    [Fact]
    public void GitCloneRoundTripsWithoutReflectionAndSupportsStructuralEquality()
    {
        GitCloneResource resource = new()
        {
            Name = "Repo",
            Properties = new GitCloneProperties
            {
                Url = "https://github.com/example/repo.git",
                Path = @"C:\src\repo",
                Branch = "main",
                Depth = 1,
                Exist = true,
                InDesiredState = true,
                Metadata = JsonDocument.Parse("""{"source":"diagnostic"}""").RootElement.Clone()
            }
        };

        string json = JsonSerializer.Serialize(resource, CombinedOptions);
        GitCloneResource? roundTripped = JsonSerializer.Deserialize(
            json,
            GitResourcesJsonSerializerContext.Default.GitCloneResource);

        Assert.Equal(resource, roundTripped);
        Assert.Equal(resource.GetHashCode(), roundTripped!.GetHashCode());
    }

    [Fact]
    public void TypedGitCloneMatchesExportedDocumentViaExportMatcher()
    {
        const string schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

        DscTypedConfigurationDocument<GitCloneResource> desired = new()
        {
            Schema = schema,
            Resources =
            [
                new GitCloneResource
                {
                    Name = "Repo",
                    Properties = new GitCloneProperties
                    {
                        Url = "https://github.com/example/repo.git",
                        Branch = "main"
                    }
                }
            ]
        };

        DscTypedConfigurationDocument<GitCloneResource> exported = new()
        {
            Schema = schema,
            Resources =
            [
                new GitCloneResource
                {
                    Name = "Repo",
                    Properties = new GitCloneProperties
                    {
                        Url = "https://github.com/example/repo.git",
                        Branch = "main",
                        Path = @"C:\src\repo"
                    }
                }
            ]
        };

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            desired,
            [new DscExportCandidate("export-1", exported)]);

        DscResourceMatch match = Assert.Single(result.BestMatch.ResourceMatches);
        Assert.Equal(DscResourceMatchStatus.Matched, match.Status);
    }
}
