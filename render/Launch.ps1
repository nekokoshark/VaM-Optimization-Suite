param([Parameter(Mandatory=$true)][ValidateSet('VDXR','PSP-SteamVR','PICOXR','SteamVR-OpenVR')][string]$Profile,[string]$VaMRoot,[switch]$NoFG,[switch]$NoVRS,[switch]$Check,[switch]$Calibrate,[switch]$ElevationRetry,[switch]$NativeFG)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Render-Common.ps1')
if(!$VaMRoot){$VaMRoot=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path}
$root=(Resolve-Path -LiteralPath $VaMRoot).Path
Test-TargetGame $root
$m=Get-SuiteManifest $PSScriptRoot
Assert-VaM13 $root $m
$dxgi=Join-Path $root 'dxgi.dll'
$custom=(!$NoVRS -and (Test-ExactFile $dxgi $m.files.customDxgi))
if(!$NoVRS -and !$custom -and !(Test-ExactFile $dxgi $m.files.fixedDxgi)){throw 'Unknown or missing VRS DLL. Re-run the Render installer.'}
if($NoVRS -and (Test-Path -LiteralPath $dxgi)){Write-Warning 'Pre-existing DXGI mod remains installed; no new VRS installed. Its behavior is not controlled by this selection.'}
if($Profile -eq 'SteamVR-OpenVR' -and !$NoFG){throw 'OFXR is OpenXR only. Native OpenVR must use -NoFG.'}
if($NativeFG){
 if(!(Test-ExactFile (Join-Path $root 'VaM.exe') '80929E823D8DB6D09406FE0674730FF86D272B0FDE5AB1BF5C90ED1BD4A31727')){throw 'Native68 requires exact verified VaM 13 executable.'}
 if($Profile -ne 'SteamVR-OpenVR' -or !$NoFG -or $NoVRS -or $Calibrate -or !$custom -or !(Test-ExactFile $dxgi 'CE0ED5DD9DC8563D5C933C2A653D7C40DBB692DABF6EBA96A2EF9B2D250702A5')){throw 'Native68 requires native OpenVR, -NoFG, and exact CE0 auto VRS.'}
 if(!(Test-ExactFile (Join-Path $root 'tools/SteamVRBridge/Native68.dll') 'BF06C66EA55DED5FEB73D0D733D46B1C5F494F766D409FDF8D92DE5B79F9097D')){throw 'Native68 DLL missing or checksum mismatch.'}
}
$api=Join-Path $root 'VaM_Data\Plugins\openvr_api.dll'
if($Profile -ne 'SteamVR-OpenVR' -and !(Test-ExactFile $api $m.files.oldOpenComposite) -and !(Test-ExactFile $api $m.assets.opencomposite.sha256)){throw 'Expected known OpenComposite loader; use Install-Render with explicit OpenComposite replacement.'}
$layerDir=Join-Path $PSScriptRoot 'ofxr'
$layerDLL=Join-Path $layerDir 'XR_APILAYER_XRFrameBridge_diagnostic.dll'
if(!$NoFG -and !(Test-ExactFile $layerDLL $m.files.ofxr)){throw 'OFXR VRS-serialized layer missing or changed.'}
$runtime=Get-RuntimeInfo $Profile
$exe=Join-Path $root 'VaM.exe'
if($Profile -eq 'SteamVR-OpenVR'){$native=Get-NativeGame $root $runtime -Prepare:(!$Check -and !$Calibrate);$exe=$native.Exe;$api=$native.Api;if(!$native.Ready){Write-Host 'Native game copy will be prepared from local files during actual launch.'}}
if($NativeFG){
 $official=Join-Path $runtime.RuntimeRoot 'bin/win64/openvr_api.dll'
 if(!(Test-ValveLoader $official) -or !(Test-ValveLoader $runtime.Library)){throw 'Native68 requires verified local Valve runtime and API.'}
 if($native.Ready -and !(Test-ExactFile $api (Get-FileDigest $official))){throw 'Native68 local OpenVR API differs from active SteamVR runtime.'}
}
$tracker=Join-Path $PSScriptRoot 'eye\tracker.exe'; $trackerDir=Split-Path -Parent $tracker
$trackerReady=(Test-ExactFile $tracker $m.files.tracker) -and (Test-ExactFile (Join-Path $trackerDir 'openvr_api.dll') $m.assets.valve.sha256)
$hasGaze=Test-PicoGaze
$steamRunning=[bool](Get-Process vrserver -ErrorAction SilentlyContinue)
$fit=Join-Path $trackerDir 'fit.bin'
$calibrated=(Test-Path -LiteralPath $fit -PathType Leaf) -and ((Get-Item -LiteralPath $fit).Length -eq 32)
$eye=if($NoVRS){'VRS not selected (existing mods unchanged)'}else{Get-EyeMode $Profile $hasGaze $trackerReady $calibrated $steamRunning $custom}
Write-Host "Profile: $Profile | runtime: $($runtime.Manifest) | active: $($runtime.Active) | OFXR requested: $(!$NoFG) | Native68 requested: $NativeFG"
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
foreach($k in 'VAM_NATIVE_OPENVR_PROFILE','VAM_NATIVE68','VAM_STEAM_INPUT','VAM_STEAM_CLIENT','VAM_STEAM_API','VAM_PICO_INPUT','VAM_EYEVRS','VAM_NATIVE_BRIDGE_NO_FFR','XR_RUNTIME_JSON','XR_ENABLE_API_LAYERS','XR_API_LAYER_PATH','VAM_ENABLE_OFXR','XRFG_LATE60','XRFG_DISABLE_OFXR_BRIDGE','VECTORXR_CONFIG_PATH','VECTORXR_LOG_PATH','VECTORXR_SEEN_APPS_PATH','VR_OVERRIDE'){$e.Remove($k)}
if($runtime.Manifest){$e['XR_RUNTIME_JSON']=$runtime.Manifest}
$e['DISABLE_XR_APILAYER_DIENERTECH_VECTORXR']='1'
if($NoFG){$e['XRFG_DISABLE_OFXR_BRIDGE']='1'}else{
 $e['VAM_ENABLE_OFXR']='1';$e['XR_API_LAYER_PATH']=$layerDir;$e['XR_ENABLE_API_LAYERS']='XR_APILAYER_XRFrameBridge_diagnostic'
}
if($Profile -in 'PSP-SteamVR','SteamVR-OpenVR' -and (Test-Path -LiteralPath (Join-Path $root 'BepInEx\plugins\SteamVaM\SteamVaM.dll'))){
 $e['VAM_STEAM_INPUT']='1';$e['VAM_STEAM_CLIENT']=$runtime.Library;$e['VAM_STEAM_API']=$api
}
if($NativeFG){$e['VAM_NATIVE_OPENVR_PROFILE']='1';$e['VAM_NATIVE68']='1';$e['VAM_STEAM_INPUT']='1';$e['VAM_STEAM_CLIENT']=$runtime.Library;$e['VAM_STEAM_API']=$api}
if($Profile -eq 'PICOXR' -and (Test-Path -LiteralPath (Join-Path $root 'BepInEx\plugins\PicoVaM\PicoVaM.dll'))){$e['VAM_PICO_INPUT']='1'}
$session=$null
if($eye -eq 'EYE_CANDIDATE'){$session='/vam/pico/eye/'+[guid]::NewGuid().ToString('N');$e['VAM_EYEVRS']=$session}
Write-Host "Launching $Profile; $eye; OFXR=$(!$NoFG); Native68=$NativeFG. Check headset and fresh logs."
# Quoting follows Windows argv rules; the UAC restart runs the route script, not the game directly.
function Quote-RouteArgument([string]$value){
 $b=New-Object Text.StringBuilder
 [void]$b.Append('"');$slashes=0
 foreach($c in $value.ToCharArray()){
  if($c -eq '\'){$slashes++;continue}
  if($c -eq '"'){[void]$b.Append(('\'*($slashes*2+1)));[void]$b.Append($c)}
  else{[void]$b.Append(('\'*$slashes));[void]$b.Append($c)}
  $slashes=0
 }
 [void]$b.Append(('\'*($slashes*2)));[void]$b.Append('"');return $b.ToString()
}
function Find-Win32Error([Exception]$problem,[int]$code){
 while($problem){
  if($problem -is [ComponentModel.Win32Exception] -and $problem.NativeErrorCode -eq $code){return $problem}
  $problem=$problem.InnerException
 }
 return $null
}
try{
 $p=[Diagnostics.Process]::Start($psi)
}catch{
 $elevation=Find-Win32Error $_.Exception 740
 if(!$elevation){throw}
 Write-Host '启动失败（Windows 错误 740）：目标游戏要求管理员权限，当前启动器权限不足。' -ForegroundColor Yellow
 Write-Host ("目标程序："+$psi.FileName)
 Write-Host ("原始错误（Win32 740）："+$elevation.Message)
 $identity=[Security.Principal.WindowsIdentity]::GetCurrent()
 try{$principal=New-Object Security.Principal.WindowsPrincipal($identity);$alreadyAdmin=$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)}finally{$identity.Dispose()}
 if($ElevationRetry -or $alreadyAdmin){
  Write-Host '已尝试管理员权限或处于提升状态，不再重复请求。请检查游戏、SteamVR 和串流软件的权限是否一致。建议取消游戏 EXE 不必要的管理员兼容性选项，统一以普通权限运行。' -ForegroundColor Yellow
  exit 740
 }
 Write-Host '正在通过 Windows 正常管理员确认窗口重新启动本路线；如不同意，请选择“否”。' -ForegroundColor Yellow
 Write-Host '如果游戏提升后无法连接 SteamVR/串流软件，请退出它们，优先让所有软件统一使用普通权限。'
 $routeArgs=@('-NoProfile','-ExecutionPolicy','RemoteSigned','-File',$PSCommandPath,'-Profile',$Profile,'-VaMRoot',$root,'-ElevationRetry')
 if($NativeFG){$routeArgs+='-NativeFG'};if($NoFG){$routeArgs+='-NoFG'};if($NoVRS){$routeArgs+='-NoVRS'}
 if($Check){$routeArgs+='-Check'};if($Calibrate){$routeArgs+='-Calibrate'}
 $commandLine=($routeArgs|ForEach-Object {Quote-RouteArgument $_}) -join ' '
 try{
  $shell=Join-Path ([Environment]::GetFolderPath('System')) 'WindowsPowerShell\v1.0\powershell.exe'
  $retry=Start-Process -FilePath $shell -ArgumentList $commandLine -Verb RunAs -Wait -PassThru
  if(!$retry){throw 'Elevated route process was not returned.'}
  exit $retry.ExitCode
 }catch{
  if(Find-Win32Error $_.Exception 1223){
   Write-Host '你已取消 Windows 管理员确认，本次没有启动游戏。可调整为统一普通权限后重试。' -ForegroundColor Yellow
   exit 1223
  }
  Write-Host ('无法完成管理员权限重新启动：'+$_.Exception.Message) -ForegroundColor Yellow
  Write-Host '请检查 SteamVR、串流软件、游戏和启动器的权限是否一致，再重新尝试。'
  exit 740
 }
}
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
