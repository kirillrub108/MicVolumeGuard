#Requires -Version 5.1
<#
.SYNOPSIS
    Installs MicVolumeGuard per-user (no admin rights required).
.DESCRIPTION
    Copies the program to %LOCALAPPDATA%\MicVolumeGuard, builds it from source if needed,
    adds a Run key for logon autostart and a scheduled task (every 5 minutes) for self-healing.
#>
$ErrorActionPreference = 'Stop'

$sourceDir  = $PSScriptRoot
$installDir = Join-Path $env:LOCALAPPDATA 'MicVolumeGuard'
$exePath    = Join-Path $installDir 'MicVolumeGuard.exe'

New-Item -ItemType Directory -Path $installDir -Force | Out-Null

$srcExe = Join-Path $sourceDir 'MicVolumeGuard.exe'
if (-not (Test-Path $srcExe)) {
    & cmd.exe /c "`"$(Join-Path $sourceDir 'build.bat')`""
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
}

# Stop old running instance before overwriting
Get-Process MicVolumeGuard -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

Copy-Item $srcExe $exePath -Force
$srcCs = Join-Path $sourceDir 'MicVolumeGuard.cs'
if (Test-Path $srcCs) {
    Copy-Item $srcCs (Join-Path $installDir 'MicVolumeGuard.cs') -Force
}

# 1. Autostart at user logon (current user only)
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
Set-ItemProperty -Path $runKey -Name 'MicVolumeGuard' -Value ('"' + $exePath + '"')

# 2. Self-healing task every 5 minutes (Mutex prevents duplicate instances)
# Running schtasks through cmd avoids PowerShell 5.1 stderr handling issues on missing task
cmd.exe /c 'schtasks /delete /tn "MicVolumeGuard" /f >nul 2>&1'
cmd.exe /c "schtasks /create /tn `"MicVolumeGuard`" /tr `"\`"$exePath\`"`" /sc minute /mo 5 /f >nul"
if ($LASTEXITCODE -ne 0) { throw "Failed to create scheduled task (exit code $LASTEXITCODE)." }

Start-Process $exePath
Write-Host "[OK] MicVolumeGuard installed and started: $exePath"
Write-Host "     Look for a green circle icon with a microphone in the system tray (it may be hidden under the ^ arrow)."
