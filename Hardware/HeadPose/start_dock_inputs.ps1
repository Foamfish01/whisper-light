
param(
    [ValidateSet('Both', 'Pose', 'Camera')]
    [string] $InputDevice = 'Both'
)

$ErrorActionPreference = 'Stop'
$taskName = 'LXB External USB Camera'
if ($InputDevice -in @('Pose', 'Both')) {
    $poseUrl = 'http://127.0.0.1:8765/api/state?compact=1'
    $sample = $null
    try {
        $sample = Invoke-RestMethod -Uri $poseUrl -TimeoutSec 2
    } catch {
        Write-Output 'Starting the local ESP32 pose bridge.'
    }
    if ($sample -and $sample.mode -ne 'live') {
        throw 'Port 8765 is occupied by a demo or replay pose bridge. Close it before starting live USB pose.'
    } elseif ($sample) {
        Write-Output "Pose bridge already running ($($sample.state))."
        if ($sample.state -eq 'disconnected') {
            throw 'Pose paused after a USB fault. Check the device first, then use Reconnect at http://127.0.0.1:8765/.'
        }
    } else {
        $existing = Get-CimInstance Win32_Process -Filter "Name = 'python.exe' OR Name = 'pythonw.exe'" |
            Where-Object { $_.CommandLine -match 'viewer_3d.py' }
        if ($existing) {
            throw 'A pose viewer is running, but port 8765 did not respond. A second bridge was not started.'
        } else {
            $psi = [System.Diagnostics.ProcessStartInfo]::new()
            $psi.FileName = Join-Path $PSScriptRoot '.venv/Scripts/python.exe'
            $psi.WorkingDirectory = $PSScriptRoot
            $psi.UseShellExecute = $false
            $psi.CreateNoWindow = $true
            $nativeArgs = @((Join-Path $PSScriptRoot 'viewer_3d.py'), '--no-browser', '--no-record')
            foreach ($arg in $nativeArgs) { $psi.ArgumentList.Add($arg) }
            [System.Diagnostics.Process]::Start($psi) | Out-Null
        }
    }
}
if ($InputDevice -in @('Camera', 'Both')) {
    if ($InputDevice -eq 'Both') {
        # Do not open the camera if pose input failed to start or has stalled.
        $deadline = [DateTime]::UtcNow.AddSeconds(12)
        $fresh = 0
        do {
            Start-Sleep -Milliseconds 250
            try {
                $sample = Invoke-RestMethod -Uri $poseUrl -TimeoutSec 1
            } catch {
                $sample = $null
            }
            if ($sample.state -in @('stale','error','disconnected')) { throw 'Pose unavailable. Camera not started.' }
            if ($sample.mode -eq 'live' -and $sample.state -eq 'streaming' -and $sample.age_ms -ge 0 -and $sample.age_ms -lt 200) {
                $fresh++
            } else {
                $fresh = 0
            }
        } while ($fresh -lt 4 -and [DateTime]::UtcNow -lt $deadline)
        if ($fresh -lt 4) {throw 'No stable pose input. Camera not started.'}
    }
    $target = @(Get-PnpDevice -Class Camera,Image -PresentOnly -ErrorAction SilentlyContinue | Where-Object {
        $_.InstanceId -like 'USB\VID_349C&PID_3307&MI_00\*' -and $_.Status -eq 'OK'
    })
    if ($target.Count -ne 1) {throw 'Expected one healthy HD video camera. No camera started.'}
    if ((Get-ScheduledTask -TaskName $taskName).State -eq 'Running') {
        Write-Output 'Camera already running.'
        return
    }
    $scheduler = Join-Path $env:SystemRoot 'System32/schtasks.exe'
    $nativeArgs = @('/Run', '/TN', $taskName)
    & $scheduler @nativeArgs
    $schedulerExit = $LASTEXITCODE
    if ($schedulerExit -ne 0) {
        throw "Could not start the registered camera task ($schedulerExit)."
    }
    Write-Output 'HD video background recognition requested. Run StopGestureCamera.cmd to release the camera.'
}
