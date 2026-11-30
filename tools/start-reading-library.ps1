param([switch]$RetryFailed)
$ErrorActionPreference='Stop'
$repoRoot=Split-Path $PSScriptRoot
$python=Join-Path $repoRoot 'tools\reading\.venv\Scripts\python.exe'
$jobScript=Join-Path $repoRoot 'tools\reading\reading_library.py'
$secretFile=Join-Path $env:APPDATA 'Microsoft\UserSecrets\c2f6b6cf-9e0f-4276-ada8-43fd82ae3927\secrets.json'
$settings=Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json
$connection=$settings.'ConnectionStrings:ReadingConnection'
if (-not $connection -and $settings.ConnectionStrings) { $connection=$settings.ConnectionStrings.ReadingConnection }
if (-not $connection -or $connection -notmatch '(?i)(^|;)\s*Database\s*=\s*japanese_ai_test_db\s*(;|$)') {
    throw 'Reading library requires ReadingConnection to japanese_ai_test_db. No worker was started.'
}
if (-not (Test-Path -LiteralPath $python)) { throw 'Run tools/reading.ps1 -Action Setup first.' }
$progressPath=Join-Path $repoRoot 'data\readings\library\progress.json'
if (Test-Path -LiteralPath $progressPath) {
    $progress=Get-Content -LiteralPath $progressPath -Raw | ConvertFrom-Json
    $running=Get-CimInstance Win32_Process -Filter "ProcessId = $($progress.pid)" -ErrorAction SilentlyContinue
    if ($running -and $running.Name -eq 'python.exe' -and $running.CommandLine -like '*reading_library.py*') {
        Write-Output "Reading library is already running (PID $($progress.pid)); no duplicate started."
        return
    }
}
Push-Location $repoRoot
$previousConnection=$env:READING_TEST_CONNECTION
try {
    # Build only ReadingImporter -> DAL. No API host or TranslationWorker entry point.
    dotnet build JapaneseAI.ReadingImporter/JapaneseAI.ReadingImporter.csproj -o context/reading-library-importer --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Reading importer build failed.' }
    $env:READING_TEST_CONNECTION=$connection
    $logRoot=Join-Path $repoRoot 'data\readings\library\logs'
    New-Item -ItemType Directory $logRoot -Force | Out-Null
    $stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
    $stdout=Join-Path $logRoot "$stamp.stdout.log"
    $stderr=Join-Path $logRoot "$stamp.stderr.log"
    $arguments=@('-X','utf8',('"'+$jobScript+'"'),'--repo',('"'+$repoRoot+'"'))
    if ($RetryFailed) { $arguments+='--retry-failed' }
    $process=Start-Process -FilePath $python -ArgumentList $arguments -WorkingDirectory $repoRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    try { $process.PriorityClass='BelowNormal' } catch { Write-Warning 'Could not lower Reading process priority.' }
    Write-Output "Reading library PID: $($process.Id)"
    Write-Output 'Targets: Aozora 300, Wikipedia 500, Digital Agency up to 100. Test DB only.'
    Write-Output "Log: $stdout"
    Write-Output "Status: $progressPath"
} finally {
    $env:READING_TEST_CONNECTION=$previousConnection
    Pop-Location
}
