param([ValidateSet('Validate','Migrate','Import','Test')][string]$Action='Validate')
$ErrorActionPreference='Stop'
$repoRoot=Split-Path $PSScriptRoot
Push-Location $repoRoot
try {
    if ($Action -ne 'Validate') {
        if (-not $env:JAPANESEAI_TEST_CONNECTION) {
            . (Join-Path $PSScriptRoot 'configuration.ps1')
            $settings=Get-JapaneseAISettings
            $env:JAPANESEAI_TEST_CONNECTION=$settings.'ConnectionStrings:TestConnection'
            if (-not $env:JAPANESEAI_TEST_CONNECTION -and $settings.ConnectionStrings) {
                $env:JAPANESEAI_TEST_CONNECTION=$settings.ConnectionStrings.TestConnection
            }
        }
        if (-not $env:JAPANESEAI_TEST_CONNECTION) { throw 'Missing GrammarConnection. Configure the test database connection in JapaneseAI.Api/appsettings.json.' }
        $env:GRAMMAR_SOURCE_DIRECTORY=Join-Path $repoRoot 'data\hanabira\grammar'
    }
    switch ($Action) {
        'Validate' { dotnet run --project JapaneseAI.GrammarImporter -- data/hanabira/grammar }
        'Migrate' {
            dotnet tool restore
            if ($LASTEXITCODE -ne 0) { throw 'Tool restore failed.' }
            dotnet tool run dotnet-ef database update --project JapaneseAI.DAL --startup-project JapaneseAI.GrammarImporter --context JapaneseAIDbContext
        }
        'Import' { dotnet run --project JapaneseAI.GrammarImporter -- data/hanabira/grammar --apply }
        'Test' { dotnet test JapaneseAI.Tests/JapaneseAI.Tests.csproj --filter FullyQualifiedName~JapaneseAI.Grammar.Tests }
    }
    if ($LASTEXITCODE -ne 0) { throw "Grammar $Action failed (exit $LASTEXITCODE)." }
} finally { Pop-Location }
