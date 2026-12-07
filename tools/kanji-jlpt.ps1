param([ValidateSet('Preview','Apply')][string]$Action='Preview', [ValidateSet('Test','Main')][string]$Target='Test')
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'configuration.ps1')
$secrets=Get-JapaneseAISettings
$key=if($Target -eq 'Main'){'ConnectionStrings:DefaultConnection'}else{'ConnectionStrings:TestConnection'}
$connection=$secrets.$key
if(!$connection){throw "Missing configured connection for $Target"}
$oldConnection=$env:KANJI_JLPT_CONNECTION
$oldAudit=$env:KANJI_JLPT_AUDIT_ROOT
try {
    $env:KANJI_JLPT_CONNECTION=$connection
    $env:KANJI_JLPT_AUDIT_ROOT=Join-Path $repo 'data\hanabira\kanji\audit'
    $build=Join-Path $repo 'context\kanji-jlpt-build'
    dotnet build (Join-Path $repo 'JapaneseAI.KanjiJlptImporter\JapaneseAI.KanjiJlptImporter.csproj') -o $build --nologo -v quiet
    if($LASTEXITCODE -ne 0){throw 'Importer build failed'}
    $flags=@()
    if($Action -eq 'Apply'){$flags+='--apply'}
    if($Target -eq 'Main'){$flags+='--main'}
    dotnet (Join-Path $build 'JapaneseAI.KanjiJlptImporter.dll') @flags
    if($LASTEXITCODE -ne 0){throw 'JLPT import failed'}
} finally {
    $env:KANJI_JLPT_CONNECTION=$oldConnection
    $env:KANJI_JLPT_AUDIT_ROOT=$oldAudit
}
