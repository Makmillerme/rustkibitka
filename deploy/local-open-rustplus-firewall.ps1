#Requires -Version 5.1
#Requires -RunAsAdministrator
<#
.SYNOPSIS
  Allow inbound TCP for Rust+ companion port (default 28082).
  Run elevated once:  Right-click PowerShell → Run as administrator → .\deploy\local-open-rustplus-firewall.ps1
#>
param(
  [int]$Port = 28082
)

$ErrorActionPreference = 'Stop'
$name = "FarmKibitka Rust+ companion $Port"
$existing = Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue
if ($existing) {
  Write-Host "[FarmKibitka] firewall rule already exists: $name"
} else {
  New-NetFirewallRule -DisplayName $name -Direction Inbound -Action Allow -Protocol TCP -LocalPort $Port -Profile Any | Out-Null
  Write-Host "[FarmKibitka] created firewall rule: $name"
}

Write-Host "[FarmKibitka] Also forward TCP $Port on your router to this PC's LAN IP."
Write-Host "[FarmKibitka] Then restart the server and check RCON: app.info"
