[CmdletBinding()]
param(
    [switch]$KeepCertificate,
    [switch]$RemoveLogs
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$cer = Join-Path $dist 'DriveTemperatureWidget.cer'

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this script from an elevated PowerShell window (Run as administrator).'
}

Get-Process -Name 'DriveTemperature.WidgetProvider' -ErrorAction SilentlyContinue |
    ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }
Get-AppxPackage -Name 'DriveTemperatureWidget' -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue

if (-not $KeepCertificate) {
    $thumbprint = $null
    if (Test-Path -LiteralPath $cer) {
        $certificate = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($cer)
        $thumbprint = $certificate.Thumbprint
    }

    $trusted = Get-ChildItem 'Cert:\LocalMachine\TrustedPeople' -ErrorAction SilentlyContinue |
        Where-Object { $_.Subject -like '*CN=DriveTemperatureWidget*' -or ($thumbprint -and $_.Thumbprint -eq $thumbprint) }
    $trusted | Remove-Item -Force -ErrorAction SilentlyContinue
}

if ($RemoveLogs) {
    Remove-Item -LiteralPath (Join-Path $env:LOCALAPPDATA 'DriveTemperatureWidget') -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host 'Uninstalled DriveTemperature widget package. HardwareMonitorService was not changed.'
