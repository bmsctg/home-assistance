#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Installs (or updates) P1Watch as a Windows service. Run from the published folder that holds
    P1Watch.exe and appsettings.Production.json, in an elevated PowerShell:
        powershell -ExecutionPolicy Bypass -File .\install.ps1
#>
$ErrorActionPreference = 'Stop'

$serviceName = 'P1Watch'
$source      = $PSScriptRoot
$destination = Join-Path $env:ProgramFiles 'P1Watch'
$exe         = Join-Path $destination 'P1Watch.exe'
$secrets     = 'appsettings.Production.json'

if (-not (Test-Path (Join-Path $source 'P1Watch.exe'))) {
    throw "P1Watch.exe not found next to install.ps1 ($source)."
}

function Read-Setting([string] $prompt, [string] $default) {
    $value = Read-Host "$prompt [$default]"
    if ([string]::IsNullOrWhiteSpace($value)) { $default } else { $value.Trim() }
}

# First install: ask for the settings instead of shipping secrets in the download.
# On updates, the settings already in Program Files are kept.
$installedSecrets = Join-Path $destination $secrets
if (-not (Test-Path (Join-Path $source $secrets)) -and -not (Test-Path $installedSecrets)) {
    Write-Host 'No settings found. Press Enter to accept a [default].'
    $meter    = Read-Setting 'Meter address' 'http://192.168.0.23/'
    $trigger  = [double](Read-Setting 'Alert when usage is at or above (kW)' '2.0')
    $clear    = [double](Read-Setting 'Back to normal below (kW)' ([string]($trigger * 0.75)))
    $token    = Read-Setting 'Telegram bot token (from @BotFather, /mybots > API Token; empty = no Telegram)' ''
    $chatId   = if ($token) { Read-Setting 'Telegram chat id' '' } else { '' }
    $topic    = Read-Setting 'ntfy topic (empty = no ntfy)' ''

    if (-not $token -and -not $topic) { throw 'Enable at least one channel: Telegram or ntfy.' }

    $settings = [ordered]@{
        P1Watch = [ordered]@{
            Meter         = [ordered]@{ BaseAddress = $meter }
            Alert         = [ordered]@{ TriggerKw = $trigger; ClearKw = $clear }
            Notifications = [ordered]@{
                Ntfy     = [ordered]@{ Enabled = [bool]$topic; Topic = $topic }
                Telegram = [ordered]@{ Enabled = [bool]$token; BotToken = $token; ChatId = $chatId }
            }
        }
    }
    $settings | ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $source $secrets) -Encoding UTF8
}

# Stop an existing install so its files can be replaced.
$existing = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($existing -and $existing.Status -ne 'Stopped') {
    Write-Host "Stopping $serviceName..."
    Stop-Service -Name $serviceName -Force
    (Get-Service -Name $serviceName).WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
}

Write-Host "Copying files to $destination..."
New-Item -ItemType Directory -Path $destination -Force | Out-Null
Copy-Item -Path (Join-Path $source '*') -Destination $destination -Recurse -Force

# The settings file holds the bot token: readable only by admins, SYSTEM and the service account.
$secretsPath = Join-Path $destination $secrets
icacls $secretsPath /inheritance:r /grant:r 'Administrators:F' 'SYSTEM:F' 'NT AUTHORITY\LOCAL SERVICE:R' | Out-Null

# The app logs warnings and errors to the Application event log under this source.
if (-not [System.Diagnostics.EventLog]::SourceExists($serviceName)) {
    New-EventLog -LogName Application -Source $serviceName
}

if (-not $existing) {
    Write-Host "Creating service $serviceName..."
    New-Service -Name $serviceName -BinaryPathName "`"$exe`"" -DisplayName 'P1Watch power alerts' `
        -Description 'Polls the HomeWizard P1 meter and sends alerts on high power usage.' | Out-Null
}

# Least privilege, start after boot once the network is up, restart a minute after any crash.
sc.exe config $serviceName obj= 'NT AUTHORITY\LocalService' password= '' start= delayed-auto | Out-Null
sc.exe failure $serviceName reset= 86400 actions= restart/60000/restart/60000/restart/60000 | Out-Null

Start-Service -Name $serviceName
Start-Sleep -Seconds 3
Get-Service -Name $serviceName | Format-Table -AutoSize Name, Status, StartType
Write-Host "Installed. Warnings and alerts appear in Event Viewer > Windows Logs > Application (source: $serviceName)."
