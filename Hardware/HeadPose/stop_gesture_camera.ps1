$ErrorActionPreference = 'Stop'
$task = 'LXB External USB Camera'
if ((Get-ScheduledTask -TaskName $task).State -ne 'Running') {return}
$event = [Threading.EventWaitHandle]::new($true, [Threading.EventResetMode]::ManualReset, 'Local\LXB.Gesture.Stop.v2')
try {
    $null = $event.Set()
    $deadline = [DateTime]::UtcNow.AddSeconds(12)
    do {
        Start-Sleep -Milliseconds 250
        if ((Get-ScheduledTask -TaskName $task).State -ne 'Running') {return}
    } while ([DateTime]::UtcNow -lt $deadline)
    throw 'Camera has not confirmed shutdown. Do not restart the camera.'
} finally {
    $event.Dispose()
}
