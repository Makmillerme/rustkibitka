#Requires -Version 5.1
<#
.SYNOPSIS
  Start local FarmKibitka from server/runtime using .env.local (or .env.local.example).
.NOTES
  Start-Process -ArgumentList array splits on spaces. Build one quoted command line instead.
#>
[CmdletBinding()]
param(
  [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
  [switch]$UpdateFirst
)

$ErrorActionPreference = 'Stop'
$Runtime = Join-Path $RepoRoot 'server\runtime'
$Exe = Join-Path $Runtime 'RustDedicated.exe'
$EnvFile = Join-Path $RepoRoot '.env.local'
if (-not (Test-Path $EnvFile)) {
  $EnvFile = Join-Path $RepoRoot '.env.local.example'
}

if (-not (Test-Path $Exe)) {
  throw "Missing $Exe - run .\deploy\local-install.ps1 first"
}

if ($UpdateFirst) {
  & (Join-Path $PSScriptRoot 'local-install.ps1') -RepoRoot $RepoRoot
}

function Read-DotEnv([string]$Path) {
  $map = @{}
  Get-Content -LiteralPath $Path | ForEach-Object {
    $line = $_.Trim()
    if (-not $line -or $line.StartsWith('#')) { return }
    $i = $line.IndexOf('=')
    if ($i -lt 1) { return }
    $key = $line.Substring(0, $i).Trim()
    $val = $line.Substring($i + 1).Trim()
    $map[$key] = $val
  }
  return $map
}

function Quote-Arg([string]$Value) {
  if ($null -eq $Value) { return '""' }
  if ($Value -match '[\s"]') {
    return '"' + ($Value -replace '"', '\"') + '"'
  }
  return $Value
}

$e = Read-DotEnv $EnvFile
function V([string]$Name, [string]$Default = '') {
  if ($e.ContainsKey($Name) -and $e[$Name]) { return $e[$Name] }
  return $Default
}

# Wait briefly if stop just ran
$deadline = (Get-Date).AddSeconds(15)
while ((Get-Date) -lt $deadline) {
  $existing = Get-Process -Name 'RustDedicated' -ErrorAction SilentlyContinue |
    Where-Object {
      try { $_.Path -and $_.Path -like "$Runtime*" } catch { $false }
    }
  if (-not $existing) { break }
  Start-Sleep -Milliseconds 500
}
if (Get-Process -Name 'RustDedicated' -ErrorAction SilentlyContinue |
    Where-Object { try { $_.Path -like "$Runtime*" } catch { $false } }) {
  throw 'RustDedicated still running. Use .\deploy\local-stop.ps1 first.'
}

$pairs = @(
  @('+server.ip', (V 'RUST_SERVER_IP' '0.0.0.0')),
  @('+server.port', (V 'RUST_SERVER_PORT' '28015')),
  # Facepunch: queryport MUST differ from server.port (else client UI shows "Development Server").
  @('+server.queryport', (V 'RUST_QUERY_PORT' '28017')),
  @('+rcon.ip', (V 'RUST_RCON_IP' '127.0.0.1')),
  @('+rcon.port', (V 'RUST_RCON_PORT' '28016')),
  @('+rcon.password', (V 'RUST_RCON_PASSWORD' 'local-dev-change-me')),
  @('+rcon.web', (V 'RUST_RCON_WEB' '1')),
  @('+server.hostname', (V 'RUST_HOSTNAME' 'Hazyava Rust')),
  @('+server.description', (V 'RUST_DESCRIPTION' 'Farm Kibitka - local test')),
  @('+server.maxplayers', (V 'RUST_MAXPLAYERS' '10')),
  @('+server.worldsize', (V 'RUST_WORLDSIZE' '3500')),
  @('+server.seed', (V 'RUST_SEED' '12345')),
  @('+server.identity', (V 'RUST_IDENTITY' 'farmkibitka-local')),
  @('+server.level', (V 'RUST_LEVEL' 'Procedural Map')),
  @('+server.saveinterval', (V 'RUST_SAVE_INTERVAL' '300')),
  @('+server.tickrate', (V 'RUST_TICKRATE' '30'))
)

# Branding images (must be public direct http(s) URLs to png/jpg).
$logoImg = V 'RUST_LOGOIMAGE' ''
if ($logoImg) { $pairs += , @('+server.logoimage', $logoImg) }
$headerImg = V 'RUST_HEADERIMAGE' ''
if ($headerImg) { $pairs += , @('+server.headerimage', $headerImg) }

# Rust+ companion (Facepunch connectivity test needs this TCP port reachable on public IP).
$appPort = V 'RUST_APP_PORT' '28082'
if ($appPort -and $appPort -ne '0') {
  $pairs += , @('+app.port', $appPort)
  $appPublic = V 'RUST_APP_PUBLICIP' ''
  if ($appPublic) {
    $pairs += , @('+app.publicip', $appPublic)
  }
}

$parts = @('-batchmode', '-nographics')
foreach ($pair in $pairs) {
  $parts += $pair[0]
  $parts += (Quote-Arg $pair[1])
}
$argLine = [string]::Join(' ', $parts)

Write-Host "[FarmKibitka] starting $Exe"
Write-Host "[FarmKibitka] env file: $EnvFile"
Write-Host "[FarmKibitka] level: $(V 'RUST_LEVEL' 'Procedural Map')"
Write-Host '[FarmKibitka] client connect: client.connect 127.0.0.1:28015 (F1 console)'

$p = Start-Process -FilePath $Exe -ArgumentList $argLine -WorkingDirectory $Runtime -PassThru
Write-Host "[FarmKibitka] PID $($p.Id)"
