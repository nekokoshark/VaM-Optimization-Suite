param(
 [Parameter(Mandatory=$true)][string]$GameRoot,
 [Parameter(Mandatory=$true)][ValidateSet('VDXR','PSP-SteamVR','PICOXR')][string]$Profile,
 [switch]$Check,
 [switch]$PrepareSteamCopy
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2
$root=(Resolve-Path -LiteralPath $GameRoot).Path.TrimEnd('\','/')
$lock=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'dependencies.lock.json') -Raw|ConvertFrom-Json).optimization
function Hash([string]$Path){if(Test-Path -LiteralPath $Path -PathType Leaf){return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()};return $null}
function RequireFile([string]$Path){if(-not(Test-Path -LiteralPath $Path -PathType Leaf)){throw "Missing local dependency: $Path"};return (Resolve-Path -LiteralPath $Path).Path}
function Valve([string]$Path){
 if(-not(Test-Path -LiteralPath $Path -PathType Leaf)){return $false}
 $sig=Get-AuthenticodeSignature -LiteralPath $Path
 return ($sig.Status -eq 'Valid' -and $sig.SignerCertificate -and $sig.SignerCertificate.Subject -match '(?:^|,\s*)CN=Valve')
}
function Stopped {
 if(Get-Process VaM,VaMSteamVR -ErrorAction SilentlyContinue){throw 'Close VaM and VaMSteamVR normally first.'}
}
function Copy-SteamData([string]$Loader){
 Stopped
 $source=Join-Path $root 'VaM_Data';$data=Join-Path $root 'VaMSteamVR_Data'
 $exe=Join-Path $root 'VaMSteamVR.exe'
 if((Test-Path -LiteralPath $exe) -or (Test-Path -LiteralPath $data)){throw 'Steam copy already exists; no overwrite. Repair or recreate a backed-up copy explicitly.'}
 if(-not(Valve $Loader)){throw 'No verified official Valve OpenVR loader'}
 # Build the copy entirely from the user's own installed game, never the release package.
 $stage=Join-Path $root ('VaMSteamVR.stage-'+[guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory -Path $stage|Out-Null
 foreach($item in Get-ChildItem -LiteralPath $source -Force){
  if($item.Name -eq 'StreamingAssets'){
   New-Item -ItemType Junction -Path (Join-Path $stage $item.Name) -Target $item.FullName|Out-Null
  }elseif($item.Name -eq 'PluginCache'){
   New-Item -ItemType Directory -Path (Join-Path $stage $item.Name)|Out-Null
  }elseif($item.Name -eq 'Plugins'){
   $folder=Join-Path $stage 'Plugins';New-Item -ItemType Directory -Path $folder|Out-Null
   Get-ChildItem -LiteralPath $item.FullName -Force|Where-Object{$_.Name -notlike 'openvr_api*.dll'}|Copy-Item -Destination $folder -Recurse
   Copy-Item -LiteralPath $Loader -Destination (Join-Path $folder 'openvr_api.dll')
  }else{Copy-Item -LiteralPath $item.FullName -Destination $stage -Recurse}
 }
 foreach($n in 'Assembly-CSharp.dll','SteamVR.dll','SteamVR_Actions.dll'){
  if((Hash (Join-Path $source "Managed\$n")) -ne (Hash (Join-Path $stage "Managed\$n")) -or -not(Hash (Join-Path $stage "Managed\$n"))){throw "Steam data copy verification failed: $n"}
 }
 if(Test-Path -LiteralPath $data){throw 'Another Steam data copy appeared'}
 Move-Item -LiteralPath $stage -Destination $data
 Copy-Item -LiteralPath (Join-Path $root 'VaM.exe') -Destination $exe
 Write-Output "STEAM_COPY_READY local files only: $exe"
}
# Verify core and exact acceleration payload; config files deliberately excluded because users can tune them.
if((Hash (Join-Path $root 'UnityPlayer.dll')) -ne $lock.unityPlayerSha256){throw 'Unsupported game build'}
$installedState=Join-Path $root 'VaMSuiteOptimization\state.json'
$skipPerf=$false
if(Test-Path -LiteralPath $installedState){$j=Get-Content -LiteralPath $installedState -Raw|ConvertFrom-Json;if($j.PSObject.Properties['performance']){$skipPerf=!$j.performance}}
foreach($p in $lock.coreTarget.PSObject.Properties){
 if($skipPerf -and $p.Name -in 'BepInEx/plugins/VaM.Performance/VaM.Performance.dll','Custom/Scripts/DiorBear/GPUToolsOptimized/gputoolsoptimized.assetbundle'){continue}
 if((Hash (Join-Path $root $p.Name)) -ne $p.Value){throw "Optimization dependency missing/different: $($p.Name)"}
}
foreach($p in $lock.accelerationPayload.PSObject.Properties){
 $expected=$p.Value
 if($p.Name -eq $lock.quest3Compatibility.path){
  $expected=$lock.quest3Compatibility.sha256
  if(!$skipPerf){$expected=(@($lock.hairProduction.files|Where-Object{$_.path -eq $p.Name}))[0].sha256}
 }elseif($p.Name -eq $lock.memoryCompatibility.path){$expected=$lock.memoryCompatibility.sha256}
 if((Hash (Join-Path $root $p.Name)) -ne $expected){throw "Optimization dependency missing/different: $($p.Name)"}
}
if((Hash (Join-Path $root $lock.textureCacheWarm.path)) -ne $lock.textureCacheWarm.sha256){throw 'Texture cache warm dependency missing/different'}
if(!$skipPerf){foreach($h in $lock.hairProduction.files){if((Hash (Join-Path $root $h.path)) -ne $h.sha256){throw "Hair dependency missing/different: $($h.path)"}}}
$state=Join-Path $root 'VaMSuiteOptimization\state.json'
if(Test-Path -LiteralPath $state){if((Get-Content -LiteralPath $state -Raw|ConvertFrom-Json).status -ne 'installed'){throw 'Optimization suite not in installed state'}}
$exe=RequireFile (Join-Path $root 'VaM.exe')
$api=RequireFile (Join-Path $root 'VaM_Data\Plugins\openvr_api.dll')
$library=$null;$manifest=$null
$active=(Get-ItemProperty 'HKLM:\SOFTWARE\Khronos\OpenXR\1' -Name ActiveRuntime -ErrorAction SilentlyContinue)
$activeManifest=if($active){$active.ActiveRuntime}else{''}
if($Profile -eq 'PSP-SteamVR'){
 $vrpath=Join-Path $env:LOCALAPPDATA 'openvr\openvrpaths.vrpath'
 $runtime=(Get-Content -LiteralPath (RequireFile $vrpath) -Raw|ConvertFrom-Json).runtime[0]
 $library=RequireFile (Join-Path $runtime 'bin\vrclient_x64.dll')
 if(-not(Valve $library)){throw 'SteamVR client signature not verified'}
 if(-not(Valve $api)){
  $nativeApi=Join-Path $root 'VaMSteamVR_Data\Plugins\openvr_api.dll'
  $nativeGame=Join-Path $root 'VaMSteamVR.exe'
  if((-not(Test-Path -LiteralPath $nativeApi)) -and (-not(Test-Path -LiteralPath $nativeGame)) -and $PrepareSteamCopy){
   Copy-SteamData (RequireFile (Join-Path $runtime 'bin\win64\openvr_api.dll'))
  }
  $api=RequireFile $nativeApi;$exe=RequireFile $nativeGame
  if(-not(Valve $api)){throw 'SteamVR copy loader must be signed Valve binary'}
  if((Hash $exe) -ne (Hash (Join-Path $root 'VaM.exe'))){throw 'SteamVR copy executable outdated; rebuild copy locally.'}
  foreach($n in 'Assembly-CSharp.dll','SteamVR.dll','SteamVR_Actions.dll'){
   if((Hash (Join-Path $root "VaMSteamVR_Data\Managed\$n")) -ne (Hash (Join-Path $root "VaM_Data\Managed\$n")) -or -not(Hash (Join-Path $root "VaM_Data\Managed\$n"))){throw "SteamVR copy outdated: $n. Rebuild from optimized game."}
  }
  $stream=Join-Path $root 'VaMSteamVR_Data\StreamingAssets'
  $info=Get-Item -LiteralPath $stream -ErrorAction Stop
  if($info.LinkType -ne 'Junction' -or [IO.Path]::GetFullPath(@($info.Target)[0]) -ne [IO.Path]::GetFullPath((Join-Path $root 'VaM_Data\StreamingAssets'))){throw 'SteamVR data StreamingAssets junction does not match local game'}
 }
}else{
 # Neither SteamVR nor a generic OpenComposite replacement is downloaded blindly.
 if((Hash $api) -ne $lock.openCompositeReferenceSha256.ToLowerInvariant()){throw 'Known OpenComposite reference is not installed. Install a compatible build from official source or supply and validate a licensed local reference; no overwrite.'}
 if($Profile -eq 'PICOXR'){
  $manifest=RequireFile (Join-Path $env:ProgramFiles 'PICO Streaming Service\openxr_runtime_pc\PicoStreamingXRRuntime\picostreaming-openxr.json')
 }else{
  if(-not $activeManifest){throw 'Select VDXR in Virtual Desktop Streamer first'}
  $manifest=RequireFile $activeManifest
 }
 $runtime=(Get-Content -LiteralPath $manifest -Raw|ConvertFrom-Json).runtime
 $library=if([IO.Path]::IsPathRooted($runtime.library_path)){RequireFile $runtime.library_path}else{RequireFile (Join-Path (Split-Path -Parent $manifest) $runtime.library_path)}
 if($Profile -eq 'PICOXR'){
  if($runtime.name.Trim() -ne 'PICO XR Runtime' -or (Split-Path -Leaf $library) -ne 'picostreaming-openxr.dll'){throw 'PICO XR runtime identity mismatch'}
 }elseif("$($runtime.name) $manifest $library" -notmatch '(?i)Virtual\s*Desktop|VDXR'){throw 'Active OpenXR runtime is not VDXR; select it with vendor tool.'}
 $admin=([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
 if($admin -and $activeManifest -ne $manifest){throw 'Launch non-elevated or select this runtime through its vendor software. No registry changes.'}
}
function KnownAdapter([string]$Rel,[string]$Reference){
 $p=Join-Path $root $Rel;$h=Hash $p
 if(-not $h){return $false};if($h -eq $Reference){return $true}
 $s=Join-Path $root 'VaMSuiteOptimization\state.json'
 if(Test-Path -LiteralPath $s){
  $j=Get-Content -LiteralPath $s -Raw|ConvertFrom-Json
  if($j.PSObject.Properties['adapters']){
   foreach($a in @($j.adapters)){if($a.path -eq $Rel -and $a.known -and $a.sha256 -eq $h){return $true}}
  }
 }
 Write-Warning "Input bridge not from this suite/reference; retained without automatic activation: $Rel"
 return $false
}

# A distinct process-scoped route. Optimization package does not enable frame-generation or eye-tracking.
$psi=New-Object Diagnostics.ProcessStartInfo
$psi.FileName=$exe;$psi.WorkingDirectory=$root;$psi.UseShellExecute=$false;$psi.Arguments='-vrmode OpenVR'
foreach($k in 'VAM_PICO_INPUT','VAM_STEAM_INPUT','VAM_NATIVE68','VAM_EYEVRS','VAM_ENABLE_OFXR','XR_ENABLE_API_LAYERS','XR_API_LAYER_PATH','VR_OVERRIDE','XR_RUNTIME_JSON','XRFG_LATE60'){
 $psi.EnvironmentVariables.Remove($k)
}
$psi.EnvironmentVariables['VAM_NATIVE_BRIDGE_NO_FFR']='1'
$psi.EnvironmentVariables['DISABLE_XR_APILAYER_DIENERTECH_VECTORXR']='1'
if($manifest){$psi.EnvironmentVariables['XR_RUNTIME_JSON']=$manifest}
if($Profile -eq 'PSP-SteamVR'){
 $existingBridge=Join-Path $root 'BepInEx\plugins\SteamVaM\SteamVaM.dll'
 if(KnownAdapter 'BepInEx/plugins/SteamVaM/SteamVaM.dll' 'cec27eb9af1fea81e4c8e54b5b2456ca1e8784b270b64825c3ba9c966cbb9a4c'){$psi.EnvironmentVariables['VAM_STEAM_INPUT']='1';$psi.EnvironmentVariables['VAM_STEAM_CLIENT']=$library;$psi.EnvironmentVariables['VAM_STEAM_API']=$api}
}elseif($Profile -eq 'PICOXR'){
 $existingBridge=Join-Path $root 'BepInEx\plugins\PicoVaM\PicoVaM.dll'
 if(KnownAdapter 'BepInEx/plugins/PicoVaM/PicoVaM.dll' 'c00ed4d4d800b36539a170197729dff4689cbd469f7a9669895c5d7cb3ceec84'){$psi.EnvironmentVariables['VAM_PICO_INPUT']='1'}
}
Write-Output "ROUTE_CHECK_PASS profile=$Profile executable=$exe runtime=$library"
if($Check){Write-Output 'Static check only; no game started; XR runtime and headset UX not validated.';exit 0}
Stopped
$p=[Diagnostics.Process]::Start($psi)
for($i=0;$i -lt 100;$i++){
 Start-Sleep -Seconds 1;$p.Refresh();if($p.HasExited){throw 'VaM exited before runtime module was verified'}
 $mods=@($p.Modules|ForEach-Object{$_.FileName})
 if($Profile -ne 'PSP-SteamVR' -and $mods -match '\\vrclient(_x64)?\.dll$'){throw 'Unexpected SteamVR route; close VaM. Game left running.'}
 if($Profile -eq 'PSP-SteamVR' -and $mods -contains $api -and $mods -contains $library){
  Write-Output 'ROUTE_LOADED native Valve OpenVR. Confirm optimization plugins and headset input in BepInEx log.';exit 0
 }
 if($Profile -ne 'PSP-SteamVR' -and $mods -contains $library){
  Write-Output 'ROUTE_LOADED selected OpenXR runtime. Confirm optimization plugins and headset input in BepInEx log.';exit 0
 }
}
throw 'Runtime module not confirmed in 100 seconds; game left running. No success claimed.'

