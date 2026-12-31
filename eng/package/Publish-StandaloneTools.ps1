#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('win-x64', 'win-arm64', 'linux-x64', 'linux-arm64', 'osx-arm64')]
    [string]$Runtime,

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [string[]]$PackageIds,

    [string]$Version,

    [string]$OutputDirectory,

    [switch]$SkipSmokeTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..' '..'))
$outDir = if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    Join-Path $root 'artifacts' 'standalone'
} else {
    [IO.Path]::GetFullPath($OutputDirectory)
}
$runId = [guid]::NewGuid().ToString('N')
$workDir = Join-Path $root 'artifacts' 'standalone-work' $runId

function Invoke-NativeTool {
    param(
        [Parameter(Mandatory)][string]$ExecutablePath,
        [Parameter(Mandatory)][string[]]$Arguments,
        [string]$StandardInput
    )

    $psi = [Diagnostics.ProcessStartInfo]::new()
    $psi.FileName = $ExecutablePath
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.RedirectStandardInput = ($null -ne $StandardInput)
    foreach ($arg in $Arguments) {
        [void]$psi.ArgumentList.Add($arg)
    }

    # Clear .NET runtime discovery hints to verify true standalone NativeAOT execution.
    [void]$psi.Environment.Remove('DOTNET_ROOT')
    [void]$psi.Environment.Remove('DOTNET_ROOT_X64')
    [void]$psi.Environment.Remove('DOTNET_ROOT_ARM64')

    $proc = [Diagnostics.Process]::new()
    $proc.StartInfo = $psi
    try {
        [void]$proc.Start()
        if ($null -ne $StandardInput) {
            $proc.StandardInput.Write($StandardInput)
            $proc.StandardInput.Close()
        }

        $stdoutTask = $proc.StandardOutput.ReadToEndAsync()
        $stderrTask = $proc.StandardError.ReadToEndAsync()
        $proc.WaitForExit()

        return [PSCustomObject]@{
            ExitCode = $proc.ExitCode
            StdOut   = $stdoutTask.GetAwaiter().GetResult()
            StdErr   = $stderrTask.GetAwaiter().GetResult()
        }
    } finally {
        $proc.Dispose()
    }
}

Push-Location $root
try {
    $policyPath = Join-Path $root 'package-policy.json'
    $policies = @(Get-Content -LiteralPath $policyPath -Raw | ConvertFrom-Json)
    $tools = @(
        $policies | Where-Object {
            $_.kind -ceq 'dotnetTool' `
                -and $null -ne $_.PSObject.Properties['standaloneRids'] `
                -and ($_.standaloneRids -contains $Runtime) `
                -and ($null -eq $PackageIds -or $PackageIds.Count -eq 0 -or ($PackageIds -contains $_.packageId))
        }
    )

    if ($tools.Count -eq 0) {
        $filterNote = if ($null -ne $PackageIds -and $PackageIds.Count -gt 0) { " matching PackageIds '$($PackageIds -join ', ')'" } else { '' }
        throw "No hosted DSC tools in package-policy.json declare standalone support for runtime '$Runtime'$filterNote."
    }

    if (-not [string]::IsNullOrWhiteSpace($Version) -and $tools.Count -gt 1) {
        throw 'Parameter -Version override can only be used when publishing a single package via -PackageIds.'
    }

    $overrides = $null
    if (-not [string]::IsNullOrWhiteSpace($Version)) {
        $overrides = @{ $tools[0].packageId = $Version }
    }

    $packageVersions = & (Join-Path $PSScriptRoot 'Get-PackageVersions.ps1') `
        -RepositoryRoot $root `
        -Configuration $Configuration `
        -Overrides $overrides

    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    New-Item -ItemType Directory -Force -Path $workDir | Out-Null

    $isWindowsRid = $Runtime.StartsWith('win-', [StringComparison]::OrdinalIgnoreCase)
    $licensePath = Join-Path $root 'LICENSE'

    foreach ($tool in $tools) {
        $packageId = $tool.packageId
        $cmdName = $tool.toolCommandName
        $toolVersion = [string]$packageVersions[$packageId]
        $expectedShortVersion = ($toolVersion -split '[-+]')[0]
        $projDir = Join-Path $root 'src' $packageId
        $csproj = Join-Path $projDir "$packageId.csproj"
        $readmePath = Join-Path $projDir 'README.md'

        if (-not (Test-Path -LiteralPath $csproj)) {
            throw "Tool project not found: '$csproj'."
        }

        $publishDir = Join-Path $workDir "$cmdName-$Runtime-publish"
        $stageDir = Join-Path $workDir "$cmdName-$Runtime-stage"
        New-Item -ItemType Directory -Force -Path $publishDir | Out-Null
        New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

        Write-Host "Publishing NativeAOT standalone binary for $packageId ($cmdName) [$Runtime] v$toolVersion..."
        & dotnet publish $csproj `
            --configuration $Configuration `
            --runtime $Runtime `
            --disable-build-servers `
            '-p:StandaloneAot=true' `
            "-p:Version=$toolVersion" `
            '-p:DebugType=none' `
            '-p:DebugSymbols=false' `
            '-p:StripSymbols=true' `
            '-p:TreatWarningsAsErrors=true' `
            '-p:TrimmerSingleWarn=false' `
            --output $publishDir
        if ($LASTEXITCODE -ne 0) {
            throw "NativeAOT publish failed for '$packageId' ($Runtime)."
        }

        $exeName = if ($isWindowsRid) { "$cmdName.exe" } else { $cmdName }
        $publishedExe = Join-Path $publishDir $exeName
        if (-not (Test-Path -LiteralPath $publishedExe)) {
            throw "Expected NativeAOT executable '$publishedExe' was not produced."
        }

        $managedDlls = @(Get-ChildItem -LiteralPath $publishDir -Filter '*.dll' -File)
        if ($managedDlls.Count -gt 0) {
            $dllNames = ($managedDlls | Select-Object -ExpandProperty Name) -join ', '
            throw "Unexpected managed assembly files in NativeAOT output for '$packageId': $dllNames"
        }

        $stagedExe = Join-Path $stageDir $exeName
        Copy-Item -LiteralPath $publishedExe -Destination $stagedExe
        Copy-Item -LiteralPath $readmePath -Destination (Join-Path $stageDir 'README.md')
        Copy-Item -LiteralPath $licensePath -Destination (Join-Path $stageDir 'LICENSE')

        if (-not $isWindowsRid -and -not $IsWindows) {
            & chmod 0755 $stagedExe
            if ($LASTEXITCODE -ne 0) {
                throw "chmod 0755 failed for '$stagedExe'."
            }
        }

        if (-not $SkipSmokeTest) {
            Write-Host "Smoke-testing standalone binary '$exeName' ($Runtime)..."

            $verResult = Invoke-NativeTool -ExecutablePath $stagedExe -Arguments @('--version')
            if ($verResult.ExitCode -ne 0 -or $verResult.StdOut.Trim() -notlike "$expectedShortVersion*") {
                throw "'$exeName --version' failed (exit $($verResult.ExitCode)): stdout='$($verResult.StdOut.Trim())' stderr='$($verResult.StdErr.Trim())'"
            }

            $manifestPrint = Invoke-NativeTool -ExecutablePath $stagedExe -Arguments @('manifest', 'print')
            if ($manifestPrint.ExitCode -ne 0) {
                throw "'$exeName manifest print' failed (exit $($manifestPrint.ExitCode)): $($manifestPrint.StdErr.Trim())"
            }
            $parsedManifests = $manifestPrint.StdOut | ConvertFrom-Json
            if ($null -eq $parsedManifests.resources -or $parsedManifests.resources.Count -lt 1) {
                throw "'$exeName manifest print' returned no resources."
            }

            # Export individual DSC 3.3-compatible CLI manifests directly into the archive staging folder.
            $manifestExport = Invoke-NativeTool -ExecutablePath $stagedExe -Arguments @('manifest', 'export', '--dir', $stageDir)
            if ($manifestExport.ExitCode -ne 0) {
                throw "'$exeName manifest export' failed (exit $($manifestExport.ExitCode)): $($manifestExport.StdErr.Trim())"
            }
            $exportedManifests = @(Get-ChildItem -LiteralPath $stageDir -Filter '*.dsc.resource.json' -File)
            if ($exportedManifests.Count -ne $parsedManifests.resources.Count) {
                throw "Expected $($parsedManifests.resources.Count) exported manifests for '$exeName', found $($exportedManifests.Count)."
            }

            $manifestList = Invoke-NativeTool -ExecutablePath $stagedExe -Arguments @('manifest', 'list')
            if ($manifestList.ExitCode -ne 0) {
                throw "'$exeName manifest list' failed (exit $($manifestList.ExitCode)): $($manifestList.StdErr.Trim())"
            }
            foreach ($line in ($manifestList.StdOut -split "`r?`n" | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })) {
                $parts = $line -split "`t"
                if ($parts.Count -lt 2) { continue }
                $subCmd = $parts[1].Trim()
                $schemaResult = Invoke-NativeTool -ExecutablePath $stagedExe -Arguments @($subCmd, 'schema')
                if ($schemaResult.ExitCode -ne 0) {
                    throw "'$exeName $subCmd schema' failed (exit $($schemaResult.ExitCode)): $($schemaResult.StdErr.Trim())"
                }
                $schemaObj = $schemaResult.StdOut | ConvertFrom-Json
                if ($schemaObj.type -cne 'object') {
                    throw "'$exeName $subCmd schema' did not emit an object JSON Schema."
                }
            }

            $rpcPayload = @(
                '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersions":[1]}}'
                '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
                '{"jsonrpc":"2.0","method":"exit"}'
            ) -join "`n"
            $rpcResult = Invoke-NativeTool -ExecutablePath $stagedExe -Arguments @('rpc') -StandardInput "$rpcPayload`n"
            if ($rpcResult.ExitCode -ne 0 -or $rpcResult.StdOut -notmatch '"protocolVersion":1') {
                throw "'$exeName rpc' smoke test failed (exit $($rpcResult.ExitCode)): stdout='$($rpcResult.StdOut.Trim())' stderr='$($rpcResult.StdErr.Trim())'"
            }
        }

        if ($isWindowsRid) {
            $archivePath = Join-Path $outDir "$cmdName-$Runtime.zip"
            if (Test-Path -LiteralPath $archivePath) { Remove-Item -LiteralPath $archivePath -Force }
            Compress-Archive -Path (Join-Path $stageDir '*') -DestinationPath $archivePath -CompressionLevel Optimal
        } else {
            $archivePath = Join-Path $outDir "$cmdName-$Runtime.tar.gz"
            if (Test-Path -LiteralPath $archivePath) { Remove-Item -LiteralPath $archivePath -Force }
            & tar -czf $archivePath -C $stageDir .
            if ($LASTEXITCODE -ne 0) {
                throw "tar archive creation failed for '$archivePath'."
            }
        }

        $hash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
        $sizeMb = [Math]::Round((Get-Item -LiteralPath $archivePath).Length / 1MB, 2)
        Write-Host "Created $(Split-Path -Leaf $archivePath) ($sizeMb MB, sha256: $hash)"
    }

    Write-Host "Published and verified $($tools.Count) standalone NativeAOT tool archive(s) for '$Runtime' in '$outDir'."
} finally {
    Pop-Location
    if (Test-Path -LiteralPath $workDir) {
        Remove-Item -LiteralPath $workDir -Recurse -Force
    }
}
