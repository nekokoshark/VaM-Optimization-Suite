param([string]$CacheRoot=(Join-Path $env:LOCALAPPDATA 'VaM-Optimization-Suite\render-cache'))
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Render-Common.ps1')
$m=Get-SuiteManifest $PSScriptRoot
$zip=Get-Asset $m.assets.source $CacheRoot
$src=Join-Path $CacheRoot ('ofxr-src-'+[guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $zip -DestinationPath $src
$cm=(Get-Command cmake.exe -ErrorAction SilentlyContinue)
if($cm){$exe=$cm.Source}else{$exe=Join-Path $env:ProgramFiles 'Microsoft Visual Studio\2022\Community\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'}
if(!(Test-Path -LiteralPath $exe)){throw 'Install official VS 2022 C++ development tools, Windows SDK incl. fxc, and CMake 3.24+.'}
$b=Join-Path $src 'build-vrs'
& $exe -S (Join-Path $src 'source') -B $b -G 'Visual Studio 17 2022' -A x64 -DXRFG_SERIALIZE_NVAPI_VRS=ON -DXRFG_BUILD_STANDALONE=OFF -DXRFG_BUILD_TESTS=ON
if($LASTEXITCODE){throw 'Configure failed'}
& $exe --build $b --config Release --parallel 4 --target XR_APILAYER_XRFrameBridge_diagnostic xrfg_core_tests xrfg_fps_overlay_tests xrfg_optical_flow_tests xrfg_device_threading_tests xrfg_dynamic_cover_policy
if($LASTEXITCODE){throw 'Build failed'}
$ct=Join-Path (Split-Path $exe -Parent) 'ctest.exe'
& $ct --test-dir $b -C Release --output-on-failure -R '^(xrfg_core_tests|xrfg_fps_overlay_tests|xrfg_optical_flow_tests|xrfg_device_threading_disabled)$'
if($LASTEXITCODE){throw 'Tests failed'}
& (Join-Path $b 'Release\xrfg_dynamic_cover_policy.exe');if($LASTEXITCODE){throw 'Policy test failed'}
Get-FileHash -LiteralPath (Join-Path $b 'Release\XR_APILAYER_XRFrameBridge_diagnostic.dll') -Algorithm SHA256
Write-Host 'Source build candidate tested independently. Binary timestamps may differ. Review before replacing the pinned release; no game files changed.'
