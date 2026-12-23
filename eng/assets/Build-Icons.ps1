#Requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateSet('auto', 'resvg', 'rsvg-convert', 'inkscape', 'magick', 'browser')]
    [string]$Renderer = 'auto'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$assetsDir = Join-Path $root 'assets'
$packagesDir = Join-Path $assetsDir 'packages'

function Find-BrowserExecutable {
    $candidates = @(
        'msedge', 'chromium', 'google-chrome',
        'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe',
        'C:\Program Files\Microsoft\Edge\Application\msedge.exe',
        'C:\Program Files\Google\Chrome\Application\chrome.exe',
        '/usr/bin/microsoft-edge',
        '/usr/bin/chromium',
        '/usr/bin/chromium-browser',
        '/usr/bin/google-chrome',
        '/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge',
        '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
    )
    foreach ($candidate in $candidates) {
        $cmd = Get-Command $candidate -ErrorAction SilentlyContinue
        if ($cmd) { return $cmd.Source }
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    return $null
}

function Resolve-Renderer {
    param([string]$Requested)
    if ($Requested -ne 'auto') { return $Requested }
    foreach ($tool in @('resvg', 'rsvg-convert', 'inkscape', 'magick')) {
        if (Get-Command $tool -ErrorAction SilentlyContinue) { return $tool }
    }
    if ($null -ne (Find-BrowserExecutable)) { return 'browser' }
    throw 'No SVG rasterizer found. Install resvg, rsvg-convert, inkscape, ImageMagick (magick), or Microsoft Edge / Chrome.'
}

function Render-SvgsWithBrowser {
    param(
        [hashtable[]]$Jobs
    )

    $browser = Find-BrowserExecutable
    if (-not $browser) { throw 'Browser renderer requested but neither Edge nor Chrome was found.' }

    $tempDir = Join-Path ([IO.Path]::GetTempPath()) ("shmuelie-dsc-icons-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $tempDir | Out-Null
    try {
        $imgTags = foreach ($job in $Jobs) {
            $svgText = Get-Content -LiteralPath $job.InputSvg -Raw
            $b64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($svgText))
            $w = if ($job.ContainsKey('Width')) { [int]$job.Width } else { [int]$job.Size }
            $h = if ($job.ContainsKey('Height')) { [int]$job.Height } else { [int]$job.Size }
            "<img class=`"job`" data-id=`"$($job.Id)`" data-width=`"$w`" data-height=`"$h`" width=`"$w`" height=`"$h`" src=`"data:image/svg+xml;base64,$b64`" />"
        }

        $html = @"
<!DOCTYPE html>
<html>
<head><meta charset="utf-8"></head>
<body style="margin:0;background:transparent">
$($imgTags -join "`n")
<pre id="out"></pre>
<script>
window.addEventListener('load', () => {
  const results = {};
  for (const img of document.querySelectorAll('img.job')) {
    const w = parseInt(img.dataset.width, 10);
    const h = parseInt(img.dataset.height, 10);
    const canvas = document.createElement('canvas');
    canvas.width = w;
    canvas.height = h;
    const ctx = canvas.getContext('2d');
    ctx.clearRect(0, 0, w, h);
    ctx.drawImage(img, 0, 0, w, h);
    results[img.dataset.id] = canvas.toDataURL('image/png').split(',')[1];
  }
  document.getElementById('out').textContent = 'ICON_RESULTS_START' + JSON.stringify(results) + 'ICON_RESULTS_END';
});
</script>
</body>
</html>
"@
        $htmlPath = Join-Path $tempDir 'render.html'
        $profileDir = Join-Path $tempDir 'profile'
        New-Item -ItemType Directory -Force -Path $profileDir | Out-Null
        [IO.File]::WriteAllText($htmlPath, $html, [Text.UTF8Encoding]::new($false))
        $uri = [Uri]::new($htmlPath).AbsoluteUri

        $psi = [System.Diagnostics.ProcessStartInfo]::new($browser)
        $psi.UseShellExecute = $false
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        foreach ($arg in @('--headless=new', '--disable-gpu', '--no-sandbox', "--user-data-dir=$profileDir", '--virtual-time-budget=5000', '--dump-dom', $uri)) {
            [void]$psi.ArgumentList.Add($arg)
        }
        $proc = [System.Diagnostics.Process]::Start($psi)
        $stdoutTask = $proc.StandardOutput.ReadToEndAsync()
        $stderrTask = $proc.StandardError.ReadToEndAsync()
        $proc.WaitForExit()
        $dom = $stdoutTask.GetAwaiter().GetResult()
        $null = $stderrTask.GetAwaiter().GetResult()
        if ($proc.ExitCode -ne 0) { throw "Headless browser rasterization failed with exit code $($proc.ExitCode)." }

        $match = [regex]::Match($dom, 'ICON_RESULTS_START(\{.*?\})ICON_RESULTS_END', [System.Text.RegularExpressions.RegexOptions]::Singleline)
        if (-not $match.Success) {
            throw 'Headless browser did not emit rendered PNG payload.'
        }

        $decoded = $match.Groups[1].Value | ConvertFrom-Json
        foreach ($job in $Jobs) {
            $b64 = $decoded.($job.Id)
            if ([string]::IsNullOrWhiteSpace($b64)) {
                throw "Missing rendered PNG for job '$($job.Id)'."
            }
            [IO.File]::WriteAllBytes($job.OutputPng, [Convert]::FromBase64String($b64))
        }
    } finally {
        if (Test-Path -LiteralPath $tempDir) {
            Remove-Item -LiteralPath $tempDir -Recurse -Force
        }
    }
}

function Render-SvgWithCli {
    param(
        [string]$Tool,
        [string]$InputSvg,
        [string]$OutputPng,
        [int]$Width,
        [int]$Height
    )
    switch ($Tool) {
        'resvg'        { & resvg --width $Width --height $Height $InputSvg $OutputPng }
        'rsvg-convert' { & rsvg-convert --width $Width --height $Height --output $OutputPng $InputSvg }
        'inkscape'     { & inkscape $InputSvg --export-type=png --export-width=$Width --export-height=$Height --export-filename=$OutputPng }
        'magick'       { & magick -background none -density 384 $InputSvg -resize "${Width}x${Height}!" "PNG32:$OutputPng" }
        default        { throw "Unsupported CLI renderer '$Tool'." }
    }
    if ($LASTEXITCODE -ne 0) {
        throw "Renderer '$Tool' failed for '$InputSvg' (exit code $LASTEXITCODE)."
    }
}

function Write-MultiSizeIco {
    param(
        [hashtable[]]$PngEntries,
        [string]$OutputIco
    )

    $count = [uint16]$PngEntries.Count
    $ms = [IO.MemoryStream]::new()
    $bw = [IO.BinaryWriter]::new($ms)
    try {
        # ICONDIR header: reserved (0), type (1 = ICO), count
        $bw.Write([uint16]0)
        $bw.Write([uint16]1)
        $bw.Write($count)

        $frames = @(foreach ($entry in $PngEntries) {
            @{
                Size  = [int]$entry.Size
                Bytes = [IO.File]::ReadAllBytes($entry.Path)
            }
        })

        $offset = [uint32](6 + (16 * $frames.Count))
        foreach ($frame in $frames) {
            $dimByte = if ($frame.Size -ge 256) { [byte]0 } else { [byte]$frame.Size }
            $bw.Write($dimByte)                     # bWidth
            $bw.Write($dimByte)                     # bHeight
            $bw.Write([byte]0)                      # bColorCount
            $bw.Write([byte]0)                      # bReserved
            $bw.Write([uint16]1)                    # wPlanes
            $bw.Write([uint16]32)                   # wBitCount
            $bw.Write([uint32]$frame.Bytes.Length)  # dwBytesInRes
            $bw.Write($offset)                      # dwImageOffset
            $offset += [uint32]$frame.Bytes.Length
        }

        foreach ($frame in $frames) {
            $bw.Write($frame.Bytes)
        }

        $bw.Flush()
        [IO.File]::WriteAllBytes($OutputIco, $ms.ToArray())
    } finally {
        $bw.Dispose()
        $ms.Dispose()
    }
}

$selectedRenderer = Resolve-Renderer -Requested $Renderer
Write-Host "Using SVG renderer: $selectedRenderer"

$tempFaviconDir = Join-Path ([IO.Path]::GetTempPath()) ("shmuelie-dsc-ico-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tempFaviconDir | Out-Null

try {
    $jobs = [System.Collections.Generic.List[hashtable]]::new()

    $jobs.Add(@{
        Id        = 'logo'
        InputSvg  = (Join-Path $assetsDir 'logo.svg')
        OutputPng = (Join-Path $assetsDir 'logo.png')
        Size      = 128
    })

    $jobs.Add(@{
        Id        = 'apple_touch_icon'
        InputSvg  = (Join-Path $assetsDir 'logo.svg')
        OutputPng = (Join-Path $assetsDir 'apple-touch-icon.png')
        Size      = 180
    })

    $socialSvg = Join-Path $assetsDir 'social-preview.svg'
    if (Test-Path -LiteralPath $socialSvg) {
        $jobs.Add(@{
            Id        = 'social_preview'
            InputSvg  = $socialSvg
            OutputPng = (Join-Path $assetsDir 'social-preview.png')
            Width     = 1200
            Height    = 630
        })
    }

    foreach ($size in @(16, 32, 48)) {
        $jobs.Add(@{
            Id        = "favicon_$size"
            InputSvg  = (Join-Path $assetsDir 'favicon.svg')
            OutputPng = (Join-Path $tempFaviconDir "favicon-$size.png")
            Size      = $size
        })
    }

    $packageSvgs = @(Get-ChildItem -LiteralPath $packagesDir -Filter '*.svg' -File | Sort-Object Name)
    foreach ($svg in $packageSvgs) {
        $baseName = [IO.Path]::GetFileNameWithoutExtension($svg.Name)
        $jobs.Add(@{
            Id        = "pkg_$($baseName -replace '[^A-Za-z0-9_]', '_')"
            InputSvg  = $svg.FullName
            OutputPng = (Join-Path $packagesDir "$baseName.png")
            Size      = 128
        })
    }

    if ($selectedRenderer -eq 'browser') {
        Render-SvgsWithBrowser -Jobs $jobs.ToArray()
    } else {
        foreach ($job in $jobs) {
            $w = if ($job.ContainsKey('Width')) { [int]$job.Width } else { [int]$job.Size }
            $h = if ($job.ContainsKey('Height')) { [int]$job.Height } else { [int]$job.Size }
            Render-SvgWithCli -Tool $selectedRenderer -InputSvg $job.InputSvg -OutputPng $job.OutputPng -Width $w -Height $h
        }
    }

    $icoEntries = @(
        foreach ($size in @(16, 32, 48)) {
            @{ Size = $size; Path = (Join-Path $tempFaviconDir "favicon-$size.png") }
        }
    )
    Write-MultiSizeIco -PngEntries $icoEntries -OutputIco (Join-Path $assetsDir 'favicon.ico')

    Write-Host "Generated assets/logo.png, assets/apple-touch-icon.png (180x180), assets/social-preview.png (1200x630), assets/favicon.ico (16/32/48), and $($packageSvgs.Count) package PNGs (128x128)."
} finally {
    if (Test-Path -LiteralPath $tempFaviconDir) {
        Remove-Item -LiteralPath $tempFaviconDir -Recurse -Force
    }
}
