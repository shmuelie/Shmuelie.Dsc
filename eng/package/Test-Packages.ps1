#Requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [string]$Commit,
    [hashtable]$VersionOverrides,
    [switch]$SkipAot,
    [string]$AotPackageCache
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..' '..'))
$runId = [guid]::NewGuid().ToString('N')
$cache = Join-Path $root 'artifacts' 'consumer-cache' $runId
$ownsAotCache = [string]::IsNullOrWhiteSpace($AotPackageCache)
$aotCache = if ($ownsAotCache) { Join-Path $root 'artifacts' 'aot-cache' $runId } else { [IO.Path]::GetFullPath($AotPackageCache) }
$aotOut = Join-Path $root 'artifacts' 'aot-smoke' $runId
$toolDir = Join-Path $root 'artifacts' 'tool-smoke' $runId
$versionsPropsPath = Join-Path $cache 'package-versions.props'

Push-Location $root
try {
    if ([string]::IsNullOrEmpty($Commit)) {
        $Commit = (& git rev-parse HEAD).Trim()
        if ($LASTEXITCODE -ne 0) { throw 'Cannot determine the source commit.' }
    }

    $packageVersions = & (Join-Path $PSScriptRoot 'Get-PackageVersions.ps1') `
        -RepositoryRoot $root `
        -Configuration $Configuration `
        -Overrides $VersionOverrides

    $policyPath = Join-Path $root 'package-policy.json'
    $policies = @(Get-Content -LiteralPath $policyPath -Raw | ConvertFrom-Json)
    $artifacts = Join-Path $root 'artifacts' 'packages'

    $expectedFiles = @(
        foreach ($policy in $policies) {
            $pkgVer = [string]$packageVersions[$policy.packageId]
            "$($policy.packageId).$pkgVer.nupkg"
            if ($policy.kind -ceq 'library') {
                "$($policy.packageId).$pkgVer.snupkg"
            }
        }
    )
    $actualFiles = @(Get-ChildItem -LiteralPath $artifacts -File |
        Where-Object { $_.Extension -in '.nupkg', '.snupkg' } |
        Select-Object -ExpandProperty Name)

    if ((($actualFiles | Sort-Object -CaseSensitive) -join "`n") -cne
        (($expectedFiles | Sort-Object -CaseSensitive) -join "`n")) {
        throw "Expected exact package/symbol set for resolved package versions. Remove stale archives and repack.`nExpected:`n$($expectedFiles | Sort-Object | Out-String)`nActual:`n$($actualFiles | Sort-Object | Out-String)"
    }

    foreach ($policy in $policies) {
        $pkgVer = [string]$packageVersions[$policy.packageId]
        & (Join-Path $PSScriptRoot 'Test-LibraryPackage.ps1') `
            -ArtifactDirectory $artifacts `
            -PolicyPath $policyPath `
            -Commit $Commit `
            -PackageId $policy.packageId `
            -ExpectedVersion $pkgVer `
            -PackageVersions $packageVersions
    }

    New-Item -ItemType Directory -Force -Path $cache | Out-Null
    $propsLines = [Collections.Generic.List[string]]::new()
    $propsLines.Add('<Project>')
    $propsLines.Add('  <PropertyGroup>')
    foreach ($entry in $packageVersions.GetEnumerator()) {
        $propName = 'Version_' + ($entry.Key -replace '[.-]', '_')
        $propsLines.Add("    <$propName>$($entry.Value)</$propName>")
    }
    $propsLines.Add('  </PropertyGroup>')
    $propsLines.Add('</Project>')
    [IO.File]::WriteAllText($versionsPropsPath, ($propsLines -join "`n") + "`n", [Text.UTF8Encoding]::new($false))

    # Isolated library consumer smoke test (local feed only)
    $consumerDir = Join-Path $root 'eng' 'consumer'
    $consumer = Join-Path $consumerDir 'Shmuelie.Dsc.PackageSmoke.csproj'
    $consumerNuGetConfig = Join-Path $consumerDir 'NuGet.Config'
    $aotNuGetConfig = Join-Path $consumerDir 'NuGet.Aot.Config'
    $consumerAssetsPath = Join-Path $consumerDir 'obj' 'project.assets.json'

    & dotnet restore $consumer --configfile $consumerNuGetConfig --packages $cache "-p:DscPackageVersionsProps=$versionsPropsPath"
    if ($LASTEXITCODE -ne 0) { throw 'Local-package consumer restore failed.' }

    $assets = Get-Content -LiteralPath $consumerAssetsPath -Raw | ConvertFrom-Json
    $expectedLibraries = @($policies | Where-Object { $_.kind -ceq 'library' -or $_.kind -ceq 'analyzer' } | ForEach-Object { "$($_.packageId)/$($packageVersions[$_.packageId])" })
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

    foreach ($consumerTfm in @('net10.0', 'net11.0')) {
        & dotnet run --project $consumer --framework $consumerTfm --configuration $Configuration --no-restore "-p:DscPackageVersionsProps=$versionsPropsPath"
        if ($LASTEXITCODE -ne 0) { throw "Local-package consumer execution failed for '$consumerTfm'." }
    }

    if (-not $SkipAot) {
        # Real NativeAOT publish & native binary execution smoke test
        $rid = [System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
        $aotRestoreArgs = @(
            'restore', $consumer,
            '--configfile', $aotNuGetConfig,
            '--packages', $aotCache,
            '--runtime', $rid,
            '-p:TargetFramework=net11.0',
            '-p:PublishAot=true',
            "-p:DscPackageVersionsProps=$versionsPropsPath"
        )
        if (-not $ownsAotCache) {
            $aotRestoreArgs += '-p:NuGetAudit=false'
        }
        & dotnet @aotRestoreArgs
        if ($LASTEXITCODE -ne 0) { throw "NativeAOT consumer restore failed for RID '$rid'." }

        $aotAssets = Get-Content -LiteralPath $consumerAssetsPath -Raw | ConvertFrom-Json
        foreach ($policy in ($policies | Where-Object kind -CEQ 'library')) {
            $pkgVer = [string]$packageVersions[$policy.packageId]
            $libKey = "$($policy.packageId)/$pkgVer"
            $libProp = $aotAssets.libraries.PSObject.Properties[$libKey]
            if ($null -eq $libProp -or $libProp.Value.type -cne 'package') {
                throw "NativeAOT consumer did not resolve local library package '$libKey'."
            }

            $nupkgPath = Join-Path $artifacts "$($policy.packageId).$pkgVer.nupkg"
            $expectedHash = [Convert]::ToBase64String([Security.Cryptography.SHA512]::HashData([IO.File]::ReadAllBytes($nupkgPath)))
            if ($libProp.Value.sha512 -cne $expectedHash) {
                throw "NativeAOT consumer resolved '$libKey' with mismatched SHA-512 hash (stale cache entry)."
            }
        }

        & dotnet publish $consumer `
            --framework net11.0 `
            --configuration $Configuration `
            --runtime $rid `
            --no-restore `
            --disable-build-servers `
            '-p:PublishAot=true' `
            '-p:TreatWarningsAsErrors=true' `
            '-p:TrimmerSingleWarn=false' `
            "-p:DscPackageVersionsProps=$versionsPropsPath" `
            --output $aotOut
        if ($LASTEXITCODE -ne 0) { throw "NativeAOT publish failed for RID '$rid'." }

        $aotExe = if ($IsWindows) {
            Join-Path $aotOut 'Shmuelie.Dsc.PackageSmoke.exe'
        } else {
            Join-Path $aotOut 'Shmuelie.Dsc.PackageSmoke'
        }
        if (-not (Test-Path -LiteralPath $aotExe)) {
            throw "Expected NativeAOT executable at '$aotExe'."
        }
        $managedDll = Join-Path $aotOut 'Shmuelie.Dsc.PackageSmoke.dll'
        if (Test-Path -LiteralPath $managedDll) {
            throw "Unexpected managed assembly '$managedDll' in NativeAOT publish output."
        }

        & $aotExe
        if ($LASTEXITCODE -ne 0) { throw "NativeAOT smoke executable failed with exit code $LASTEXITCODE." }
    }

    # Isolated .NET tool install & execution smoke test
    New-Item -ItemType Directory -Force -Path $toolDir | Out-Null
    $resourceGenVersion = [string]$packageVersions['Shmuelie.Dsc.ResourceGen']
    & dotnet tool install Shmuelie.Dsc.ResourceGen `
        --version $resourceGenVersion `
        --tool-path $toolDir `
        --configfile $consumerNuGetConfig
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

    # Smoke-test any hosted DSC v3 resource .NET tools declared in package-policy.json
    $hostedTools = @($policies | Where-Object { $_.kind -ceq 'dotnetTool' -and $_.packageId -cne 'Shmuelie.Dsc.ResourceGen' })
    foreach ($toolPolicy in $hostedTools) {
        $subToolDir = Join-Path $toolDir $toolPolicy.toolCommandName
        New-Item -ItemType Directory -Force -Path $subToolDir | Out-Null
        $toolVersion = [string]$packageVersions[$toolPolicy.packageId]
        & dotnet tool install $toolPolicy.packageId `
            --version $toolVersion `
            --tool-path $subToolDir `
            --configfile $consumerNuGetConfig
        if ($LASTEXITCODE -ne 0) { throw "Local-package dotnet tool install failed for '$($toolPolicy.packageId)'." }

        $hostedExe = if ($IsWindows) { Join-Path $subToolDir "$($toolPolicy.toolCommandName).exe" } else { Join-Path $subToolDir $toolPolicy.toolCommandName }
        if (-not (Test-Path -LiteralPath $hostedExe)) {
            throw "Expected installed tool command at '$hostedExe'."
        }

        $manifestOut = (& $hostedExe manifest print) -join "`n"
        if ($LASTEXITCODE -ne 0) { throw "Tool '$($toolPolicy.toolCommandName)' manifest print failed." }
        $parsedManifests = $manifestOut | ConvertFrom-Json
        if ($null -eq $parsedManifests.resources -or $parsedManifests.resources.Count -lt 1) {
            throw "Tool '$($toolPolicy.toolCommandName)' did not emit any resources in manifest print."
        }

        $rpcRequests = @(
            '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersions":[1]}}'
            '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
            '{"jsonrpc":"2.0","method":"exit"}'
        ) -join "`n"
        $rpcOut = ($rpcRequests | & $hostedExe rpc) -join "`n"
        if ($LASTEXITCODE -ne 0 -or $rpcOut -notmatch '"protocolVersion":1') {
            throw "Tool '$($toolPolicy.toolCommandName)' JSON-RPC initialize/shutdown smoke failed. Output: $rpcOut"
        }
    }

    # Isolated MSBuild ResourceGen.Build consumer smoke test (local feed only, with STJ source generation)
    $msbuildConsumerDir = Join-Path $root 'eng' 'consumer-msbuild'
    $msbuildConsumer = Join-Path $msbuildConsumerDir 'Shmuelie.Dsc.ResourceGenBuildSmoke.csproj'
    $msbuildCache = Join-Path $root 'artifacts' 'msbuild-consumer-cache' $runId
    try {
        & dotnet restore $msbuildConsumer --configfile $consumerNuGetConfig --packages $msbuildCache "-p:DscPackageVersionsProps=$versionsPropsPath"
        if ($LASTEXITCODE -ne 0) { throw 'Local-package MSBuild consumer restore failed.' }

        & dotnet run --project $msbuildConsumer --configuration $Configuration --no-restore --disable-build-servers "-p:DscPackageVersionsProps=$versionsPropsPath"
        if ($LASTEXITCODE -ne 0) { throw 'Local-package MSBuild consumer execution failed.' }
    } finally {
        if (Test-Path -LiteralPath $msbuildCache) {
            Remove-Item -LiteralPath $msbuildCache -Recurse -Force
        }
    }

    $aotNote = if ($SkipAot) { ' (NativeAOT skipped)' } else { ', NativeAOT native binary' }
    Write-Host "All $($policies.Count) package archives, isolated consumer$aotNote, and dsc-resourcegen tool smoke tests passed."
} finally {
    Pop-Location
    if (Test-Path -LiteralPath $cache) {
        Remove-Item -LiteralPath $cache -Recurse -Force
    }
    if ($ownsAotCache -and (Test-Path -LiteralPath $aotCache)) {
        Remove-Item -LiteralPath $aotCache -Recurse -Force
    }
    if (Test-Path -LiteralPath $aotOut) {
        Remove-Item -LiteralPath $aotOut -Recurse -Force
    }
    if (Test-Path -LiteralPath $toolDir) {
        Remove-Item -LiteralPath $toolDir -Recurse -Force
    }
}
