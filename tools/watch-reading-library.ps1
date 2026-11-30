param([ValidateRange(1,60)][int]$IntervalSeconds=3, [switch]$Once)
[Console]::OutputEncoding=New-Object System.Text.UTF8Encoding($false)
$OutputEncoding=[Console]::OutputEncoding
$progressPath=Join-Path (Split-Path $PSScriptRoot) 'data\readings\library\progress.json'
function Read-Progress {
    # FileShare.Delete lets the writer atomically replace the file while we read.
    $share=[System.IO.FileShare]::ReadWrite -bor [System.IO.FileShare]::Delete
    $stream=[System.IO.File]::Open($progressPath,[System.IO.FileMode]::Open,[System.IO.FileAccess]::Read,$share)
    $reader=New-Object System.IO.StreamReader($stream,[System.Text.Encoding]::UTF8,$true)
    try { return ($reader.ReadToEnd() | ConvertFrom-Json -ErrorAction Stop) }
    finally { $reader.Dispose() }
}
while ($true) {
    if (Test-Path -LiteralPath $progressPath) {
        try { $state=Read-Progress }
        catch {
            if ($Once) { throw }
            Write-Output 'Status temporarily unavailable; retrying...'
            Start-Sleep -Seconds $IntervalSeconds
            continue
        }
        $terminal=$state.status -in @('Completed','CompletedWithShortfall','Failed','Interrupted','StoppedAtLimit')
        $process=Get-Process -Id $state.pid -ErrorAction SilentlyContinue
        # Monitoring does not need privileged access to another process command line.
        $alive=$process -and $process.ProcessName -eq 'python'
        $displayStatus=$state.status
        if (-not $terminal -and -not $alive) { $displayStatus='STOPPED - process exited; checkpoint retained' }
        if (-not $Once) { Clear-Host }
        Write-Output 'READING LIBRARY - local furigana, external sources, test DB'
        Write-Output "Status: $displayStatus | PID: $($state.pid) | Updated: $($state.updatedAt)"
        if ($state.heartbeatAt) { Write-Output "Heartbeat: $($state.heartbeatAt)" }
        if ($state.network) {
            $network=$state.network
            Write-Output "Activity: $($network.phase) | Host: $($network.host)"
            if ($network.retryAt) {
                $now=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
                $remaining=[Math]::Max(0,[Math]::Ceiling([double]$network.retryAt-$now))
                Write-Output "Source cooldown/retry: $remaining seconds remaining"
            }
        }
        foreach ($source in @('aozora','wikipedia','digital-agency')) {
            $count=$state.imported.$source
            if ($null -eq $count) { $count=0 }
            Write-Output "$source : $count / $($state.targets.$source)"
        }
        Write-Output "Committed batches: $($state.batches) | Staged: $($state.staged) | Skipped/failed candidates: $($state.failed)"
        if ($state.current) { $state.current | ConvertTo-Json -Compress | Write-Output }
        if ($state.error) { Write-Output $state.error }
        if ($Once -or $terminal) { break }
        if (-not $alive) {
            Write-Output 'Resume: powershell -NoProfile -File tools/start-reading-library.ps1'
            break
        }
    } else {
        Write-Output 'Waiting for the Reading job to create its checkpoint...'
        if ($Once) { break }
    }
    Start-Sleep -Seconds $IntervalSeconds
}
