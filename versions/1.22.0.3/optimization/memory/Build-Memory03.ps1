param([Parameter(Mandatory=$true)][string]$GameRoot,[Parameter(Mandatory=$true)][string]$BepInExCore,[Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference='Stop'
$game=(Resolve-Path -LiteralPath $GameRoot).Path;$core=(Resolve-Path -LiteralPath $BepInExCore).Path;$managed=Join-Path $game 'VaM_Data\Managed'
if((Get-FileHash -LiteralPath (Join-Path $managed 'Assembly-CSharp.dll')).Hash -ne '6817470F0F82D668461FBA2E58CE2A954AB5AE68F0F9DA693330AB2CB50FE6BB'){throw 'Build only against original 03'}
if((Get-FileHash -LiteralPath (Join-Path $managed 'ICSharpCode.SharpZipLib.dll')).Hash -ne '40B3D590F95191F3E33E5D00E534FA40F823D9B1BB2A9AFE05F139C4E0A3AF8D'){throw 'SharpZipLib mismatch'}
$out=[IO.Path]::GetFullPath($Output);if(Test-Path -LiteralPath $out){throw 'Refusing to overwrite output'}
$refs=@('mscorlib.dll','System.dll','System.Core.dll','Assembly-CSharp.dll','ICSharpCode.SharpZipLib.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','System.Drawing.dll','UnityEngine.AssetBundleModule.dll','UnityEngine.ImageConversionModule.dll','UnityEngine.AudioModule.dll','UnityEngine.UIModule.dll','UnityEngine.UI.dll','UnityEngine.VRModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.AnimationModule.dll','Bass.Net.dll')|ForEach-Object{"/reference:$(Join-Path $managed $_)"}
$refs+=@('BepInEx.dll','0Harmony.dll')|ForEach-Object{"/reference:$(Join-Path $core $_)"}
$sources=@('AllocatedObjectRetirement.cs', 'AudioEncodedStream.cs', 'BumpNormalRowConverter.cs', 'DependencyErrorPropagation.cs', 'FailedAssetOperationRetirement.cs', 'Memory03Plugin.cs', 'MorphTargetStringReuse.cs', 'TextureScratchLifetime.cs', 'WeakObservationIndex.cs', 'ZipEntryLookup.cs')|ForEach-Object {Join-Path $PSScriptRoot $_}
& (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe') /nologo /noconfig /nostdlib+ /optimize+ /unsafe+ /target:library "/out:$out" @refs @sources
if($LASTEXITCODE -ne 0){throw 'Compile failed'}
Get-FileHash -LiteralPath $out
