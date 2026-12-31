#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ArtifactDirectory,
    [Parameter(Mandatory)][string]$PolicyPath,
    [Parameter(Mandatory)][string]$Commit,
    [Parameter(Mandatory)][string]$PackageId,
    [Parameter(Mandatory)][string]$ExpectedVersion,
    [System.Collections.IDictionary]$PackageVersions
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$policies = @(Get-Content -LiteralPath $PolicyPath -Raw | ConvertFrom-Json)
$matchingPolicies = @($policies | Where-Object packageId -CEQ $PackageId)
if ($matchingPolicies.Count -ne 1) {
    throw "Expected exactly one policy for package '$PackageId'."
}
$policy = $matchingPolicies[0]

if ($policy.packageId -notmatch '^[A-Za-z0-9_][A-Za-z0-9_.-]*$' -or
    $policy.repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$' -or
    $Commit -cnotmatch '^[0-9a-f]{40}$' -or
    $ExpectedVersion -notmatch '^[0-9A-Za-z.+-]+$') {
    throw 'Invalid package policy, version, or source commit.'
}

$packages = @(Get-ChildItem -LiteralPath $ArtifactDirectory -File | Where-Object Name -CEQ "$PackageId.$ExpectedVersion.nupkg")
if ($packages.Count -ne 1) {
    throw "Expected exactly one package archive for '$PackageId.$ExpectedVersion.nupkg'."
}

function Read-ZipXml {
    param($Entry)
    if ($null -eq $Entry) { throw 'Required XML entry is missing.' }
    $settings = [Xml.XmlReaderSettings]::new()
    $settings.DtdProcessing = [Xml.DtdProcessing]::Prohibit
    $stream = $Entry.Open()
    $reader = [Xml.XmlReader]::Create($stream, $settings)
    try {
        $xml = [Xml.XmlDocument]::new()
        $xml.XmlResolver = $null
        $xml.Load($reader)
        return ,$xml
    } finally {
        $reader.Dispose()
        $stream.Dispose()
    }
}

function Get-RequiredMetadata {
    param($Metadata, [string]$Name)
    $nodes = @($Metadata.SelectNodes("*[local-name()='$Name']"))
    if ($nodes.Count -ne 1 -or [string]::IsNullOrWhiteSpace($nodes[0].InnerText)) {
        throw "Missing or ambiguous package metadata: $Name"
    }
    return $nodes[0].InnerText
}

function Read-ZipBytes {
    param($Entry)
    if ($null -eq $Entry -or $Entry.Length -eq 0) { throw 'Required package asset is missing or empty.' }
    $memory = [IO.MemoryStream]::new()
    $stream = $Entry.Open()
    try {
        $stream.CopyTo($memory)
        $memory.Position = 0
        return ,$memory
    } catch {
        $memory.Dispose()
        throw
    } finally {
        $stream.Dispose()
    }
}

function Assert-CommonMetadata {
    param($Zip, $Policy, [string]$ExpectedVersion, [string]$Commit)

    if (@($Zip.Entries | Group-Object FullName -CaseSensitive | Where-Object Count -gt 1).Count) {
        throw 'Duplicate package entries are not allowed.'
    }

    $nuspecs = @($Zip.Entries | Where-Object FullName -like '*.nuspec')
    if ($nuspecs.Count -ne 1) { throw 'Expected one package nuspec.' }

    $xml = Read-ZipXml $nuspecs[0]
    $metadata = $xml.SelectSingleNode('/*[local-name()="package"]/*[local-name()="metadata"]')
    if ($null -eq $metadata) { throw 'Package metadata is missing.' }

    $id = Get-RequiredMetadata $metadata 'id'
    $version = Get-RequiredMetadata $metadata 'version'
    $authors = Get-RequiredMetadata $metadata 'authors'
    $null = Get-RequiredMetadata $metadata 'description'

    if ($id -cne $Policy.packageId) { throw "Package ID '$id' does not match policy '$($Policy.packageId)'." }
    if ($version -cne $ExpectedVersion) { throw "Package version '$version' does not match expected '$ExpectedVersion'." }
    if ($authors -cne $Policy.authors) { throw "Package author '$authors' does not match policy '$($Policy.authors)'." }

    $readme = Get-RequiredMetadata $metadata 'readme'
    if ($null -eq $Zip.GetEntry($readme) -or $Zip.GetEntry($readme).Length -eq 0) {
        throw 'Declared package README is missing or empty.'
    }

    $icon = Get-RequiredMetadata $metadata 'icon'
    if ($icon -cne $Policy.icon) {
        throw "Package icon '$icon' does not match policy '$($Policy.icon)'."
    }
    $iconEntry = $Zip.GetEntry($icon)
    if ($null -eq $iconEntry -or $iconEntry.Length -eq 0) {
        throw "Declared package icon '$icon' is missing or empty."
    }
    if ($iconEntry.Length -gt 1048576) {
        throw "Declared package icon '$icon' exceeds NuGet's 1 MB limit ($($iconEntry.Length) bytes)."
    }
    $iconStream = Read-ZipBytes $iconEntry
    try {
        $iconBytes = $iconStream.ToArray()
        if ($iconBytes.Length -lt 24 -or
            $iconBytes[0] -ne 0x89 -or $iconBytes[1] -ne 0x50 -or $iconBytes[2] -ne 0x4E -or $iconBytes[3] -ne 0x47 -or
            $iconBytes[4] -ne 0x0D -or $iconBytes[5] -ne 0x0A -or $iconBytes[6] -ne 0x1A -or $iconBytes[7] -ne 0x0A) {
            throw "Declared package icon '$icon' is not a valid PNG image."
        }
        $iconWidth = [BitConverter]::ToInt32([byte[]]@($iconBytes[19], $iconBytes[18], $iconBytes[17], $iconBytes[16]), 0)
        $iconHeight = [BitConverter]::ToInt32([byte[]]@($iconBytes[23], $iconBytes[22], $iconBytes[21], $iconBytes[20]), 0)
        if ($iconWidth -ne 128 -or $iconHeight -ne 128) {
            throw "Declared package icon '$icon' must be 128x128 PNG, found ${iconWidth}x${iconHeight}."
        }
    } finally {
        $iconStream.Dispose()
    }

    $releaseNotes = Get-RequiredMetadata $metadata 'releaseNotes'
    $expectedReleaseNotes = "https://github.com/$($Policy.repository)/releases/tag/$($Policy.packageId)/v$ExpectedVersion"
    if ($releaseNotes -cne $expectedReleaseNotes) {
        throw "Package releaseNotes '$releaseNotes' does not match expected '$expectedReleaseNotes'."
    }

    $license = Get-RequiredMetadata $metadata 'license'
    $licenseNode = $metadata.SelectSingleNode('*[local-name()="license"]')
    if ($licenseNode.GetAttribute('type') -cne $Policy.license.type -or $license -cne $Policy.license.value) {
        throw 'Package license does not match policy.'
    }

    if ($null -eq $Zip.GetEntry('LICENSE') -or $Zip.GetEntry('LICENSE').Length -eq 0) {
        throw 'The repository LICENSE file must be included in the package.'
    }

    $repository = $metadata.SelectSingleNode('*[local-name()="repository"]')
    if ($null -eq $repository -or
        $repository.GetAttribute('type') -cne 'git' -or
        $repository.GetAttribute('commit') -cne $Commit -or
        $repository.GetAttribute('url').TrimEnd('/') -cnotin @("https://github.com/$($Policy.repository)", "https://github.com/$($Policy.repository).git")) {
        throw "Repository metadata does not match reviewed source commit '$Commit'."
    }

    return $metadata
}

if ($policy.kind -ceq 'dotnetTool') {
    $symbols = @(Get-ChildItem -LiteralPath $ArtifactDirectory -File | Where-Object Name -CEQ "$PackageId.$ExpectedVersion.snupkg")
    if ($symbols.Count -ne 0) {
        throw "DotnetTool package '$PackageId' must not emit a .snupkg archive."
    }

    $package = [IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
    try {
        $metadata = Assert-CommonMetadata $package $policy $ExpectedVersion $Commit
        $packageTypes = @($metadata.SelectNodes('*[local-name()="packageTypes"]/*[local-name()="packageType"]') |
            ForEach-Object { $_.GetAttribute('name') })
        if ('DotnetTool' -cnotin $packageTypes) {
            throw "Expected DotnetTool packageType for '$PackageId'."
        }

        $settingsPath = "tools/$($policy.tfm)/any/DotnetToolSettings.xml"
        $settingsXml = Read-ZipXml $package.GetEntry($settingsPath)
        $commandNode = $settingsXml.SelectSingleNode('/DotNetCliTool/Commands/Command')
        if ($null -eq $commandNode -or $commandNode.GetAttribute('Name') -cne $policy.toolCommandName) {
            throw "Expected tool command '$($policy.toolCommandName)' in '$settingsPath'."
        }

        Write-Host "Tool package inspection passed: $PackageId $ExpectedVersion (command: $($policy.toolCommandName))."
    } finally {
        $package.Dispose()
    }
    return
}

if ($policy.kind -ceq 'msbuildTask') {
    $symbols = @(Get-ChildItem -LiteralPath $ArtifactDirectory -File | Where-Object Name -CEQ "$PackageId.$ExpectedVersion.snupkg")
    if ($symbols.Count -ne 0) {
        throw "MSBuild task package '$PackageId' must not emit a .snupkg archive."
    }

    $package = [IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
    try {
        $metadata = Assert-CommonMetadata $package $policy $ExpectedVersion $Commit
        $devDep = Get-RequiredMetadata $metadata 'developmentDependency'
        if ($devDep -cne 'true') {
            throw "Expected developmentDependency=true for '$PackageId'."
        }

        foreach ($requiredEntry in @(
            "build/$PackageId.props",
            "build/$PackageId.targets",
            "buildTransitive/$PackageId.props",
            "buildTransitive/$PackageId.targets",
            "tasks/$($policy.tfm)/$PackageId.dll"
        )) {
            if ($null -eq $package.GetEntry($requiredEntry) -or $package.GetEntry($requiredEntry).Length -eq 0) {
                throw "Expected MSBuild task asset '$requiredEntry' in '$PackageId'."
            }
        }

        Write-Host "MSBuild task package inspection passed: $PackageId $ExpectedVersion."
    } finally {
        $package.Dispose()
    }
    return
}

if ($policy.kind -ceq 'analyzer') {
    $symbols = @(Get-ChildItem -LiteralPath $ArtifactDirectory -File | Where-Object Name -CEQ "$PackageId.$ExpectedVersion.snupkg")
    if ($symbols.Count -ne 0) {
        throw "Analyzer package '$PackageId' must not emit a .snupkg archive."
    }

    $package = [IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
    try {
        $metadata = Assert-CommonMetadata $package $policy $ExpectedVersion $Commit
        $devDep = Get-RequiredMetadata $metadata 'developmentDependency'
        if ($devDep -cne 'true') {
            throw "Expected developmentDependency=true for '$PackageId'."
        }

        $analyzerEntry = "analyzers/dotnet/cs/$PackageId.dll"
        if ($null -eq $package.GetEntry($analyzerEntry) -or $package.GetEntry($analyzerEntry).Length -eq 0) {
            throw "Expected Roslyn analyzer asset '$analyzerEntry' in '$PackageId'."
        }

        if (@($package.Entries | Where-Object { $_.FullName.Replace('\', '/') -like 'lib/*' }).Count -gt 0) {
            throw "Analyzer package '$PackageId' must not include runtime lib/ assets."
        }

        Write-Host "Analyzer package inspection passed: $PackageId $ExpectedVersion."
    } finally {
        $package.Dispose()
    }
    return
}

if ($policy.kind -cne 'library') {
    throw "Unsupported package kind '$($policy.kind)'."
}
if ($policy.requirePublicApi -isnot [bool]) {
    throw 'Library package policy must declare requirePublicApi as a boolean.'
}
if (@($policy.frameworks).Count -eq 0) {
    throw 'Library package policy must declare supported frameworks.'
}

$symbols = @(Get-ChildItem -LiteralPath $ArtifactDirectory -File | Where-Object Name -CEQ "$PackageId.$ExpectedVersion.snupkg")
if ($symbols.Count -ne 1) {
    throw "Expected exactly one symbol archive for '$PackageId.$ExpectedVersion.snupkg'."
}

$package = [IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
$symbolPackage = [IO.Compression.ZipFile]::OpenRead($symbols[0].FullName)
try {
    foreach ($zip in $package, $symbolPackage) {
        if (@($zip.Entries | Group-Object FullName -CaseSensitive | Where-Object Count -gt 1).Count) {
            throw 'Duplicate package entries are not allowed.'
        }
        if (@($zip.Entries | Where-Object {
            $_.FullName.Replace('\', '/') -match '^(runtimes|native|ref|analyzers|build|buildTransitive|buildMultiTargeting|content|contentFiles|tools)/'
        }).Count) {
            throw 'Unsupported package layout: library policy permits pure-managed lib assets only.'
        }
    }

    $metadata = Assert-CommonMetadata $package $policy $ExpectedVersion $Commit

    $symbolSpecs = @($symbolPackage.Entries | Where-Object FullName -like '*.nuspec')
    if ($symbolSpecs.Count -ne 1) { throw 'Expected one symbol nuspec.' }
    $symbolXml = Read-ZipXml $symbolSpecs[0]
    $symbolMetadata = $symbolXml.SelectSingleNode('/*[local-name()="package"]/*[local-name()="metadata"]')
    if ((Get-RequiredMetadata $symbolMetadata 'id') -cne $PackageId -or
        (Get-RequiredMetadata $symbolMetadata 'version') -cne $ExpectedVersion) {
        throw 'Symbol package identity differs from the library package.'
    }

    $expectedDlls = [Collections.Generic.List[string]]::new()
    $groups = @($metadata.SelectNodes('*[local-name()="dependencies"]/*[local-name()="group"]'))
    if (@($metadata.SelectNodes('*[local-name()="dependencies"]/*[local-name()="dependency"]')).Count) {
        throw 'Use explicit framework dependency groups.'
    }

    $seenFrameworks = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($framework in $policy.frameworks) {
        if ($framework.tfm -notmatch '^[A-Za-z0-9.-]+$' -or -not $seenFrameworks.Add($framework.tfm) -or @($framework.assemblies).Count -eq 0) {
            throw 'Invalid, duplicate, or empty framework policy.'
        }
        $matching = @($groups | Where-Object { $_.GetAttribute('targetFramework') -ceq $framework.tfm })
        if ($matching.Count -ne 1) {
            throw "Expected one dependency group for $($framework.tfm)."
        }

        $actualDependencies = @($matching[0].SelectNodes('*[local-name()="dependency"]') | ForEach-Object {
            "$($_.GetAttribute('id'))|$($_.GetAttribute('version'))|$($_.GetAttribute('include'))|$($_.GetAttribute('exclude'))"
        })
        $expectedDependencies = @($framework.dependencies | ForEach-Object {
            $depExpectedVersion = if ($null -ne $PackageVersions -and $PackageVersions.Contains($_.id)) {
                [string]$PackageVersions[$_.id]
            } else {
                $ExpectedVersion
            }
            $depVersion = $_.version.Replace('{{version}}', $depExpectedVersion)
            "$($_.id)|$depVersion|$($_.include)|$($_.exclude)"
        })
        if ((($actualDependencies | Sort-Object -CaseSensitive) -join "`n") -cne
            (($expectedDependencies | Sort-Object -CaseSensitive) -join "`n")) {
            throw "Dependency exposure differs from policy for '$PackageId' ($($framework.tfm)).`nExpected:`n$($expectedDependencies -join "`n")`nActual:`n$($actualDependencies -join "`n")"
        }

        foreach ($assembly in $framework.assemblies) {
            $base = "lib/$($framework.tfm)/$assembly"
            $expectedDlls.Add("$base.dll")

            $dllStream = Read-ZipBytes $package.GetEntry("$base.dll")
            $pe = [Reflection.PortableExecutable.PEReader]::new($dllStream)
            try {
                $codeViews = @($pe.ReadDebugDirectory() | Where-Object Type -eq CodeView)
                if ($codeViews.Count -ne 1) { throw 'Assembly must identify one portable PDB.' }
                $pdbGuid = $pe.ReadCodeViewDebugDirectoryData($codeViews[0]).Guid
            } finally {
                $pe.Dispose()
                $dllStream.Dispose()
            }

            $doc = Read-ZipXml $package.GetEntry("$base.xml")
            if ($doc.doc.assembly.name -cne $assembly -or
                ($policy.requirePublicApi -and @($doc.SelectNodes('/doc/members/member')).Count -eq 0)) {
                throw "Public XML documentation is missing for $assembly."
            }

            $pdbStream = Read-ZipBytes $symbolPackage.GetEntry("$base.pdb")
            $provider = [Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream($pdbStream)
            try {
                $reader = $provider.GetMetadataReader()
                if ([guid]::new([byte[]]@($reader.DebugMetadataHeader.Id[0..15])) -ne $pdbGuid) {
                    throw 'Symbols do not match the packaged assembly.'
                }

                $foundSourceLink = $false
                foreach ($handle in $reader.CustomDebugInformation) {
                    $info = $reader.GetCustomDebugInformation($handle)
                    if ($reader.GetGuid($info.Kind) -eq [guid]'CC110556-A091-4D38-9FEC-25AB9A351A6A') {
                        $link = [Text.Encoding]::UTF8.GetString($reader.GetBlobBytes($info.Value)) | ConvertFrom-Json
                        $urls = @($link.documents.PSObject.Properties.Value)
                        $prefix = "https://raw.githubusercontent.com/$($policy.repository)/$Commit/"
                        if ($urls.Count -eq 0 -or @($urls | Where-Object { $_ -isnot [string] -or -not $_.StartsWith($prefix, [StringComparison]::Ordinal) }).Count) {
                            throw 'Source Link does not identify the reviewed source commit.'
                        }

                        $mappings = @($link.documents.PSObject.Properties)
                        foreach ($documentHandle in $reader.Documents) {
                            $embedded = $false
                            foreach ($customHandle in $reader.GetCustomDebugInformation([Reflection.Metadata.EntityHandle]$documentHandle)) {
                                $custom = $reader.GetCustomDebugInformation($customHandle)
                                if ($reader.GetGuid($custom.Kind) -eq [guid]'0E8A571B-6926-466E-B4AD-8AB04611F5FE') {
                                    $embedded = $true
                                }
                            }
                            if ($embedded) { continue }
                            $document = $reader.GetDocument($documentHandle)
                            $name = $reader.GetString($document.Name)
                            $covered = @($mappings | Where-Object {
                                if ($_.Name.EndsWith('*')) {
                                    $name.StartsWith($_.Name.Substring(0, $_.Name.Length - 1), [StringComparison]::Ordinal)
                                } else {
                                    $name -ceq $_.Name
                                }
                            }).Count -gt 0
                            if (-not $covered) {
                                throw "Source Link does not cover non-embedded document: $name"
                            }
                        }

                        $foundSourceLink = $true
                    }
                }
                if (-not $foundSourceLink) { throw 'Portable PDB has no Source Link record.' }
            } finally {
                $provider.Dispose()
                $pdbStream.Dispose()
            }
        }
    }

    if ($groups.Count -ne $seenFrameworks.Count) {
        throw 'Unexpected dependency framework groups.'
    }

    $actualDlls = @($package.Entries.FullName | Where-Object { $_ -clike '*.dll' })
    if ((($actualDlls | Sort-Object -CaseSensitive) -join "`n") -cne (($expectedDlls | Sort-Object -CaseSensitive) -join "`n")) {
        throw "Framework/assembly assets differ from policy for '$PackageId'."
    }

    Write-Host "Library package inspection passed: $PackageId $ExpectedVersion."
} finally {
    $symbolPackage.Dispose()
    $package.Dispose()
}
