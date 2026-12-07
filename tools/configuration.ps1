function Get-JapaneseAISettings {
    $root=Split-Path $PSScriptRoot -Parent
    $values=@{}
    function Add-Settings($node,[string]$prefix) {
        foreach($property in $node.PSObject.Properties){
            $key=if($prefix){$prefix+':'+$property.Name}else{$property.Name}
            if($property.Value -is [pscustomobject]){Add-Settings $property.Value $key}else{$values[$key]=$property.Value}
        }
    }
    $environmentName=if($env:DOTNET_ENVIRONMENT){$env:DOTNET_ENVIRONMENT}elseif($env:ASPNETCORE_ENVIRONMENT){$env:ASPNETCORE_ENVIRONMENT}else{'Development'}
    foreach($file in @('appsettings.json',"appsettings.$environmentName.json")){
        $path=Join-Path $root "JapaneseAI.Api\$file"
        if(Test-Path -LiteralPath $path){Add-Settings (Get-Content -LiteralPath $path -Raw -Encoding UTF8|ConvertFrom-Json) ''}
        elseif($file -eq 'appsettings.json'){throw 'Copy JapaneseAI.Api/appsettings.example.json to appsettings.json and configure it.'}
    }
    foreach($entry in [Environment]::GetEnvironmentVariables().GetEnumerator()){
        if($entry.Key.Contains('__')){$values[$entry.Key.Replace('__',':')]=$entry.Value}
    }
    return [pscustomobject]$values
}
