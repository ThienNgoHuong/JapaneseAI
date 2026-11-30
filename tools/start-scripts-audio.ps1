param([double]$NotBefore=0)
$ErrorActionPreference='Stop'
$repoRoot=Split-Path $PSScriptRoot
$progressPath=Join-Path $repoRoot 'data\script-audio\progress.json'
if (Test-Path $progressPath) {
    $state=Get-Content $progressPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($state.retryAt) { $NotBefore=[Math]::Max($NotBefore,[double]$state.retryAt) }
    if ($state.pid) {
        $process=Get-CimInstance Win32_Process -Filter "ProcessId = $($state.pid)" -ErrorAction SilentlyContinue
        if ($process -and $process.Name -eq 'python.exe' -and $process.CommandLine -like '*fetch_kana_audio.py*') { Write-Output "Audio downloader already running: $($state.pid)"; return }
    }
}
$settings=Get-Content (Join-Path $env:APPDATA 'Microsoft\UserSecrets\c2f6b6cf-9e0f-4276-ada8-43fd82ae3927\secrets.json') -Raw | ConvertFrom-Json
$connection=$settings.'ConnectionStrings:ScriptsConnection'
if (-not $connection -or $connection -notmatch '(?i)(^|;)\s*Database\s*=\s*japanese_ai_test_db\s*(;|$)') { throw 'Audio import requires ScriptsConnection to the test database.' }
Push-Location $repoRoot
$previous=$env:SCRIPTS_TEST_CONNECTION
try {
    dotnet build JapaneseAI.ScriptsImporter/JapaneseAI.ScriptsImporter.csproj -o context/scripts-importer-build --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Scripts importer build failed.' }
    $env:SCRIPTS_TEST_CONNECTION=$connection
    $stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
    $logRoot=Join-Path $repoRoot 'data\script-audio\logs'
    New-Item -ItemType Directory $logRoot -Force | Out-Null
    $python=Join-Path $repoRoot 'tools\scripts\.venv\Scripts\python.exe'
    $script=Join-Path $repoRoot 'tools\scripts\fetch_kana_audio.py'
    $arguments=@('-X','utf8',('"'+$script+'"'),'--repo',('"'+$repoRoot+'"'),'--apply','--until-complete','--not-before',$NotBefore)
    $job=Start-Process $python -ArgumentList $arguments -WindowStyle Hidden -PassThru -WorkingDirectory $repoRoot -RedirectStandardOutput (Join-Path $logRoot "$stamp.stdout.log") -RedirectStandardError (Join-Path $logRoot "$stamp.stderr.log")
    try { $job.PriorityClass='BelowNormal' } catch {}
    Write-Output "Kana audio job started: $($job.Id). Files and logs: data/script-audio/"
} finally { $env:SCRIPTS_TEST_CONNECTION=$previous; Pop-Location }
