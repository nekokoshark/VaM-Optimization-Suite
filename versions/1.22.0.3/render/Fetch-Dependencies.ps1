param([string]$CacheRoot=(Join-Path $env:LOCALAPPDATA 'VaM-Optimization-Suite\render-cache'),[switch]$FixedOnly,[switch]$IncludeSource,[switch]$IncludeOpenComposite)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Render-Common.ps1')
$m=Get-SuiteManifest $PSScriptRoot
if($FixedOnly){Get-Asset $m.assets.fixed $CacheRoot}else{Get-Asset $m.assets.custom $CacheRoot;Get-Asset $m.assets.valve $CacheRoot}
Get-Asset $m.assets.ofxr $CacheRoot
if($IncludeSource){Get-Asset $m.assets.source $CacheRoot}
if($IncludeOpenComposite){Get-Asset $m.assets.opencomposite $CacheRoot}
Write-Host 'All requested dependency downloads verified. No game files changed.'
