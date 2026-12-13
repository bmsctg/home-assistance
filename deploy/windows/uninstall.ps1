#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Stops and removes the P1Watch Windows service and its files in Program Files.
        powershell -ExecutionPolicy Bypass -File .\uninstall.ps1
#>
$ErrorActionPreference = 'Stop'

$serviceName = 'P1Watch'
$destination = Join-Path $env:ProgramFiles 'P1Watch'

if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) {
    Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
    sc.exe delete $serviceName | Out-Null
    Write-Host "Service $serviceName removed."
}

if (Test-Path $destination) {
    Remove-Item -Path $destination -Recurse -Force
    Write-Host "Removed $destination."
}

if ([System.Diagnostics.EventLog]::SourceExists($serviceName)) {
    Remove-EventLog -Source $serviceName
}
