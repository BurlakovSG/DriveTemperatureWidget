[CmdletBinding()]
param(
    [string]$DistDirectory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($DistDirectory)) {
    $DistDirectory = Join-Path $root 'dist'
}
$dist = [System.IO.Path]::GetFullPath($DistDirectory)

$msix = Join-Path $dist 'DriveTemperatureWidget.msix'
$cer = Join-Path $dist 'DriveTemperatureWidget.cer'
$serviceRoot = Join-Path (Split-Path -Parent $root) 'Service'

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this script from an elevated PowerShell window (Run as administrator).'
}

foreach ($file in @($msix, $cer)) {
    if (-not (Test-Path -LiteralPath $file)) {
        throw "Missing required file: $file. Run scripts\package.ps1 first."
    }
}

Write-Host '1/4 Checking HardwareMonitorService...'
$service = Get-Service -Name 'HardwareMonitorService' -ErrorAction SilentlyContinue
if (-not $service) {
    $serviceExe = Join-Path $serviceRoot 'dist\HardwareMonitorService.exe'
    $serviceInstaller = Join-Path $serviceRoot 'scripts\install-service.ps1'
    if ((Test-Path -LiteralPath $serviceExe) -and (Test-Path -LiteralPath $serviceInstaller)) {
        Write-Host '   Service is not installed; installing HardwareMonitorService...'
        & $serviceInstaller -ServiceExe $serviceExe
    }
    else {
        throw 'HardwareMonitorService is not installed. Install it first (see Service\README.md).'
    }
}
else {
    Write-Host "   Service status: $($service.Status)"
}

Write-Host '2/4 Removing previous widget package...'
Get-Process -Name 'DriveTemperature.WidgetProvider' -ErrorAction SilentlyContinue |
    ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }
Get-AppxPackage -Name 'DriveTemperatureWidget' -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue

Write-Host '3/4 Trusting development certificate in LocalMachine\TrustedPeople...'
Import-Certificate -FilePath $cer -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null

Write-Host '4/4 Installing MSIX package...'
try {
    Add-AppxPackage -Path $msix -ForceApplicationShutdown
}
catch {
    Write-Host "   First install attempt failed: $($_.Exception.Message)"
    Write-Host '   Enabling sideloading policy and retrying...'
    $unlockKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'
    New-Item -Path $unlockKey -Force | Out-Null
    New-ItemProperty -Path $unlockKey -Name AllowAllTrustedApps -PropertyType DWord -Value 1 -Force | Out-Null
    Add-AppxPackage -Path $msix -ForceApplicationShutdown
}

$package = Get-AppxPackage -Name 'DriveTemperatureWidget' | Select-Object -First 1
if (-not $package) {
    throw 'Package installation did not register DriveTemperatureWidget.'
}
Write-Host "   Installed package: $($package.PackageFullName)"

Write-Host ''
Write-Host 'Installed successfully.'
Write-Host 'Open the Widgets Board with Win+W, click +, find the Drive temperature widget and pin it.'
Write-Host 'To select a specific drive, open the widget menu (...) and choose Customize widget.'
