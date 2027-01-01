param(
 [Parameter(Mandatory=$true)][string]$GameRoot,
 [Parameter(Mandatory=$true)][string]$OutputDirectory,
 [string]$Python='python',
 [string]$UnityPyDependencies=$PSScriptRoot
)
$ErrorActionPreference='Stop'
$game=(Resolve-Path -LiteralPath $GameRoot).Path
$out=[IO.Path]::GetFullPath($OutputDirectory)
if(Test-Path -LiteralPath $out){throw 'OutputDirectory must not exist'}
if($out.StartsWith($game.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase) -or $out -eq $game){throw 'Separate build output required'}
$core=Join-Path $game 'VaM_Data\Managed\Assembly-CSharp.dll'
if((Get-FileHash -LiteralPath $core).Hash -ne '6817470F0F82D668461FBA2E58CE2A954AB5AE68F0F9DA693330AB2CB50FE6BB'){throw 'Requires genuine original 1.22.0.3'}
& $Python -I (Join-Path $PSScriptRoot 'audit-stock-hair03.py') --game-root $game --unitypy-deps $UnityPyDependencies --dxbc-module $PSScriptRoot --out $out
if($LASTEXITCODE -ne 0){throw 'StockSP extraction or verified rewrite failed'}
$ref=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'verified-output-hashes.json') -Raw|ConvertFrom-Json
foreach($name in @('OphStereoExactBytes.h','OphBlueSanitizedPS.h')){
 $actual=(Get-FileHash -LiteralPath (Join-Path $out $name)).Hash
 if($actual -ne $ref.$name){throw "Local generated output mismatch: $name"}
}
if((Get-FileHash -LiteralPath (Join-Path $out 'StockSP.data')).Hash -ne '7D4AEC2711D7D69059009FBCE69C22221C0C8A1464380D55E4A39087A031CC67'){throw 'StockSP data hash mismatch'}
[pscustomobject]@{Status='PASS';Scope='Exact StockSP local data generated';Output=$out;ShaderHeadersExact=$true;Data='StockSP.data';DataSha256='7D4AEC2711D7D69059009FBCE69C22221C0C8A1464380D55E4A39087A031CC67';Installed=$false}|ConvertTo-Json