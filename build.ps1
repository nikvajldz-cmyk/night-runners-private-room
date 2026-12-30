param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference='Stop'
$game=(Resolve-Path -LiteralPath $GameDir).Path
foreach($folder in 'Plugin','Launcher','Adapters/Music','Adapters/Spec','Adapters/Tape','Host','ModsTest','FeatureTest','GateLab'){
 dotnet build "$PSScriptRoot/$folder" -c Release -p:SkipCopy=true -p:DebugType=None -p:DebugSymbols=false -p:NuGetAudit=false "-p:GameDir=$game" -v:q
 if($LASTEXITCODE){throw $folder}
}
