#Requires -Version 5.1
# Optional helper: disables Microsoft's Voice Clarity APO device (all mics).
# Run as Administrator. Reversible with enable-voice-clarity.ps1.
#Requires -RunAsAdministrator

$devices = Get-PnpDevice -Class AudioProcessingObject -ErrorAction SilentlyContinue |
    Where-Object { $_.InstanceId -match 'VOCAEFFECTPACK' -or $_.FriendlyName -eq 'Voice Clarity' }

if (-not $devices) {
    Write-Host "Voice Clarity APO device not found on this PC."
    exit 0
}

foreach ($d in $devices) {
    & pnputil.exe /disable-device $d.InstanceId
    Write-Host "Disabled: $($d.FriendlyName) ($($d.InstanceId))"
}
