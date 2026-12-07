param([ValidateSet('Inspect','Check','MigrateTest')][string]$Action='Check')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
dotnet build (Join-Path $root 'JapaneseAI.DatabaseSetup/JapaneseAI.DatabaseSetup.csproj') -o (Join-Path $root 'context/database-setup') --nologo -v quiet
if($LASTEXITCODE -ne 0){throw 'Database setup build failed.'}
$arguments=@('--repo',$root)
switch($Action){'Inspect'{$arguments+='--inspect'}'Check'{$arguments+='--check'}'MigrateTest'{$arguments+=@('--migrate-test','--apply')}}
dotnet (Join-Path $root 'context/database-setup/JapaneseAI.DatabaseSetup.dll') @arguments
if($LASTEXITCODE -ne 0){throw 'Database setup operation failed.'}
