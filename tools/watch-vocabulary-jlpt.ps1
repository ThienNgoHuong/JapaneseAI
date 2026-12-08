param([switch]$Preview,[switch]$Once)
$repo=Split-Path $PSScriptRoot -Parent
$mode=if($Preview){'preview'}else{'apply'}
$statePath=Join-Path $repo "data/vocabulary-jlpt/$mode/progress.json"
do {
    if(-not $Once){Clear-Host}
    Write-Host 'JapaneseAI | Vocabulary JLPT-only'
    if(Test-Path -LiteralPath $statePath){
        try{
            $state=Get-Content -LiteralPath $statePath -Raw -Encoding UTF8 | ConvertFrom-Json
            $done=[Math]::Max(0,$state.Total-$state.Remaining)
            $percent=if($state.Total -gt 0){[Math]::Min(100,[Math]::Round(100*$done/$state.Total,1))}else{100}
            $filled=[Math]::Min(30,[int]($percent*0.3))
            $bar=('='*$filled)+('-'*(30-$filled))
            $alive=Get-Process -Id $state.Pid -ErrorAction SilentlyContinue
            $age=[Math]::Round(([DateTimeOffset]::UtcNow-[DateTimeOffset]::Parse($state.UpdatedAt)).TotalSeconds)
            Write-Host "[$bar] $percent%"
            Write-Host "Database: $($state.Database) | $($state.Mode) | Status: $($state.Status)"
            Write-Host "Processed: $done / $($state.Total) | Remaining: $($state.Remaining)"
            Write-Host "DB writes recorded: $($state.Written) | Skipped: $($state.Skipped)"
            Write-Host "Requests: $($state.Requests) | Current request size: $($state.BatchSize)"
            Write-Host "PID: $($state.Pid) | Process alive: $([bool]$alive) | Heartbeat age: $age seconds"
            Write-Host "Last success: $($state.LastSuccessAt)"
            if($state.Error){Write-Host "Error: $($state.Error)"}
        }catch{Write-Host 'Checkpoint is being updated; retrying.'}
    }else{Write-Host 'Waiting for worker checkpoint...'}
    if(-not $Once){Start-Sleep -Seconds 2}
}while(-not $Once)
