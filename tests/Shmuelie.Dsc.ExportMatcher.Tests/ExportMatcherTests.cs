using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.ExportMatcher.Tests;

public sealed partial class ExportMatcherTests
{
    private static DscConfigurationDocument ParseConfig(string json)
        => JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationDocument)!;

    [Fact]
    public void ExactSubsetWithObservedPropertiesBeatsDriftedCandidate()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Microsoft.DSC/Group",
                  "name": "common",
                  "properties": {
                    "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
                    "resources": [
                      {
                        "type": "Microsoft.WinGet/Package",
                        "name": "git",
                        "properties": { "id": "Microsoft.Git", "source": "winget" }
                      },
                      {
                        "type": "Microsoft.WinGet/Package",
                        "name": "uninstallStore",
                        "properties": { "id": "9WZDNCRFJBMP", "source": "msstore", "_exist": false }
                      }
                    ]
                  }
                }
              ]
            }
            """);

        DscConfigurationDocument exactSubset = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Microsoft.DSC/Include",
                  "name": "Include-0",
                  "properties": {
                    "name": "common",
                    "type": "Microsoft.DSC/Include",
                    "result": {
                      "actualState": [
                        {
                          "name": "git",
                          "type": "Microsoft.WinGet/Package",
                          "result": { "actualState": { "_exist": true, "id": "Microsoft.Git", "source": "winget", "version": "2.56.1" } }
                        },
                        {
                          "name": "uninstallStore",
                          "type": "Microsoft.WinGet/Package",
                          "result": { "actualState": { "_exist": false, "id": "9WZDNCRFJBMP", "source": "msstore" } }
                        }
                      ]
                    }
                  }
                }
              ]
            }
            """);

        DscConfigurationDocument drifted = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Microsoft.DSC/Include",
                  "name": "Include-0",
                  "properties": {
                    "name": "git",
                    "type": "Microsoft.WinGet/Package",
                    "result": { "actualState": { "_exist": true, "id": "Microsoft.Git", "source": "winget" } }
                  }
                },
                {
                  "type": "Microsoft.DSC/Include",
                  "name": "Include-1",
                  "properties": {
                    "name": "uninstallStore",
                    "type": "Microsoft.WinGet/Package",
                    "result": { "actualState": { "_exist": true, "id": "9WZDNCRFJBMP", "source": "msstore" } }
                  }
                }
              ]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("drifted", drifted), new DscExportCandidate("exact", exactSubset)]);

        Assert.Equal("exact", result.BestMatch.Candidate.Id);
        Assert.Equal(1.0, result.BestMatch.Score, precision: 6);
        Assert.Equal(2, result.BestMatch.MatchedResourceCount);
        Assert.Equal(0, result.BestMatch.DriftedResourceCount);

        DscRankedExport second = result.RankedCandidates[1];
        Assert.Equal("drifted", second.Candidate.Id);
        Assert.Equal(1, second.MatchedResourceCount);
        Assert.Equal(1, second.DriftedResourceCount);
        Assert.Equal(1, second.ConflictedPropertyCount);
    }

    [Fact]
    public void DesiredCoverageOutranksExtraResourcesAndExtraResourcesBreakTies()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/A", "name": "a", "properties": { "v": 1 } },
                { "type": "Example/B", "name": "b", "properties": { "v": 2 } }
              ]
            }
            """);

        DscConfigurationDocument oneMatchNoExtras = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/A", "name": "a", "properties": { "v": 1 } }
              ]
            }
            """);

        DscConfigurationDocument twoMatchesTwoExtras = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/A", "name": "a", "properties": { "v": 1 } },
                { "type": "Example/B", "name": "b", "properties": { "v": 2 } },
                { "type": "Example/C", "name": "c1", "properties": { "v": 3 } },
                { "type": "Example/C", "name": "c2", "properties": { "v": 4 } }
              ]
            }
            """);

        DscConfigurationDocument twoMatchesOneExtra = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/A", "name": "a", "properties": { "v": 1 } },
                { "type": "Example/B", "name": "b", "properties": { "v": 2 } },
                { "type": "Example/C", "name": "c1", "properties": { "v": 3 } }
              ]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [
                new DscExportCandidate("partial", oneMatchNoExtras),
                new DscExportCandidate("full-2-extras", twoMatchesTwoExtras),
                new DscExportCandidate("full-1-extra", twoMatchesOneExtra)
            ]);

        Assert.Equal(["full-1-extra", "full-2-extras", "partial"], result.RankedCandidates.Select(static c => c.Candidate.Id).ToArray());
    }

    [Fact]
    public void ImplicitExistenceRuleAndMetadataIgnoranceWorkAsConfigured()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": { "vmCreation": { "osBranch": "main", "configType": "testbox" } },
              "resources": [
                { "type": "Example/Pkg", "name": "pkg", "properties": { "id": "tool" } }
              ]
            }
            """);

        DscConfigurationDocument presentWrongMetadata = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": { "vmCreation": { "osBranch": "other", "configType": "devbox" } },
              "resources": [
                { "type": "Example/Pkg", "name": "pkg", "properties": { "id": "tool", "_exist": true } }
              ]
            }
            """);

        DscConfigurationDocument absentRightMetadata = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": { "vmCreation": { "osBranch": "main", "configType": "testbox" } },
              "resources": [
                { "type": "Example/Pkg", "name": "pkg", "properties": { "id": "tool", "_exist": false } }
              ]
            }
            """);

        DscExportSelectionResult defaultResult = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("absent", absentRightMetadata), new DscExportCandidate("present", presentWrongMetadata)]);

        Assert.Equal("present", defaultResult.BestMatch.Candidate.Id);
        Assert.Equal(1.0, defaultResult.BestMatch.Score, precision: 6);
        Assert.Equal(1, defaultResult.RankedCandidates[1].DriftedResourceCount);

        DscExportSelectionResult relaxedResult = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("absent", absentRightMetadata)],
            new DscExportMatchOptions { EnforceImplicitExistence = false });

        Assert.Equal(1.0, relaxedResult.BestMatch.Score, precision: 6);
        Assert.Equal(1, relaxedResult.BestMatch.MatchedResourceCount);
    }

    [Fact]
    public void ArrayOverlapAndDuplicateNamesScoreProportionally()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Example/Components",
                  "name": "dup",
                  "properties": { "items": ["a", "b", "c"] }
                },
                {
                  "type": "Example/Components",
                  "name": "dup",
                  "properties": { "items": ["x", "y"] }
                }
              ]
            }
            """);

        DscConfigurationDocument twoOfThree = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/Components", "name": "dup", "properties": { "items": ["x", "y"] } },
                { "type": "Example/Components", "name": "dup", "properties": { "items": ["a", "b"] } }
              ]
            }
            """);

        DscConfigurationDocument oneOfThree = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/Components", "name": "dup", "properties": { "items": ["x", "y"] } },
                { "type": "Example/Components", "name": "dup", "properties": { "items": ["a"] } }
              ]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("one-of-three", oneOfThree), new DscExportCandidate("two-of-three", twoOfThree)]);

        Assert.Equal("two-of-three", result.BestMatch.Candidate.Id);
        Assert.True(result.BestMatch.Score > result.RankedCandidates[1].Score);
    }

    [Fact]
    public void ValidatesArgumentsAndHandlesEmptyCandidatesGracefully()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": { "v": 1 } }]
            }
            """);
        DscConfigurationDocument emptyExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": []
            }
            """);

        Assert.Throws<ArgumentException>(() => DscExportMatcher.SelectBestMatch(resolve, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("empty", emptyExport)],
            new DscExportMatchOptions { ExtraResourcePenaltyWeight = -0.1 }));

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(resolve, [new DscExportCandidate("empty", emptyExport)]);
        Assert.Equal(0.0, result.BestMatch.Score);
        Assert.Equal(1, result.BestMatch.MissingResourceCount);
    }

    [Fact]
    public void OptionalRootSamplesAlignAllResourcesAndIdentifyExpectedDrifts()
    {
        string? directory = Environment.GetEnvironmentVariable("DSC_JSON_SAMPLE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        DscConfigurationDocument resolve = ParseConfig(File.ReadAllText(Path.Combine(directory, "resolve-sample.json")));
        DscConfigurationDocument export = ParseConfig(File.ReadAllText(Path.Combine(directory, "export-sample.json")));
        DscConfigurationDocument emptyExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": []
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("empty", emptyExport), new DscExportCandidate("export-sample", export)]);

        Assert.Equal("export-sample", result.BestMatch.Candidate.Id);
        Assert.Equal(10, result.BestMatch.MatchedResourceCount);
        Assert.Equal(2, result.BestMatch.DriftedResourceCount);
        Assert.Equal(0, result.BestMatch.MissingResourceCount);
        Assert.Equal(0, result.BestMatch.ExtraResourceCount);
    }

    [Fact]
    public void EmptyDesiredObjectDoesNotMatchNonObjectObservedState()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": {} }]
            }
            """);

        DscConfigurationDocument nullStateExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": null }]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("null-state", nullStateExport)]);

        Assert.Equal(0.0, result.BestMatch.Score, precision: 6);
        Assert.Equal(1, result.BestMatch.DriftedResourceCount);
        Assert.Equal(1, result.BestMatch.ConflictedPropertyCount);
    }

    [Fact]
    public void ExtraArrayItemsEmitExtraObservedDiffsAndEmptyDesiredArrayUsesSubsetSemantics()
    {
        DscConfigurationDocument resolveNonEmpty = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": { "items": ["a"] } }]
            }
            """);

        DscConfigurationDocument exportTwoItems = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": { "items": ["a", "b"] } }]
            }
            """);

        DscExportSelectionResult nonEmptyResult = DscExportMatcher.SelectBestMatch(
            resolveNonEmpty,
            [new DscExportCandidate("two-items", exportTwoItems)]);

        Assert.Equal(1, nonEmptyResult.BestMatch.MatchedResourceCount);
        Assert.Equal(1, nonEmptyResult.BestMatch.ExtraPropertyCount);
        Assert.Contains(
            nonEmptyResult.BestMatch.ResourceMatches[0].PropertyDiffs,
            static d => d.Kind == DscPropertyDiffKind.ExtraObserved && d.PropertyPath == "items[1]");

        DscConfigurationDocument resolveEmptyArray = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": { "items": [] } }]
            }
            """);

        DscExportSelectionResult emptyResult = DscExportMatcher.SelectBestMatch(
            resolveEmptyArray,
            [new DscExportCandidate("two-items", exportTwoItems)]);

        Assert.Equal(0.9, emptyResult.BestMatch.Score, precision: 6);
        Assert.Equal(1, emptyResult.BestMatch.MatchedResourceCount);
        Assert.Equal(2, emptyResult.BestMatch.ExtraPropertyCount);
    }

    [Fact]
    public void ExtraInExportResourceWithExistFalseRecordsExtraObservedNotConflicted()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": { "v": 1 } }]
            }
            """);

        DscConfigurationDocument export = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/A", "name": "a", "properties": { "v": 1 } },
                { "type": "Example/B", "name": "b", "properties": { "_exist": false, "id": "absent" } }
              ]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("with-absent-extra", export)]);

        Assert.Equal(0, result.BestMatch.ConflictedPropertyCount);
        Assert.Equal(2, result.BestMatch.ExtraPropertyCount);
        DscResourceMatch extraMatch = Assert.Single(
            result.BestMatch.ResourceMatches,
            static m => m.Status == DscResourceMatchStatus.ExtraInExport);
        Assert.All(extraMatch.PropertyDiffs, static d => Assert.Equal(DscPropertyDiffKind.ExtraObserved, d.Kind));
    }

    [Fact]
    public void LargeIntegersBeyondDecimalRangeAreComparedWithoutDoublePrecisionLoss()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Example/Big",
                  "name": "big",
                  "properties": { "id": 184467440737095516161234567890 }
                }
              ]
            }
            """);

        DscConfigurationDocument offByOne = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Example/Big",
                  "name": "big",
                  "properties": { "id": 184467440737095516161234567891 }
                }
              ]
            }
            """);

        DscConfigurationDocument equivalentExponent = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Example/Big",
                  "name": "big",
                  "properties": { "id": 18446744073709551616123456789.0e1 }
                }
              ]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("off-by-one", offByOne), new DscExportCandidate("equiv", equivalentExponent)]);

        Assert.Equal("equiv", result.BestMatch.Candidate.Id);
        Assert.Equal(1.0, result.BestMatch.Score, precision: 6);
        Assert.Equal(1, result.RankedCandidates[1].ConflictedPropertyCount);
    }

    [Fact]
    public void TinyAndHighPrecisionDecimalsAreComparedExactlyWithoutDecimalRounding()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Example/Precision",
                  "name": "tiny",
                  "properties": {
                    "epsilon": 1e-29,
                    "highPrec": 1.00000000000000000000000000001
                  }
                }
              ]
            }
            """);

        // Place drifted candidate FIRST so it would wrongly win an input-order tiebreak if TryGetDecimal rounded both values.
        DscConfigurationDocument driftedExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Example/Precision",
                  "name": "tiny",
                  "properties": {
                    "epsilon": 2e-29,
                    "highPrec": 1.00000000000000000000000000002
                  }
                }
              ]
            }
            """);

        DscConfigurationDocument exactExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Example/Precision",
                  "name": "tiny",
                  "properties": {
                    "epsilon": 0.00000000000000000000000000001,
                    "highPrec": 100000000000000000000000000001e-29
                  }
                }
              ]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("drifted", driftedExport), new DscExportCandidate("exact", exactExport)]);

        Assert.Equal("exact", result.BestMatch.Candidate.Id);
        Assert.Equal(1.0, result.BestMatch.Score, precision: 6);
        Assert.Equal(0, result.BestMatch.ConflictedPropertyCount);

        DscRankedExport driftedRank = result.RankedCandidates[1];
        Assert.Equal("drifted", driftedRank.Candidate.Id);
        Assert.Equal(0.0, driftedRank.Score, precision: 6);
        Assert.Equal(2, driftedRank.ConflictedPropertyCount);
    }

    [Fact]
    public void EmptyResolveScoresAndPermutedArraysRemainInvariant()
    {
        DscConfigurationDocument emptyResolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": []
            }
            """);
        DscConfigurationDocument oneExtra = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": { "v": 1 } }]
            }
            """);

        DscExportSelectionResult emptyResolveResult = DscExportMatcher.SelectBestMatch(
            emptyResolve,
            [new DscExportCandidate("one-extra", oneExtra)]);
        Assert.Equal(1.0 / 1.05, emptyResolveResult.BestMatch.Score, precision: 6);

        DscConfigurationDocument resolvePerm = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": { "items": ["a", "b", "c"] } }]
            }
            """);
        DscConfigurationDocument exportOrder1 = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": { "items": ["b", "a"] } }]
            }
            """);
        DscConfigurationDocument exportOrder2 = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/A", "name": "a", "properties": { "items": ["a", "b"] } }]
            }
            """);

        DscExportSelectionResult permResult = DscExportMatcher.SelectBestMatch(
            resolvePerm,
            [new DscExportCandidate("perm1", exportOrder1), new DscExportCandidate("perm2", exportOrder2)]);
        Assert.Equal(permResult.RankedCandidates[0].Score, permResult.RankedCandidates[1].Score, precision: 6);
    }

    [Fact]
    public void GreedyFallbackAndComparisonBudgetProtectAgainstPathologicalInputs()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/Dup", "name": "same", "properties": { "v": 1 } },
                { "type": "Example/Dup", "name": "same", "properties": { "v": 2 } }
              ]
            }
            """);
        DscConfigurationDocument export = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/Dup", "name": "same", "properties": { "v": 2 } },
                { "type": "Example/Dup", "name": "same", "properties": { "v": 1 } }
              ]
            }
            """);

        DscExportSelectionResult greedyResult = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("export", export)],
            new DscExportMatchOptions { MaxOptimalAssignmentSize = 1 });
        Assert.Equal(1.0, greedyResult.BestMatch.Score, precision: 6);
        Assert.True(((IList<DscRankedExport>)greedyResult.RankedCandidates).IsReadOnly);
        Assert.Throws<NotSupportedException>(() => ((IList<DscRankedExport>)greedyResult.RankedCandidates)[0] = greedyResult.BestMatch);

        Assert.Throws<InvalidOperationException>(() => DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("export", export)],
            new DscExportMatchOptions { MaxPropertyComparisons = 2 }));
    }

    [Fact]
    public void CustomMetadataDocumentsAlignAlongsideStandardDocuments()
    {
        DscConfigurationDocument<CustomDocumentMetadata, CustomResourceMetadata>? resolve = JsonSerializer.Deserialize(
            """
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": { "tag": "target-vm" },
              "resources": [
                {
                  "type": "Example/Container",
                  "name": "outer",
                  "metadata": { "note": "outer-note" },
                  "resources": [
                    {
                      "type": "Example/Pkg",
                      "name": "pkg",
                      "metadata": { "note": "leaf-note" },
                      "properties": { "id": "example.tool" }
                    }
                  ]
                }
              ]
            }
            """,
            MatcherCustomMetadataContext.Default.DscConfigurationDocumentCustomDocumentMetadataCustomResourceMetadata);

        Assert.NotNull(resolve);
        Assert.Equal("target-vm", resolve.Metadata!.Tag);
        Assert.Equal("leaf-note", resolve.Resources[0].Resources![0].Metadata!.Note);

        DscConfigurationDocument matchingExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": { "tag": "different-metadata-ignored" },
              "resources": [
                {
                  "type": "Example/Container",
                  "name": "outer",
                  "metadata": { "note": "ignored-export-note" },
                  "resources": [
                    {
                      "type": "Example/Pkg",
                      "name": "pkg",
                      "properties": { "id": "example.tool", "version": "1.0.0" }
                    }
                  ]
                }
              ]
            }
            """);

        DscConfigurationDocument driftedExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Example/Pkg",
                  "name": "pkg",
                  "properties": { "id": "other.tool" }
                }
              ]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [
                new DscExportCandidate("drifted", driftedExport),
                new DscExportCandidate("matching", matchingExport)
            ]);

        Assert.Equal("matching", result.BestMatch.Candidate.Id);
        Assert.Equal(1.0, result.BestMatch.Score, precision: 6);
        Assert.Equal(2, result.BestMatch.MatchedResourceCount);
    }

    [Fact]
    public void TypedResourceAndGroupDocumentsMatchStandardExports()
    {
        DscTypedConfigurationDocument<DscGroupResource> groupResolve = new()
        {
            Schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
            Resources =
            [
                new DscGroupResource
                {
                    Name = "outer",
                    Properties = new DscConfigurationDocument
                    {
                        Schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
                        Resources =
                        [
                            new DscConfigurationResource
                            {
                                Type = "Example/Pkg",
                                Name = "pkg",
                                Properties = JsonSerializer.SerializeToElement(
                                    new PackageProps { Id = "example.tool" },
                                    MatcherCustomMetadataContext.Default.PackageProps)
                            }
                        ]
                    }
                }
            ]
        };

        DscTypedConfigurationDocument<PackageResource> customSubclassResolve = new()
        {
            Schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
            Resources =
            [
                new PackageResource
                {
                    Name = "pkg",
                    Properties = new PackageProps { Id = "example.tool" }
                }
            ]
        };

        DscConfigurationDocument matchingExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Example/Pkg",
                  "name": "pkg",
                  "properties": { "id": "example.tool", "version": "1.0.0" }
                }
              ]
            }
            """);

        DscExportSelectionResult groupResult = DscExportMatcher.SelectBestMatch(
            groupResolve,
            [new DscExportCandidate("export", matchingExport)]);
        Assert.Equal(1.0, groupResult.BestMatch.Score, precision: 6);
        Assert.Equal(1, groupResult.BestMatch.MatchedResourceCount);

        DscExportSelectionResult customResult = DscExportMatcher.SelectBestMatch(
            customSubclassResolve,
            [new DscExportCandidate("export", matchingExport)]);
        Assert.Equal(1.0, customResult.BestMatch.Score, precision: 6);
        Assert.Equal(1, customResult.BestMatch.MatchedResourceCount);
    }

    [Fact]
    public void ExportMatcherResultModelsImplementStructuralIEquatableAndHashCode()
    {
        DscConfigurationDocument resolveA = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/Pkg", "name": "pkg", "properties": { "id": "example.tool", "count": 1 } }]
            }
            """);
        DscConfigurationDocument resolveB = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/Pkg", "name": "pkg", "properties": { "id": "example.tool", "count": 1.0 } }]
            }
            """);
        DscConfigurationDocument resolveReordered = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/Pkg", "name": "pkg", "properties": { "count": 1.0, "id": "example.tool" } }]
            }
            """);
        Assert.Equal(resolveA, resolveReordered);
        Assert.Equal(resolveA.GetHashCode(), resolveReordered.GetHashCode());

        DscConfigurationDocument exportA = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/Pkg", "name": "pkg", "properties": { "id": "example.tool", "count": 1, "version": "1.0" } }]
            }
            """);
        DscConfigurationDocument exportB = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [{ "type": "Example/Pkg", "name": "pkg", "properties": { "id": "example.tool", "count": 1.0, "version": "1.0" } }]
            }
            """);

        DscExportSelectionResult resultA = DscExportMatcher.SelectBestMatch(resolveA, [new DscExportCandidate("exp", exportA)]);
        DscExportSelectionResult resultB = DscExportMatcher.SelectBestMatch(resolveB, [new DscExportCandidate("exp", exportB)]);

        Assert.True(resultA == resultB);
        Assert.False(resultA != resultB);
        Assert.True(resultA.Equals(resultB));
        Assert.True(((IEquatable<DscExportSelectionResult>)resultA).Equals(resultB));
        Assert.Equal(resultA.GetHashCode(), resultB.GetHashCode());
        Assert.True(resultA.BestMatch == resultB.BestMatch);
        Assert.Equal(resultA.BestMatch, resultB.BestMatch);
        Assert.Equal(resultA.BestMatch.GetHashCode(), resultB.BestMatch.GetHashCode());
        Assert.Equal(resultA.BestMatch.ResourceMatches[0], resultB.BestMatch.ResourceMatches[0]);
        Assert.Equal(resultA.BestMatch.ResourceMatches[0].GetHashCode(), resultB.BestMatch.ResourceMatches[0].GetHashCode());
        Assert.Equal(resultA.BestMatch.ResourceMatches[0].PropertyDiffs[0], resultB.BestMatch.ResourceMatches[0].PropertyDiffs[0]);
        Assert.Equal(
            resultA.BestMatch.ResourceMatches[0].PropertyDiffs[0].GetHashCode(),
            resultB.BestMatch.ResourceMatches[0].PropertyDiffs[0].GetHashCode());
    }

    [Fact]
    public void MissingInExportResourcesEmitOnlyMissingDiffsAndZeroConflictedCount()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/A", "name": "a", "properties": { "v": 1, "enabled": true } },
                { "type": "Example/B", "name": "b1", "properties": { "id": "first" } },
                { "type": "Example/B", "name": "b2", "properties": { "id": "second", "tag": "extra" } }
              ]
            }
            """);

        DscConfigurationDocument partialExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                { "type": "Example/B", "name": "b1", "properties": { "id": "first" } }
              ]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("partial", partialExport)]);

        DscRankedExport ranked = result.BestMatch;
        Assert.Equal(1, ranked.MatchedResourceCount);
        Assert.Equal(2, ranked.MissingResourceCount);
        Assert.Equal(0, ranked.ConflictedPropertyCount);
        Assert.Equal(4, ranked.MissingPropertyCount);

        DscResourceMatch[] missingMatches = ranked.ResourceMatches
            .Where(static m => m.Status == DscResourceMatchStatus.MissingInExport)
            .ToArray();
        Assert.Equal(2, missingMatches.Length);
        Assert.All(missingMatches, static m => Assert.All(m.PropertyDiffs, static d => Assert.Equal(DscPropertyDiffKind.Missing, d.Kind)));
    }

    [Fact]
    public void AssertionWrapperResourcesUnwrapNestedResources()
    {
        DscConfigurationDocument resolve = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Microsoft.DSC/Assertion",
                  "name": "osCheck",
                  "properties": {
                    "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
                    "resources": [
                      {
                        "type": "Microsoft/OSInfo",
                        "name": "windowsOnly",
                        "properties": { "family": "Windows" }
                      }
                    ]
                  }
                }
              ]
            }
            """);

        DscConfigurationDocument matchingExport = ParseConfig("""
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "resources": [
                {
                  "type": "Microsoft/OSInfo",
                  "name": "windowsOnly",
                  "properties": { "family": "Windows", "version": "10.0.26100" }
                }
              ]
            }
            """);

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            resolve,
            [new DscExportCandidate("export", matchingExport)]);

        Assert.Equal(1.0, result.BestMatch.Score, precision: 6);
        Assert.Equal(1, result.BestMatch.MatchedResourceCount);
        Assert.Equal(0, result.BestMatch.MissingResourceCount);
        Assert.Equal("Microsoft/OSInfo", Assert.Single(result.BestMatch.ResourceMatches).Type);
    }

    private sealed record PackageProps
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }
    }

    private sealed record PackageResource : DscConfigurationResourceBase
    {
        [SetsRequiredMembers]
        public PackageResource()
        {
            Type = "Example/Pkg";
        }

        [JsonPropertyName("properties")]
        public PackageProps? Properties { get; init; }

        protected override JsonElement? GetProperties()
        {
            return Properties is null
                ? null
                : JsonSerializer.SerializeToElement(Properties, MatcherCustomMetadataContext.Default.PackageProps);
        }
    }

    private sealed record CustomDocumentMetadata : DscMetadata
    {
        [JsonPropertyName("tag")]
        public string? Tag { get; init; }
    }

    private sealed record CustomResourceMetadata : DscMetadata
    {
        [JsonPropertyName("note")]
        public string? Note { get; init; }
    }

    [JsonSourceGenerationOptions(RespectNullableAnnotations = true)]
    [JsonSerializable(typeof(PackageProps))]
    [JsonSerializable(typeof(DscConfigurationDocument<CustomDocumentMetadata, CustomResourceMetadata>))]
    private sealed partial class MatcherCustomMetadataContext : JsonSerializerContext;
}