param([ValidateSet('Check','Migrate','GrantAdmin')][string]$Action='Check',[string]$Email,[ValidateSet('Test','Main')][string]$Target='Test')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'configuration.ps1')
$root=Split-Path $PSScriptRoot -Parent
$config=Get-JapaneseAISettings
$previous=$env:JAPANESEAI_TEST_CONNECTION
$previousAdmin=$env:JAPANESEAI_ADMIN_CONNECTION
try {
    if($Target -eq 'Main' -and $Action -ne 'GrantAdmin'){throw 'Only explicit GrantAdmin supports -Target Main; schema setup stays test-only.'}
    $env:JAPANESEAI_TEST_CONNECTION=$config.'ConnectionStrings:TestConnection'
    if($Target -eq 'Main'){$env:JAPANESEAI_ADMIN_CONNECTION=$config.'ConnectionStrings:DefaultConnection'}
    if(-not $env:JAPANESEAI_TEST_CONNECTION){throw 'Configure TestConnection in JapaneseAI.Api/appsettings.json.'}
    dotnet build (Join-Path $root 'JapaneseAI.AuthSetup/JapaneseAI.AuthSetup.csproj') -o (Join-Path $root 'context/auth-setup') --nologo -v quiet
    if($LASTEXITCODE -ne 0){throw 'Auth setup build failed.'}
    $command=Join-Path $root 'context/auth-setup/JapaneseAI.AuthSetup.dll'
    switch($Action){
        'Check' {dotnet $command --check}
        'Migrate' {dotnet $command --migrate}
        'GrantAdmin' {if(-not $Email){throw 'Supply -Email for an already confirmed account.'};if($Target -eq 'Main'){dotnet $command --grant-admin $Email --main}else{dotnet $command --grant-admin $Email}}
    }
    if($LASTEXITCODE -ne 0){throw 'Auth operation failed.'}
} finally {$env:JAPANESEAI_TEST_CONNECTION=$previous;$env:JAPANESEAI_ADMIN_CONNECTION=$previousAdmin}
