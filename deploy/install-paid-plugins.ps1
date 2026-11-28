#Requires -Version 5.1
<#
.SYNOPSIS
  Copies paid/free third-party Carbon plugins into local runtime.
.DESCRIPTION
  Expects licensed .cs in third_party/paid/ (not in git).
  Optionally downloads ImageLibrary from GitHub.
#>
param(
    [string]$RepoRoot = '',
    [switch]$ImageLibrary,
    [switch]$Reload
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = Split-Path -Parent $PSScriptRoot
}
$paidDir = Join-Path $RepoRoot 'third_party\paid'
$pluginsDir = Join-Path $RepoRoot 'server\runtime\carbon\plugins'

if (-not (Test-Path $pluginsDir)) {
    Write-Error "Carbon plugins dir missing: $pluginsDir (run deploy/local-install.ps1 first)"
}

if (-not (Test-Path $paidDir)) {
    New-Item -ItemType Directory -Path $paidDir -Force | Out-Null
}

$copied = @()
Get-ChildItem -Path $paidDir -Filter '*.cs' -ErrorAction SilentlyContinue | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $pluginsDir $_.Name) -Force
    $copied += $_.Name
    Write-Host "Installed $($_.Name)"
}

if ($copied.Count -eq 0) {
    Write-Warning "No .cs in third_party/paid/. Buy Craft Menu + ServerPanel and drop files there."
}

if ($ImageLibrary) {
    $ilUrl = 'https://raw.githubusercontent.com/MONaH-Rasta/ImageLibrary/main/ImageLibrary.cs'
    $ilDest = Join-Path $pluginsDir 'ImageLibrary.cs'
    Write-Host "Downloading ImageLibrary..."
    Invoke-WebRequest -Uri $ilUrl -OutFile $ilDest -UseBasicParsing
    $copied += 'ImageLibrary.cs'
    Write-Host "Installed ImageLibrary.cs"
}

# Sync first-party Farm* from plugins/
$srcPlugins = Join-Path $RepoRoot 'plugins'
Get-ChildItem -Path $srcPlugins -Filter 'Farm*.cs' | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $pluginsDir $_.Name) -Force
}
Get-ChildItem -Path $srcPlugins -Filter 'Local*.cs' | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $pluginsDir $_.Name) -Force
}
Write-Host 'Synced Farm* + Local* from plugins/'

if ($Reload -and $copied.Count -gt 0) {
    Write-Host 'Reload hint (RCON): c.reload CraftMenu ; c.reload ServerPanel ; c.reload ImageLibrary'
}

Write-Host "Done. Files touched: $($copied -join ', ')"
Write-Host 'Next: c.grant group default craftmenu.use  (+ serverpanel.use after ServerPanel loads)'
