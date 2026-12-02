# Sync local Carbon runtime configs/data -> VPS (git does not carry these).
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File deploy\vps-sync-runtime.ps1 [-Restart]
param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [string]$SshHost = 'root@173.242.62.135',
    [string]$RemoteCarbon = '/opt/rustkibitka/carbon',
    [switch]$Restart
)

$ErrorActionPreference = 'Stop'
$cfgDir = Join-Path $RepoRoot 'server\runtime\carbon\configs'
$dataDir = Join-Path $RepoRoot 'server\runtime\carbon\data'
if (-not (Test-Path $cfgDir)) { throw "Missing $cfgDir — run the local server once so configs exist." }

$configs = Get-ChildItem (Join-Path $cfgDir '*.json') | Where-Object { $_.Name -notlike 'Farm*' }
Write-Host "==> configs ($($configs.Count)) -> ${SshHost}:${RemoteCarbon}/configs"
scp -o BatchMode=yes @($configs.FullName) "${SshHost}:${RemoteCarbon}/configs/"

$dataNames = @(
    'CraftMenu.json', 'CraftMenu_uk.json', 'oxide.groups.data', 'oxide.users.data',
    'antirad-syringe.png', 'AdminRadar.json', 'M16Modes.json', 'UziAuto.json',
    'MiniMapRound_hidden.json'
)
$dataFiles = @()
foreach ($n in $dataNames) {
    $p = Join-Path $dataDir $n
    if (Test-Path $p) { $dataFiles += $p }
}
if ($dataFiles.Count -gt 0) {
    Write-Host "==> data files ($($dataFiles.Count))"
    scp -o BatchMode=yes @($dataFiles) "${SshHost}:${RemoteCarbon}/data/"
}

$imgLib = Join-Path $dataDir 'ImageLibrary'
if (Test-Path $imgLib) {
    Write-Host '==> ImageLibrary'
    ssh -o BatchMode=yes $SshHost "mkdir -p ${RemoteCarbon}/data/ImageLibrary"
    scp -o BatchMode=yes -r (Join-Path $imgLib '*') "${SshHost}:${RemoteCarbon}/data/ImageLibrary/"
}

Write-Host '==> chown rustkibitka'
ssh -o BatchMode=yes $SshHost "chown -R rustkibitka:rustkibitka ${RemoteCarbon}/configs ${RemoteCarbon}/data"

if ($Restart) {
    Write-Host '==> systemctl restart rustkibitka'
    ssh -o BatchMode=yes $SshHost 'systemctl restart rustkibitka && systemctl is-active rustkibitka'
}

Write-Host 'Done. Code still comes from: git push + bash /opt/rustkibitka-src/deploy/vps-update.sh'
Write-Host 'VPS: did not touch /srv/mtruck or Docker.'
