param([Parameter(Mandatory=$true)][ValidateSet('VDXR','PSP-SteamVR','PICOXR','SteamVR-OpenVR')][string]$Profile,[string]$VaMRoot,[switch]$NoFG,[switch]$NoVRS,[switch]$Check,[switch]$Calibrate)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Render-Common.ps1')
if(!$VaMRoot){$VaMRoot=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path}
$root=(Resolve-Path -LiteralPath $VaMRoot).Path
Test-TargetGame $root
$m=Get-SuiteManifest $PSScriptRoot
Assert-VaM03 $root $m
$journal=Join-Path $root 'tools\VaMSuiteRender\transaction.json'
if(!(Test-Path -LiteralPath $journal) -or (Get-Content -LiteralPath $journal -Raw|ConvertFrom-Json).gameVersion -ne '1.22.0.3'){throw 'Wrong or missing 0.3 render transaction'}
$dxgi=Join-Path $root 'dxgi.dll'
$custom=(!$NoVRS -and (Test-ExactFile $dxgi $m.files.customDxgi))
if(!$NoVRS -and !$custom -and !(Test-ExactFile $dxgi $m.files.fixedDxgi)){throw 'Unknown or missing VRS DLL. Re-run the Render installer.'}
if($NoVRS -and (Test-Path -LiteralPath $dxgi)){Write-Warning 'Pre-existing DXGI mod remains installed; no new VRS installed. Its behavior is not controlled by this selection.'}
if($Profile -eq 'SteamVR-OpenVR' -and !$NoFG){throw 'OFXR is OpenXR only. Native OpenVR must use -NoFG.'}
$api=Join-Path $root 'VaM_Data\Plugins\openvr_api.dll'
if($Profile -ne 'SteamVR-OpenVR' -and !(Test-ExactFile $api $m.files.oldOpenComposite) -and !(Test-ExactFile $api $m.assets.opencomposite.sha256)){throw 'Expected known OpenComposite loader; use Install-Render with explicit OpenComposite replacement.'}
$layerDir=Join-Path $PSScriptRoot 'ofxr'
$layerDLL=Join-Path $layerDir 'XR_APILAYER_XRFrameBridge_diagnostic.dll'
if(!$NoFG -and !(Test-ExactFile $layerDLL $m.files.ofxr)){throw 'OFXR VRS-serialized layer missing or changed.'}
$runtime=Get-RuntimeInfo $Profile
$exe=Join-Path $root 'VaM.exe'
if($Profile -eq 'SteamVR-OpenVR'){$native=Get-NativeGame $root $runtime -Prepare:(!$Check -and !$Calibrate);$exe=$native.Exe;$api=$native.Api;if(!$native.Ready){Write-Host 'Native game copy will be prepared from local files during actual launch.'}}
$tracker=Join-Path $PSScriptRoot 'eye\tracker.exe'; $trackerDir=Split-Path -Parent $tracker
$trackerReady=(Test-ExactFile $tracker $m.files.tracker) -and (Test-ExactFile (Join-Path $trackerDir 'openvr_api.dll') $m.assets.valve.sha256)
$hasGaze=Test-PicoGaze
$steamRunning=[bool](Get-Process vrserver -ErrorAction SilentlyContinue)
$fit=Join-Path $trackerDir 'fit.bin'
$calibrated=(Test-Path -LiteralPath $fit -PathType Leaf) -and ((Get-Item -LiteralPath $fit).Length -eq 32)
$eye=if($NoVRS){'VRS not selected (existing mods unchanged)'}else{Get-EyeMode $Profile $hasGaze $trackerReady $calibrated $steamRunning $custom}
Write-Host "Profile: $Profile | runtime: $($runtime.Manifest) | active: $($runtime.Active) | FG requested: $(!$NoFG)"
Write-Host "Eye selection: $eye"
if($Check){Write-Host 'Static checks passed. No game or tracker started. Runtime and headset rendering still need verification.';exit 0}
if(!$runtime.Active){throw "Select $Profile as current OpenXR runtime in its official PC software. No global settings changed."}
if(Test-TargetRunning $root){throw 'Save and exit VaM in this installation first.'}
if($Calibrate){
 if($Profile -notin 'PSP-SteamVR','SteamVR-OpenVR' -or !$steamRunning -or !$trackerReady -or !$hasGaze){throw 'Calibration requires running SteamVR, known tracker, and recent PICO eye signal.'}
 Push-Location $trackerDir
 try{& $tracker calibrate;if($LASTEXITCODE -ne 0){throw 'Calibration failed. Fixed VRS remains available.'}}finally{Pop-Location}
 exit 0
}
if($eye -eq 'CALIBRATION_REQUIRED'){
 Write-Host 'PICO gaze detected. Complete the calibration when ready.'
 if((Read-Host 'Calibrate now? [y/N]') -match '^[yY]$'){
  Push-Location $trackerDir
  try{& $tracker calibrate; if($LASTEXITCODE -eq 0){$eye='EYE_CANDIDATE'}else{$eye='FIXED: calibration failed'}}finally{Pop-Location}
 }else{$eye='FIXED: calibration skipped'}
}
if($eye -eq 'EYE_CANDIDATE'){
 Push-Location $trackerDir
 try{& $tracker check;if($LASTEXITCODE -ne 0){$eye='FIXED: calibration check failed'}}finally{Pop-Location}
}
$psi=New-Object Diagnostics.ProcessStartInfo
$psi.UseShellExecute=$false
$psi.FileName=$exe
$psi.WorkingDirectory=$root
$psi.Arguments='-vrmode OpenVR'
$e=$psi.EnvironmentVariables
foreach($k in 'VAM_NATIVE68','VAM_STEAM_INPUT','VAM_STEAM_CLIENT','VAM_STEAM_API','VAM_PICO_INPUT','VAM_EYEVRS','VAM_NATIVE_BRIDGE_NO_FFR','XR_RUNTIME_JSON','XR_ENABLE_API_LAYERS','XR_API_LAYER_PATH','VAM_ENABLE_OFXR','XRFG_LATE60','XRFG_DISABLE_OFXR_BRIDGE','VECTORXR_CONFIG_PATH','VECTORXR_LOG_PATH','VECTORXR_SEEN_APPS_PATH','VR_OVERRIDE'){$e.Remove($k)}
if($runtime.Manifest){$e['XR_RUNTIME_JSON']=$runtime.Manifest}
$e['DISABLE_XR_APILAYER_DIENERTECH_VECTORXR']='1'
if($NoFG){$e['XRFG_DISABLE_OFXR_BRIDGE']='1'}else{
 $e['VAM_ENABLE_OFXR']='1';$e['XR_API_LAYER_PATH']=$layerDir;$e['XR_ENABLE_API_LAYERS']='XR_APILAYER_XRFrameBridge_diagnostic'
}
if($Profile -in 'PSP-SteamVR','SteamVR-OpenVR' -and (Test-Path -LiteralPath (Join-Path $root 'BepInEx\plugins\SteamVaM\SteamVaM.dll'))){
 $e['VAM_STEAM_INPUT']='1';$e['VAM_STEAM_CLIENT']=$runtime.Library;$e['VAM_STEAM_API']=$api
}
if($Profile -eq 'PICOXR' -and (Test-Path -LiteralPath (Join-Path $root 'BepInEx\plugins\PicoVaM\PicoVaM.dll'))){$e['VAM_PICO_INPUT']='1'}
$session=$null
if($eye -eq 'EYE_CANDIDATE'){$session='/vam/pico/eye/'+[guid]::NewGuid().ToString('N');$e['VAM_EYEVRS']=$session}
Write-Host "Launching $Profile; $eye; FG=$(!$NoFG). Check headset and fresh logs."
$p=[Diagnostics.Process]::Start($psi)
$seen=$false
for($i=0;$i -lt 90;$i++){
 Start-Sleep -Seconds 1;$p.Refresh();if($p.HasExited){throw 'VaM exited before runtime confirmation'}
 try{$modules=@($p.Modules|ForEach-Object {$_.FileName})}catch{continue}
 if($modules -contains $runtime.Library -and ($Profile -ne 'SteamVR-OpenVR' -or $modules -contains $api)){$seen=$true;break}
}
if(!$seen){Write-Warning 'Runtime not verified; VaM left running. Close it before switching profiles.';exit 3}
Write-Host "Runtime DLL confirmed. PID=$($p.Id)."
if($session){
 # Tracker inherits only its own session key from this script, not the global runtime.
 $before=$env:VAM_EYEVRS
 try{$env:VAM_EYEVRS=$session;$t=Start-Process -FilePath $tracker -WorkingDirectory $trackerDir -ArgumentList @('serve',$p.Id) -WindowStyle Hidden -PassThru;if($t.WaitForExit(650)){Write-Warning 'Tracker failed: expected fixed VRS fallback. Verify VRS log.'}else{Write-Host 'Eye relay process started; verify EyeVRS activeFrames before claiming live gaze.'}}
 finally{$env:VAM_EYEVRS=$before}
}
if(!$NoFG){
 $loaded=$false;for($i=0;$i -lt 15;$i++){if($p.HasExited){break};try{if(@($p.Modules|ForEach-Object {$_.FileName}) -contains $layerDLL){$loaded=$true;break}}catch{};Start-Sleep -Seconds 1}
 if($loaded){Write-Host 'OFXR layer loaded; generated frame activity still requires actual headset/log verification.'}else{Write-Warning 'OFXR layer not confirmed. Do not claim FG is active.'}
}
