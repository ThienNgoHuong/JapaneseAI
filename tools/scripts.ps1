param([ValidateSet('Setup','Fetch','Migrate','Validate','Import','Status','Test')][string]$Action='Status',[switch]$Offline)
$ErrorActionPreference='Stop'
$repoRoot=Split-Path $PSScriptRoot
$python=Join-Path $repoRoot 'tools\scripts\.venv\Scripts\python.exe'
Push-Location $repoRoot
try {
    if ($Action -eq 'Setup') {
        if (-not (Test-Path $python)) { python -m venv tools/scripts/.venv }
        & $python -m pip install -r tools/scripts/requirements.txt
        if ($LASTEXITCODE -ne 0) { throw 'Scripts audio dependency setup failed.' }
        return
    }
    if ($Action -in @('Migrate','Import','Test')) {
        . (Join-Path $PSScriptRoot 'configuration.ps1')
        $settings=Get-JapaneseAISettings
        $env:JAPANESEAI_TEST_CONNECTION=$settings.'ConnectionStrings:TestConnection'
        if (-not $env:JAPANESEAI_TEST_CONNECTION) { throw 'Configure ScriptsConnection in JapaneseAI.Api/appsettings.json.' }
        $env:SCRIPTS_REPO_ROOT=$repoRoot
    }
    switch ($Action) {
        'Status' {
            if (Test-Path data/script-audio/progress.json) { Get-Content data/script-audio/progress.json -Encoding UTF8 }
            return
        }
        'Fetch' {
            $arguments=@('--repo',$repoRoot)
            if ($Offline) { $arguments+='--offline' }
            & $python -X utf8 tools/scripts/fetch_kana_audio.py @arguments
        }
        'Migrate' {
            dotnet tool restore
            if ($LASTEXITCODE -ne 0) { throw 'EF tool restore failed.' }
            dotnet tool run dotnet-ef database update --project JapaneseAI.DAL --startup-project JapaneseAI.ScriptsImporter --context JapaneseAIDbContext
        }
        'Validate' { dotnet run --project JapaneseAI.ScriptsImporter -- data/script-audio/manifest.json data/script-audio }
        'Import' { dotnet run --project JapaneseAI.ScriptsImporter -- data/script-audio/manifest.json data/script-audio --apply }
        'Test' {
            & $python -X utf8 -m unittest discover -s tools/scripts -p 'test_*.py' -v
            if ($LASTEXITCODE -ne 0) { throw 'Scripts Python tests failed.' }
            dotnet test JapaneseAI.Tests/JapaneseAI.Tests.csproj --filter FullyQualifiedName~JapaneseAI.Scripts.Tests
        }
    }
    if ($LASTEXITCODE -ne 0) { throw "Scripts $Action failed (exit $LASTEXITCODE)." }
} finally { Pop-Location }
