param([ValidateRange(1,500)][int]$BatchSize=200,[ValidateRange(0,60)][int]$DelaySeconds=2,[ValidateRange(0,2147483647)][int]$Limit=0,[switch]$Preview,[switch]$Inventory)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=New-Object System.Text.UTF8Encoding($false)
$OutputEncoding=[Console]::OutputEncoding
$repo=Split-Path $PSScriptRoot -Parent
$output=Join-Path $repo 'context/jlpt-worker'
Push-Location $repo
try {
    dotnet build JapaneseAI.TranslationWorker/JapaneseAI.TranslationWorker.csproj -c Release -o $output --nologo -v quiet
    if($LASTEXITCODE -ne 0){throw 'JLPT worker build failed.'}
    $workerArgs=@('--vocabulary-jlpt','--batch-size',"$BatchSize",'--delay-seconds',"$DelaySeconds",'--limit',"$Limit")
    if($Inventory){$workerArgs+='--inventory'}elseif(-not $Preview){$workerArgs+='--apply'}
    $logDir=Join-Path $repo 'data/vocabulary-jlpt'
    New-Item -ItemType Directory -Path $logDir -Force | Out-Null
    $log=Join-Path $logDir ('console-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'.log')
    Write-Host "Log: $log"
    # PowerShell 5's native stderr handling must not terminate the pipeline before the worker preserves its checkpoint.
    $ErrorActionPreference='Continue'
    & dotnet (Join-Path $output 'JapaneseAI.TranslationWorker.dll') @workerArgs 2>&1 | Tee-Object -FilePath $log
    $workerExit=$LASTEXITCODE
    if($workerExit -ne 0){Write-Host 'Worker stopped. Fix key/quota/configuration and run the SAME script again to resume.'}
    exit $workerExit
} finally {Pop-Location}
