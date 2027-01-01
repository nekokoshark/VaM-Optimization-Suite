param(
 [Parameter(Mandatory=$true)][string]$GameRoot,
 [Parameter(Mandatory=$true)][string]$OutputDir,
 [ValidateSet('Both','PSP-SteamVR','PICOXR')][string]$Profile='Both'
)
$ErrorActionPreference='Stop'
$GameRoot=(Resolve-Path -LiteralPath $GameRoot).Path
if(-not(Test-Path -LiteralPath (Join-Path $GameRoot 'VaM.exe'))){throw 'Target VaM.exe missing'}
$m=Join-Path $GameRoot 'VaM_Data\Managed';$b=Join-Path $GameRoot 'BepInEx\core'
$refs=@('mscorlib','System','System.Core','UnityEngine','UnityEngine.CoreModule','Assembly-CSharp','SteamVR','SteamVR_Actions','UnityEngine.UIModule','UnityEngine.UI'|ForEach-Object{"/r:$m\$_.dll"})
$refs+="/r:$b\BepInEx.dll","/r:$b\0Harmony.dll"
foreach($r in $refs){if(-not(Test-Path -LiteralPath $r.Substring(3) -PathType Leaf)){throw "Missing compile reference $r"}}
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(-not(Test-Path -LiteralPath $csc -PathType Leaf)){throw 'Missing Windows .NET Framework C# compiler'}
New-Item -ItemType Directory -Path $OutputDir -Force|Out-Null
$targets=@(@{name='steam';dll='SteamVaM.dll';profile='PSP-SteamVR'},@{name='pico';dll='PicoVaM.dll';profile='PICOXR'})
foreach($t in $targets){
 if($Profile -ne 'Both' -and $t.profile -ne $Profile){continue}
 $folder=Join-Path $PSScriptRoot ("src\"+$t.name)
 $files=@('Bridge.cs','Input.cs','Signals.cs'|ForEach-Object{Join-Path $folder $_})
 $out=Join-Path $OutputDir $t.dll
 if(Test-Path -LiteralPath $out){throw "Compile output already exists: $out"}
 & $csc /nologo /noconfig /nostdlib+ /utf8output @refs /target:library ("/out:"+$out) @files
 if($LASTEXITCODE -ne 0 -or -not(Test-Path -LiteralPath $out -PathType Leaf)){throw "Bridge compilation failed $($t.name)"}
 $sha=(Get-FileHash -LiteralPath $out -Algorithm SHA256).Hash
 Write-Output "BRIDGE_BUILD_PASS $($t.dll) SHA256=$sha"
}

