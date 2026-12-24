#Requires -Version 5.1
# Re-enables Microsoft's Voice Clarity APO device disabled by disable-voice-clarity.ps1.
#Requires -RunAsAdministrator

$devices = Get-PnpDevice -Class AudioProcessingObject -ErrorAction SilentlyContinue |
    Where-Object { $_.InstanceId -match 'VOCAEFFECTPACK' -or $_.FriendlyName -eq 'Voice Clarity' }

foreach ($d in $devices) {
    & pnputil.exe /enable-device $d.InstanceId
    Write-Host "Enabled: $($d.FriendlyName) ($($d.InstanceId))"
}
