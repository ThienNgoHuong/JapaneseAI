param([ValidateSet('Unit','Integration','All')][string]$Category='Unit',[switch]$IncludePersistence,[ValidateSet('Debug','Release')][string]$Configuration='Debug')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'configuration.ps1')
$root=Split-Path $PSScriptRoot -Parent
$previous=$env:JAPANESEAI_TEST_CONNECTION
$previousWrite=$env:ENABLE_AI_REVIEW_TEST_WRITE
try {
    if($Category -ne 'Unit'){
        $settings=Get-JapaneseAISettings
        $env:JAPANESEAI_TEST_CONNECTION=$settings.'ConnectionStrings:TestConnection'
        if($env:JAPANESEAI_TEST_CONNECTION -notmatch '(?i)(^|;)\s*Database\s*=\s*japanese_ai_test_db\s*(;|$)'){throw 'Integration tests require japanese_ai_test_db.'}
        if($IncludePersistence){$env:ENABLE_AI_REVIEW_TEST_WRITE='YES'}
        $env:GRAMMAR_SOURCE_DIRECTORY=Join-Path $root 'data/hanabira/grammar'
        $env:READING_REPO_ROOT=$root;$env:SCRIPTS_REPO_ROOT=$root
        # Legacy test fixtures use dedicated opt-in names; all resolve to the same isolated test target.
        $env:JAPANESEAI_VOCABULARY_TEST_CONNECTION=$env:JAPANESEAI_TEST_CONNECTION
        $env:JAPANESEAI_REVIEW_TEST_CONNECTION=$env:JAPANESEAI_TEST_CONNECTION
    }
    $arguments=@('test',(Join-Path $root 'JapaneseAI.Tests/JapaneseAI.Tests.csproj'),'--nologo','--configuration',$Configuration,'-v','quiet')
    if($Category -ne 'All'){$arguments+=@('--filter',"Category=$Category")}
    & dotnet @arguments
    if($LASTEXITCODE -ne 0){throw 'Tests failed.'}
} finally {$env:JAPANESEAI_TEST_CONNECTION=$previous;$env:ENABLE_AI_REVIEW_TEST_WRITE=$previousWrite}
