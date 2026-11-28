#Requires -Version 5.1
<#
.SYNOPSIS
  Stop the local RustDedicated.exe that belongs to server/runtime/
#>
[CmdletBinding()]
param(
  [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
)

$ErrorActionPreference = 'Stop'
$RuntimePath = Join-Path $RepoRoot 'server\runtime'
if (-not (Test-Path $RuntimePath)) {
  Write-Host '[FarmKibitka] no server/runtime - nothing to stop'
  return
}
$Runtime = (Resolve-Path $RuntimePath).Path

$procs = Get-Process -Name 'RustDedicated' -ErrorAction SilentlyContinue |
  Where-Object {
    try { $_.Path -and $_.Path -like "$Runtime*" } catch { $false }
  }

if (-not $procs) {
  Write-Host '[FarmKibitka] no local RustDedicated running'
  return
}

foreach ($p in $procs) {
  Write-Host "[FarmKibitka] stopping PID $($p.Id)"
  Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
}

$deadline = (Get-Date).AddSeconds(20)
while ((Get-Date) -lt $deadline) {
  $left = Get-Process -Name 'RustDedicated' -ErrorAction SilentlyContinue |
    Where-Object { try { $_.Path -like "$Runtime*" } catch { $false } }
  if (-not $left) { break }
  Start-Sleep -Milliseconds 400
}

Write-Host '[FarmKibitka] stopped'
