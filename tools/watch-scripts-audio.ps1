param([ValidateRange(1,60)][int]$IntervalSeconds=3,[switch]$Once)
[Console]::OutputEncoding=New-Object System.Text.UTF8Encoding($false)
$OutputEncoding=[Console]::OutputEncoding
$path=Join-Path (Split-Path $PSScriptRoot) 'data\script-audio\progress.json'
while ($true) {
    if (-not (Test-Path $path)) { Write-Output 'Waiting for kana audio progress...'; if ($Once) { break }; Start-Sleep $IntervalSeconds; continue }
    $share=[IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete
    $stream=[IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,$share)
    $reader=New-Object IO.StreamReader($stream,[Text.Encoding]::UTF8,$true)
    try { $state=$reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
    if (-not $Once) { Clear-Host }
    $process=Get-Process -Id $state.pid -ErrorAction SilentlyContinue
    Write-Output 'KANA AUDIO - local recordings / test database'
    Write-Output "Status: $($state.status) | PID: $($state.pid) | Process alive: $([bool]$process)"
    Write-Output "Files ready: $($state.downloaded) / $($state.total) | Current sound: $($state.current)"
    if ($state.heartbeat) { Write-Output "Heartbeat: $($state.heartbeat)" }
    if ($state.retryAt) {
        $remaining=[Math]::Max(0,[Math]::Ceiling([double]$state.retryAt-[DateTimeOffset]::UtcNow.ToUnixTimeSeconds()))
        Write-Output "Respecting source cooldown: $remaining seconds remaining"
    }
    Write-Output 'Reload Japanese Scripts in the browser to see newly imported recordings.'
    if ($Once -or -not $process -or $state.status -eq 'Completed') { break }
    Start-Sleep $IntervalSeconds
}
