#Requires -Version 5.1
<#
.SYNOPSIS
  Install SteamCMD + Rust Dedicated + Carbon (Windows) into server/runtime/
.NOTES
  SteamCMD lives in server/steamcmd/ (separate from the game root).
  Does not touch the VPS. Binaries stay gitignored.
#>
[CmdletBinding()]
param(
  [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
  [switch]$SkipCarbon,
  [switch]$Validate
)

$ErrorActionPreference = 'Stop'
$GameDir = Join-Path $RepoRoot 'server\runtime'
$SteamCmdDir = Join-Path $RepoRoot 'server\steamcmd'
$SteamCmdZip = Join-Path $env:TEMP 'steamcmd.zip'
$SteamCmdExe = Join-Path $SteamCmdDir 'steamcmd.exe'
$AppId = 258550
$CarbonUrl = 'https://github.com/CarbonCommunity/Carbon/releases/download/production_build/Carbon.Windows.Release.zip'
$CarbonZip = Join-Path $env:TEMP 'Carbon.Windows.Release.zip'
$LegacyNested = Join-Path $SteamCmdDir 'steamapps\common\rust_dedicated'
$LegacyNestedAlt = Join-Path $GameDir 'steamcmd\steamapps\common\rust_dedicated'

Write-Host "[FarmKibitka] game dir: $GameDir"
Write-Host "[FarmKibitka] steamcmd: $SteamCmdDir"
New-Item -ItemType Directory -Force -Path $GameDir, $SteamCmdDir | Out-Null

# Migrate: older script put steamcmd inside runtime/
$nestedSteam = Join-Path $GameDir 'steamcmd'
if ((Test-Path $nestedSteam) -and -not (Test-Path $SteamCmdExe)) {
  Write-Host '[FarmKibitka] moving steamcmd out of server/runtime -> server/steamcmd'
  Get-ChildItem -LiteralPath $nestedSteam | ForEach-Object {
    Move-Item -LiteralPath $_.FullName -Destination (Join-Path $SteamCmdDir $_.Name) -Force
  }
  Remove-Item -LiteralPath $nestedSteam -Recurse -Force -ErrorAction SilentlyContinue
}

if (-not (Test-Path $SteamCmdExe)) {
  Write-Host '[FarmKibitka] downloading SteamCMD...'
  Invoke-WebRequest -Uri 'https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip' -OutFile $SteamCmdZip
  Expand-Archive -Path $SteamCmdZip -DestinationPath $SteamCmdDir -Force
  Remove-Item $SteamCmdZip -Force -ErrorAction SilentlyContinue
}

# If a previous run dropped the game under steamapps/common, promote it to GameDir
foreach ($legacy in @($LegacyNested, $LegacyNestedAlt)) {
  $legacyExe = Join-Path $legacy 'RustDedicated.exe'
  $gameExe = Join-Path $GameDir 'RustDedicated.exe'
  if ((Test-Path $legacyExe) -and -not (Test-Path $gameExe)) {
    Write-Host "[FarmKibitka] moving existing install: $legacy -> $GameDir"
    Get-ChildItem -LiteralPath $legacy | ForEach-Object {
      $dest = Join-Path $GameDir $_.Name
      if (Test-Path $dest) {
        if ($_.PSIsContainer) {
          Copy-Item -LiteralPath $_.FullName -Destination $dest -Recurse -Force
          Remove-Item -LiteralPath $_.FullName -Recurse -Force
        } else {
          Move-Item -LiteralPath $_.FullName -Destination $dest -Force
        }
      } else {
        Move-Item -LiteralPath $_.FullName -Destination $dest -Force
      }
    }
  }
}

function Invoke-SteamAppUpdate {
  $scriptPath = Join-Path $env:TEMP 'farmkibitka-steamcmd.txt'
  $lines = @(
    '@ShutdownOnFailedCommand 1',
    '@NoPromptForPassword 1',
    "force_install_dir `"$GameDir`"",
    'login anonymous',
    $(if ($Validate) { "app_update $AppId validate" } else { "app_update $AppId" }),
    'quit'
  )
  Set-Content -LiteralPath $scriptPath -Value $lines -Encoding ASCII
  Write-Host "[FarmKibitka] steamcmd script: $scriptPath"
  & $SteamCmdExe +runscript $scriptPath
  return $LASTEXITCODE
}

$dedicated = Join-Path $GameDir 'RustDedicated.exe'
$maxAttempts = 3
for ($attempt = 1; $attempt -le $maxAttempts; $attempt++) {
  if (Test-Path $dedicated) {
    Write-Host '[FarmKibitka] RustDedicated.exe already present; refreshing via steamcmd...'
  } else {
    Write-Host "[FarmKibitka] Steam app $AppId attempt $attempt/$maxAttempts -> $GameDir"
  }
  $code = Invoke-SteamAppUpdate
  Write-Host "[FarmKibitka] steamcmd exit: $code"
  if (Test-Path $dedicated) { break }
  Start-Sleep -Seconds 2
}

if (-not (Test-Path $dedicated)) {
  throw "RustDedicated.exe not found in $GameDir after steamcmd"
}

if (-not $SkipCarbon) {
  Write-Host '[FarmKibitka] downloading Carbon Windows Release...'
  Invoke-WebRequest -Uri $CarbonUrl -OutFile $CarbonZip
  Expand-Archive -Path $CarbonZip -DestinationPath $GameDir -Force
  Remove-Item $CarbonZip -Force -ErrorAction SilentlyContinue
  New-Item -ItemType Directory -Force -Path (Join-Path $GameDir 'carbon\logs') | Out-Null
  Write-Host '[FarmKibitka] Carbon extracted over game root'
}

Write-Host '[FarmKibitka] local install OK'
Write-Host 'Next: .\deploy\local-start.ps1'
