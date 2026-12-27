param([Parameter(Mandatory=$true)][string]$GameRoot)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).Path
$m=Join-Path $root 'VaM_Data\Managed'; $b=Join-Path $root 'BepInEx\core'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs=@('mscorlib.dll','System.dll','System.Core.dll','Assembly-CSharp.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.XRModule.dll','UnityEngine.VRModule.dll','UnityEngine.UnityWebRequestModule.dll')|ForEach-Object {Join-Path $m $_}
$refs+=@('BepInEx.dll','0Harmony.dll')|ForEach-Object {Join-Path $b $_}
$plugin=Join-Path $PSScriptRoot 'VaM.TextureCacheWarm.dll'
& $csc /nologo /noconfig /nostdlib+ /target:library "/out:$plugin" ("/reference:"+($refs -join ',')) (Join-Path $PSScriptRoot 'TextureCacheWarm.cs')
if($LASTEXITCODE -ne 0){throw "Plugin compile failed: $LASTEXITCODE"}
$fixture=Join-Path $PSScriptRoot 'WarmFixture.exe'
& $csc /nologo /noconfig /nostdlib+ "/out:$fixture" ("/reference:"+(($refs+@($plugin)) -join ',')) (Join-Path $PSScriptRoot 'WarmFixture.cs')
if($LASTEXITCODE -ne 0){throw "Fixture compile failed: $LASTEXITCODE"}
Get-FileHash -LiteralPath $plugin -Algorithm SHA256
