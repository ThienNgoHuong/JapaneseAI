param(
    [ValidateSet('Status','Setup','Fetch','Furigana','Migrate','Validate','Import','Test')][string]$Action='Status',
    [ValidateSet('all','wikipedia','digital-agency','aozora')][string]$Source='all',
    [ValidateRange(1,100)][int]$MaxImages=6,
    [switch]$Refresh,
    [switch]$Offline
)
$ErrorActionPreference='Stop'
$repoRoot=Split-Path $PSScriptRoot
$python=Join-Path $repoRoot 'tools\reading\.venv\Scripts\python.exe'
Push-Location $repoRoot
try {
    if ($Action -in @('Setup','Fetch','Furigana','Test')) {
        if (-not (Test-Path -LiteralPath $python)) {
            python -m venv tools/reading/.venv
            if ($LASTEXITCODE -ne 0) { throw 'Python virtual environment creation failed.' }
            & $python -m pip install -r tools/reading/requirements.txt
            if ($LASTEXITCODE -ne 0) { throw 'Reading dependencies installation failed.' }
        }
    }
    if ($Action -in @('Migrate','Import','Test')) {
        if (-not $env:JAPANESEAI_TEST_CONNECTION) {
            . (Join-Path $PSScriptRoot 'configuration.ps1')
            $settings=Get-JapaneseAISettings
            $env:JAPANESEAI_TEST_CONNECTION=$settings.'ConnectionStrings:TestConnection'
            if (-not $env:JAPANESEAI_TEST_CONNECTION -and $settings.ConnectionStrings) {
                $env:JAPANESEAI_TEST_CONNECTION=$settings.ConnectionStrings.TestConnection
            }
        }
        if (-not $env:JAPANESEAI_TEST_CONNECTION) { throw 'Configure ReadingConnection in JapaneseAI.Api/appsettings.json.' }
        $env:READING_REPO_ROOT=$repoRoot
    }
    switch ($Action) {
        'Status' {
            if (Test-Path data/readings/library/progress.json) {
                Get-Content data/readings/library/progress.json -Encoding UTF8
                return
            }
            if (Test-Path data/readings/fetch-progress.json) { Get-Content data/readings/fetch-progress.json -Encoding UTF8 }
            if (Test-Path data/readings/manifest.json) {
                $manifest=Get-Content data/readings/manifest.json -Encoding UTF8 -Raw | ConvertFrom-Json
                $manifest.articles | Group-Object source | Select-Object Name,Count | Format-Table
                $images=@($manifest.articles.media | Where-Object status -eq 'Downloaded')
                Write-Output "Downloaded image references: $($images.Count)"
            } else { Write-Output 'No complete manifest yet. Use -Action Fetch to prepare the pilot.' }
            return
        }
        'Setup' {
            & $python -m pip install -r tools/reading/requirements.txt
            if ($LASTEXITCODE -ne 0) { throw 'Reading dependency update failed.' }
            return
        }
        'Furigana' { & $python -X utf8 tools/reading/enrich_readings.py data/readings/manifest.json }
        'Fetch' {
            $fetchArgs=@('--repo', $repoRoot, '--source', $Source, '--max-images', $MaxImages)
            if ($Refresh) { $fetchArgs += '--refresh' }
            if ($Offline) { $fetchArgs += '--offline' }
            & $python -X utf8 tools/reading/fetch_readings.py @fetchArgs
        }
        'Migrate' {
            dotnet tool restore
            if ($LASTEXITCODE -ne 0) { throw 'EF tool restore failed.' }
            dotnet tool run dotnet-ef database update --project JapaneseAI.DAL --startup-project JapaneseAI.ReadingImporter --context JapaneseAIDbContext
        }
        'Validate' { dotnet run --project JapaneseAI.ReadingImporter -- data/readings/manifest.json data/reading-media }
        'Import' { dotnet run --project JapaneseAI.ReadingImporter -- data/readings/manifest.json data/reading-media --apply }
        'Test' {
            & $python -X utf8 -m unittest discover -s tools/reading -p 'test_*.py' -v
            if ($LASTEXITCODE -ne 0) { throw 'Reading Python tests failed.' }
            dotnet test JapaneseAI.Tests/JapaneseAI.Tests.csproj --filter FullyQualifiedName~JapaneseAI.Reading.Tests
        }
    }
    if ($LASTEXITCODE -ne 0) { throw "Reading $Action failed (exit $LASTEXITCODE)." }
} finally { Pop-Location }
