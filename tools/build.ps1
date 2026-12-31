[CmdletBinding()]
param(
    [string]$GameDir,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
$ProjectDir = Split-Path -Parent $PSScriptRoot
$DeliverableRoot = Split-Path -Parent $ProjectDir
$Version = '1.0.0'

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    throw 'Pass -GameDir "path\to\A Dance of Fire and Ice" (or set the ADOFAI_DIR environment variable).'
}
$managed = Join-Path $GameDir 'A Dance of Fire and Ice_Data\Managed'
foreach ($dependency in @('Assembly-CSharp.dll', 'RDTools.dll', 'UnityModManager\UnityModManager.dll', 'SkyHook.Unity.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $managed $dependency))) {
        throw "Dependency not found under $managed : $dependency. Pass -GameDir with the ADOFAI installation folder."
    }
}

if (Get-Process -Name 'A Dance of Fire and Ice' -ErrorAction SilentlyContinue) {
    throw 'Please close A Dance of Fire and Ice before building or installing.'
}

$distDir = Join-Path $DeliverableRoot 'dist\KeyboardSound'
if (Test-Path -LiteralPath $distDir) {
    Remove-Item -LiteralPath $distDir -Recurse -Force
}

Write-Host "[1/5] Building KeyboardSound.Core $Version ..."
& dotnet build (Join-Path $ProjectDir 'KeyboardSound.Core.csproj') -c Release --nologo "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) {
    throw 'dotnet build (Core) failed.'
}

Write-Host "[2/5] Building stable KeyboardSound updater/loader $Version ..."
& dotnet build (Join-Path $ProjectDir 'KeyboardSound.csproj') -c Release --nologo "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) {
    throw 'dotnet build (Bootstrap) failed.'
}

Write-Host '[3/5] Running pure-core WAV, gain and updater tests ...'
& dotnet run --project (Join-Path $ProjectDir 'tests\KeyboardSound.Tests\KeyboardSound.Tests.csproj') -c Release
if ($LASTEXITCODE -ne 0) {
    throw 'Pure-core tests failed.'
}

Write-Host '[4/5] Validating staged files ...'
$required = @(
    'Info.json',
    'DISCLAIMER.md',
    'KeyboardSound.Core.dll',
    'KeyboardSound.dll',
    'Resources\Sounds\LICENSE.txt',
    'Resources\Sounds\CREDITS.md',
    'Resources\Sounds\mechanical\letter-01.wav',
    'Resources\Sounds\deep\letter-01.wav',
    'Resources\Sounds\laptop\letter-01.wav',
    'Resources\Sounds\typewriter\letter-01.wav',
    'Resources\Sounds\classic\letter-01.wav',
    'Resources\Sounds\tactile\letter-01.wav',
    'Resources\Sounds\mechanical\release\letter-01.wav',
    'Resources\Sounds\deep\release\letter-01.wav',
    'Resources\Sounds\laptop\release\letter-01.wav',
    'Resources\Sounds\typewriter\release\letter-01.wav',
    'Resources\Sounds\classic\release\letter-01.wav',
    'Resources\Sounds\tactile\release\letter-01.wav',
    'CustomSounds\README.txt'
)
$modInfo = Get-Content -LiteralPath (Join-Path $distDir 'Info.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($modInfo.EntryMethod -ne 'KeyboardSound.Bootstrap.Boot.Load' -or $modInfo.AssemblyName -ne 'KeyboardSound.dll') {
    throw 'Info.json must point UMM to KeyboardSound.Bootstrap.Boot.Load in KeyboardSound.dll.'
}

foreach ($relative in $required) {
    $file = Join-Path $distDir $relative
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "Staging is incomplete: $relative"
    }
}

$wavCount = @(Get-ChildItem -LiteralPath (Join-Path $distDir 'Resources\Sounds') -Recurse -Filter '*.wav' -File).Count
if ($wavCount -ne 210) {
    throw "Staging should contain 210 WAVs (152 key-down plus 58 key-up), found $wavCount."
}

$pdb = Get-ChildItem -LiteralPath $distDir -Filter '*.pdb' -Recurse -ErrorAction SilentlyContinue
if ($pdb) {
    $pdb | Remove-Item -Force
}

$releaseDir = Join-Path $DeliverableRoot 'release'
New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
$zip = Join-Path $releaseDir "KeyboardSound-$Version.zip"
if (Test-Path -LiteralPath $zip) {
    Remove-Item -LiteralPath $zip -Force
}
Compress-Archive -Path $distDir -DestinationPath $zip -CompressionLevel Optimal

if ($Install) {
    $target = Join-Path $GameDir 'Mods\KeyboardSound'
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    # Replace the code and built-in resource folders so old flat WAVs do not
    # linger. Settings.xml and user files in CustomSounds are preserved.
    $resourceTarget = Join-Path $target 'Resources'
    if (Test-Path -LiteralPath $resourceTarget) {
        Remove-Item -LiteralPath $resourceTarget -Recurse -Force
    }
    # A developer -Install must activate the payload built here, not an older
    # auto-downloaded payload. These directories contain only updater caches;
    # Settings.xml and CustomSounds are never touched.
    foreach ($runtimeDirectory in @('Versions', 'UpdateCache')) {
        $runtimeTarget = Join-Path $target $runtimeDirectory
        if (Test-Path -LiteralPath $runtimeTarget) {
            Remove-Item -LiteralPath $runtimeTarget -Recurse -Force
        }
    }
    Copy-Item -Path (Join-Path $distDir '*') -Destination $target -Recurse -Force
    Get-ChildItem -LiteralPath $target -Filter '*.cache' -File -ErrorAction SilentlyContinue | Remove-Item -Force
    Write-Host "Installed to $target"
    Write-Host 'Existing Settings.xml and CustomSounds user files are preserved; Resources was replaced cleanly.'
    Write-Host 'Runtime Versions/UpdateCache directories were cleared so this local build is active.'
}

Write-Host '[5/5] Package ready.'
Write-Host "  Folder: $distDir"
Write-Host "  Archive: $zip"
Get-ChildItem -LiteralPath $distDir -Recurse -File |
    ForEach-Object {
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
        '  {0}  {1}  {2}' -f $hash.Substring(0, 16).ToLowerInvariant(), $_.Length, $_.FullName.Substring($distDir.Length + 1)
    }
