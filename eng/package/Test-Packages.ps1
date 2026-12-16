#Requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [string]$Commit,
    [string]$Version
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$runId = [guid]::NewGuid().ToString('N')
$cache = Join-Path $root "artifacts\consumer-cache\$runId"
$toolDir = Join-Path $root "artifacts\tool-smoke\$runId"

Push-Location $root
try {
    if ([string]::IsNullOrEmpty($Commit)) {
        $Commit = (& git rev-parse HEAD).Trim()
        if ($LASTEXITCODE -ne 0) { throw 'Cannot determine the source commit.' }
    }

    if ([string]::IsNullOrEmpty($Version)) {
        $Version = (& dotnet msbuild .\src\Shmuelie.Dsc.Json\Shmuelie.Dsc.Json.csproj `
            -nologo "-p:Configuration=$Configuration" -getProperty:PackageVersion).Trim()
        if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($Version)) {
            throw 'Cannot determine the project-owned package version.'
        }
    }

    $policyPath = Join-Path $root 'package-policy.json'
    $policies = @(Get-Content -LiteralPath $policyPath -Raw | ConvertFrom-Json)
    $artifacts = Join-Path $root 'artifacts\packages'

    $expectedFiles = @(
        foreach ($policy in $policies) {
            "$($policy.packageId).$Version.nupkg"
            if ($policy.kind -ceq 'library') {
                "$($policy.packageId).$Version.snupkg"
            }
        }
    )
    $actualFiles = @(Get-ChildItem -LiteralPath $artifacts -File |
        Where-Object { $_.Extension -in '.nupkg', '.snupkg' } |
        Select-Object -ExpandProperty Name)

    if ((($actualFiles | Sort-Object -CaseSensitive) -join "`n") -cne
        (($expectedFiles | Sort-Object -CaseSensitive) -join "`n")) {
        throw "Expected exact package/symbol set for version '$Version'. Remove stale archives and repack.`nExpected:`n$($expectedFiles | Sort-Object | Out-String)`nActual:`n$($actualFiles | Sort-Object | Out-String)"
    }

    foreach ($policy in $policies) {
        & (Join-Path $PSScriptRoot 'Test-LibraryPackage.ps1') `
            -ArtifactDirectory $artifacts `
            -PolicyPath $policyPath `
            -Commit $Commit `
            -PackageId $policy.packageId `
            -ExpectedVersion $Version
    }

    # Isolated library consumer smoke test (local feed only)
    $consumer = '.\eng\consumer\Shmuelie.Dsc.PackageSmoke.csproj'
    & dotnet restore $consumer --configfile .\eng\consumer\NuGet.Config --packages $cache "-p:DscPackageVersion=$Version"
    if ($LASTEXITCODE -ne 0) { throw 'Local-package consumer restore failed.' }

    $assets = Get-Content -LiteralPath .\eng\consumer\obj\project.assets.json -Raw | ConvertFrom-Json
    $expectedLibraries = @($policies | Where-Object kind -CEQ 'library' | ForEach-Object { "$($_.packageId)/$Version" })
    $actualLibraries = @($assets.libraries.PSObject.Properties.Name)
    if ((($actualLibraries | Sort-Object -CaseSensitive) -join "`n") -cne
        (($expectedLibraries | Sort-Object -CaseSensitive) -join "`n")) {
        throw "Consumer did not resolve exact local library packages.`nExpected:`n$($expectedLibraries | Sort-Object | Out-String)`nActual:`n$($actualLibraries | Sort-Object | Out-String)"
    }
    foreach ($library in $assets.libraries.PSObject.Properties.Value) {
        if ($library.type -cne 'package') {
            throw 'The consumer must use packages, not project references.'
        }
    }

    & dotnet run --project $consumer --configuration $Configuration --no-restore "-p:DscPackageVersion=$Version"
    if ($LASTEXITCODE -ne 0) { throw 'Local-package consumer execution failed.' }

    # Isolated .NET tool install & execution smoke test
    New-Item -ItemType Directory -Force -Path $toolDir | Out-Null
    & dotnet tool install Shmuelie.Dsc.ResourceGen `
        --version $Version `
        --tool-path $toolDir `
        --configfile .\eng\consumer\NuGet.Config
    if ($LASTEXITCODE -ne 0) { throw 'Local-package dotnet tool install failed.' }

    $toolExe = if ($IsWindows) { Join-Path $toolDir 'dsc-resourcegen.exe' } else { Join-Path $toolDir 'dsc-resourcegen' }
    if (-not (Test-Path -LiteralPath $toolExe)) {
        throw "Expected installed tool command at '$toolExe'."
    }

    $sampleSchema = '{"type":"object","properties":{"name":{"type":"string"}},"required":["name"]}'
    $generated = $sampleSchema | & $toolExe generate --resource-type Contoso.Example/Widget --schema - --namespace Contoso.Dsc
    if ($LASTEXITCODE -ne 0) { throw 'dsc-resourcegen smoke execution failed.' }
    $generatedText = $generated -join "`n"
    if ($generatedText -notmatch 'namespace Contoso\.Dsc' -or $generatedText -notmatch 'WidgetResource') {
        throw 'dsc-resourcegen did not emit expected C# resource output.'
    }

    Write-Host "All $($policies.Count) package archives, isolated consumer, and dsc-resourcegen tool smoke tests passed."
} finally {
    Pop-Location
    if (Test-Path -LiteralPath $cache) {
        Remove-Item -LiteralPath $cache -Recurse -Force
    }
    if (Test-Path -LiteralPath $toolDir) {
        Remove-Item -LiteralPath $toolDir -Recurse -Force
    }
}
