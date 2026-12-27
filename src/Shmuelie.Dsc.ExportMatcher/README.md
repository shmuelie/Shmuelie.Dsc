# Shmuelie.Dsc.ExportMatcher

A portable .NET 10 & .NET 11 in-memory library that ranks candidate DSC v3 export
configurations against a target resolved configuration using resource and
property similarity. It depends only on `Shmuelie.Dsc.Json`, declares
`IsAotCompatible=true`, and never invokes DSC or modifies host state.

## Installation

```powershell
dotnet add package Shmuelie.Dsc.ExportMatcher
```

## Usage

```csharp
using System.Text.Json;
using Shmuelie.Dsc.ExportMatcher;
using Shmuelie.Dsc.Json;

DscConfigurationDocument resolve = JsonSerializer.Deserialize(
    File.ReadAllText("resolve.json"),
    DscJsonSerializerContext.Default.DscConfigurationDocument)!;
DscConfigurationDocument exportA = JsonSerializer.Deserialize(
    File.ReadAllText("export-a.json"),
    DscJsonSerializerContext.Default.DscConfigurationDocument)!;
DscConfigurationDocument exportB = JsonSerializer.Deserialize(
    File.ReadAllText("export-b.json"),
    DscJsonSerializerContext.Default.DscConfigurationDocument)!;

DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
    resolve,
    [
        new DscExportCandidate("export-a", exportA),
        new DscExportCandidate("export-b", exportB)
    ]);

Console.WriteLine($"Winner: {result.BestMatch.Candidate.Id} ({result.BestMatch.Score:F4})");
```

## Matching semantics

- **Resources only:** Document metadata and `executionInformation` are ignored during
  scoring. Custom `DscConfigurationResourceBase` subclasses participate in scoring
  when they override `GetProperties()`.
- **Desired subset comparison:** Resolved properties and arrays are checked against
  each export's `actualState` (or direct `properties` in flat exports). Extra
  observed properties or array items do not cause drift; conflicting or missing
  desired values do.
- **Duplicate & fuzzy resource pairing:** Unique `(Type, Name)` pairs match first;
  remaining same-type resources and non-identical array elements use optimal
  bipartite assignment (with a deterministic greedy fallback above
  `MaxOptimalAssignmentSize`, default `64`, and a per-candidate comparison budget
  `MaxPropertyComparisons`, default `100000`).
- **Implicit `_exist`:** When a resolved resource omits `_exist`, an export with
  `_exist: false` is recorded as drifted unless `EnforceImplicitExistence` is disabled.
- **Extra export resources:** Unmatched extra resources apply a configurable score
  penalty (`ExtraResourcePenaltyWeight`, default `0.05`).
- **Structural `IEquatable<T>`:** All selection, ranking, resource-match, and
  property-diff records implement structural `Equals` and matching `GetHashCode()`.
