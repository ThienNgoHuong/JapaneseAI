param([ValidateSet('Validate','Migrate','Import','Test')][string]$Action='Validate')
$ErrorActionPreference='Stop'
$repoRoot=Split-Path $PSScriptRoot
Push-Location $repoRoot
try {
    if ($Action -ne 'Validate') {
        if (-not $env:GRAMMAR_TEST_CONNECTION) {
            $secretFile=Join-Path $env:APPDATA 'Microsoft\UserSecrets\c2f6b6cf-9e0f-4276-ada8-43fd82ae3927\secrets.json'
            $settings=Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json
            $env:GRAMMAR_TEST_CONNECTION=$settings.'ConnectionStrings:GrammarConnection'
            if (-not $env:GRAMMAR_TEST_CONNECTION -and $settings.ConnectionStrings) {
                $env:GRAMMAR_TEST_CONNECTION=$settings.ConnectionStrings.GrammarConnection
            }
        }
        if (-not $env:GRAMMAR_TEST_CONNECTION) { throw 'Missing GrammarConnection. Configure the test database connection in API User Secrets.' }
        $env:GRAMMAR_SOURCE_DIRECTORY=Join-Path $repoRoot 'data\hanabira\grammar'
    }
    switch ($Action) {
        'Validate' { dotnet run --project JapaneseAI.GrammarImporter -- data/hanabira/grammar }
        'Migrate' {
            dotnet tool restore
            if ($LASTEXITCODE -ne 0) { throw 'Tool restore failed.' }
            dotnet tool run dotnet-ef database update --project JapaneseAI.DAL --startup-project JapaneseAI.GrammarImporter --context GrammarDbContext
        }
        'Import' { dotnet run --project JapaneseAI.GrammarImporter -- data/hanabira/grammar --apply }
        'Test' { dotnet test JapaneseAI.Grammar.Tests/JapaneseAI.Grammar.Tests.csproj }
    }
    if ($LASTEXITCODE -ne 0) { throw "Grammar $Action failed (exit $LASTEXITCODE)." }
} finally { Pop-Location }
