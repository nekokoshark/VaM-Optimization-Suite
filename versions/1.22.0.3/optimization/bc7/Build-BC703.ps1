param([Parameter(Mandatory=$true)][string]$Official03,[Parameter(Mandatory=$true)][string]$BepInExCore,[Parameter(Mandatory=$true)][string]$OutputDir)
$ErrorActionPreference='Stop'
$m=Join-Path $Official03 'VaM_Data\Managed';$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if((Get-FileHash -Algorithm SHA256 -LiteralPath "$m\Assembly-CSharp.dll").Hash -ne '6817470F0F82D668461FBA2E58CE2A954AB5AE68F0F9DA693330AB2CB50FE6BB'){throw 'Official 03 reference required'}
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
$refs=@('mscorlib.dll','System.dll','System.Core.dll','Assembly-CSharp.dll','UnityEngine.dll','UnityEngine.CoreModule.dll')|ForEach-Object {Join-Path $m $_};$refs+=@('BepInEx.dll','0Harmony.dll')|ForEach-Object {Join-Path $BepInExCore $_}
& $csc /nologo /noconfig /nostdlib+ /target:library "/out:$OutputDir\Aery.VaM03.Bc7Load.dll" ("/reference:"+($refs -join ',')) (Join-Path $PSScriptRoot 'Bc7Load03.cs')
if($LASTEXITCODE){throw 'Plugin build failed'}
& $csc /nologo "/out:$OutputDir\Bc7Compat03.exe" (Join-Path $PSScriptRoot 'Bc7CacheCompatibility.cs') (Join-Path $PSScriptRoot 'TextureCacheStreamIO.cs') (Join-Path $PSScriptRoot 'Bc7CompatCli.source.cs')
if($LASTEXITCODE){throw 'Helper build failed'}
Get-FileHash -Algorithm SHA256 -LiteralPath "$OutputDir\Aery.VaM03.Bc7Load.dll","$OutputDir\Bc7Compat03.exe"
