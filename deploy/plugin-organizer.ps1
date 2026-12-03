#Requires -Version 5.1
<#
.SYNOPSIS
  Flatten plugins/** (per organizer/manifest.json) into carbon/plugins/*.cs
.PARAMETER Dest
  Target Carbon plugins directory (default: server/runtime/carbon/plugins).
.PARAMETER DryRun
  List actions without copying.
#>
param(
    [string]$RepoRoot = '',
    [string]$Dest = '',
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = Split-Path -Parent $PSScriptRoot
}

$pluginsRoot = Join-Path $RepoRoot 'plugins'
$manifestPath = Join-Path $pluginsRoot 'organizer\manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) {
    Write-Error "Missing manifest: $manifestPath"
}

if ([string]::IsNullOrWhiteSpace($Dest)) {
    $Dest = Join-Path $RepoRoot 'server\runtime\carbon\plugins'
}
if (-not (Test-Path -LiteralPath $Dest)) {
    if ($DryRun) {
        Write-Warning "Dest missing (dry-run): $Dest"
    } else {
        New-Item -ItemType Directory -Path $Dest -Force | Out-Null
    }
}

$manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$expected = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$copied = 0
$missing = @()

foreach ($prop in $manifest.categories.PSObject.Properties) {
    $category = $prop.Name
    $files = @($prop.Value)
    foreach ($file in $files) {
        if ([string]::IsNullOrWhiteSpace($file)) { continue }
        [void]$expected.Add($file)
        $src = Join-Path $pluginsRoot (Join-Path $category $file)
        $dst = Join-Path $Dest $file
        if (-not (Test-Path -LiteralPath $src)) {
            $missing += $src
            continue
        }
        if ($DryRun) {
            Write-Host "[dry] $category/$file -> $dst"
            $copied++
            continue
        }
        # Skip identical bytes so Carbon does not recompile every plugin on each deploy.
        if ((Test-Path -LiteralPath $dst) -and ((Get-FileHash -LiteralPath $src -Algorithm SHA256).Hash -eq (Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash)) {
            Write-Host "SKIP $category/$file"
            continue
        }
        Copy-Item -LiteralPath $src -Destination $dst -Force
        Write-Host "OK  $category/$file"
        $copied++
    }
}

# Plugin data: plugins/<category>/data/** -> carbon/data/** (sibling of the plugins dir).
$dataRoot = Join-Path (Split-Path -Parent $Dest) 'data'
$dataCopied = 0
foreach ($prop in $manifest.categories.PSObject.Properties) {
    $dataSrc = Join-Path $pluginsRoot (Join-Path $prop.Name 'data')
    if (-not (Test-Path -LiteralPath $dataSrc)) { continue }
    Get-ChildItem -LiteralPath $dataSrc -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($dataSrc.Length).TrimStart('\', '/')
        $dstFile = Join-Path $dataRoot $rel
        if ($DryRun) {
            Write-Host "[dry] data/$rel -> $dstFile"
        } else {
            $dstDir = Split-Path -Parent $dstFile
            if (-not (Test-Path -LiteralPath $dstDir)) {
                New-Item -ItemType Directory -Path $dstDir -Force | Out-Null
            }
            Copy-Item -LiteralPath $_.FullName -Destination $dstFile -Force
            Write-Host "OK  data/$rel"
        }
        $script:dataCopied++
    }
}

# Orphans on disk (tracked .cs under plugins/ not listed in manifest)
$orphans = @()
Get-ChildItem -Path $pluginsRoot -Recurse -Filter '*.cs' -File | ForEach-Object {
    $rel = $_.FullName.Substring($pluginsRoot.Length).TrimStart('\', '/')
    if ($rel -like 'organizer\*') { return }
    $name = $_.Name
    if (-not $expected.Contains($name)) {
        $orphans += $rel
    }
}

if ($missing.Count -gt 0) {
    Write-Error ("Missing files listed in manifest:`n  " + ($missing -join "`n  "))
}
if ($orphans.Count -gt 0) {
    Write-Warning ("Orphan .cs not in manifest:`n  " + ($orphans -join "`n  "))
}

Write-Host "Plugin Organizer: $copied plugin file(s) -> $Dest; $dataCopied data file(s) -> $dataRoot"
