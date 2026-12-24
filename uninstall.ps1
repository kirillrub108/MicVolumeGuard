#Requires -Version 5.1
<#
.SYNOPSIS
    Completely removes MicVolumeGuard autostart, task and files.
#>
param(
    [switch]$KeepFiles
)
$ErrorActionPreference = 'SilentlyContinue'

Get-Process MicVolumeGuard -ErrorAction SilentlyContinue | Stop-Process -Force
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'MicVolumeGuard' -ErrorAction SilentlyContinue
cmd.exe /c 'schtasks /delete /tn "MicVolumeGuard" /f >nul 2>&1'

if (-not $KeepFiles) {
    $installDir = Join-Path $env:LOCALAPPDATA 'MicVolumeGuard'
    if (Test-Path $installDir) {
        # Delayed removal so the script itself can exit before deleting its folder
        Start-Process cmd.exe -WindowStyle Hidden -ArgumentList "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q `"$installDir`""
    }
}
Write-Host "[OK] MicVolumeGuard autostart and scheduled task removed."
