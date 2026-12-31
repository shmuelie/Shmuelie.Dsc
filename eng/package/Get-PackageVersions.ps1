#Requires -Version 7.4
[CmdletBinding()]
param(
    [string]$RepositoryRoot,
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [hashtable]$Overrides
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = if ([string]::IsNullOrWhiteSpace($RepositoryRoot)) {
    [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..' '..'))
} else {
    [IO.Path]::GetFullPath($RepositoryRoot)
}

$policyPath = Join-Path $root 'package-policy.json'
$policies = @(Get-Content -LiteralPath $policyPath -Raw | ConvertFrom-Json)
$versions = [ordered]@{}

foreach ($policy in $policies) {
    $packageId = $policy.packageId
    if ($null -ne $Overrides -and $Overrides.ContainsKey($packageId)) {
        $ver = [string]$Overrides[$packageId]
    } else {
        $csproj = Join-Path $root 'src' $packageId "$packageId.csproj"
        if (-not (Test-Path -LiteralPath $csproj)) {
            throw "Project file not found for policy package '$packageId': '$csproj'."
        }

        [xml]$xml = Get-Content -LiteralPath $csproj -Raw
        $versionNodes = @($xml.SelectNodes('/Project/PropertyGroup[not(@Condition)]/Version'))
        $ver = $null
        if ($versionNodes.Count -gt 0) {
            $candidate = $versionNodes[$versionNodes.Count - 1].InnerText.Trim()
            if (-not [string]::IsNullOrWhiteSpace($candidate) -and -not $candidate.Contains('$(')) {
                $ver = $candidate
            }
        }

        if ([string]::IsNullOrWhiteSpace($ver)) {
            $ver = (& dotnet msbuild $csproj -nologo "-p:Configuration=$Configuration" -getProperty:PackageVersion).Trim()
            if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($ver)) {
                throw "Cannot determine PackageVersion for '$packageId'."
            }
        }
    }

    if ($ver -cnotmatch '^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$') {
        throw "Resolved version '$ver' for package '$packageId' is not valid SemVer 2.0."
    }

    $versions[$packageId] = $ver
}

return $versions
