param([string]$VaMRoot,[string]$CacheRoot=(Join-Path $env:LOCALAPPDATA 'VaM-Optimization-Suite\render-cache'),[switch]$Check,[switch]$FixedOnly,[switch]$ReplaceExisting,[switch]$BuildInputBridges,[ValidateSet('All','VDXR','PSP-SteamVR','PICOXR','SteamVR-OpenVR')][string]$OnlyProfile='All',[switch]$NoVRS,[switch]$NoFG,[switch]$RequireExplicitReplace,[switch]$PlanOnly,[switch]$AddCompatibleRoute,[switch]$NativeFG)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Render-Common.ps1')
if(!$VaMRoot){$VaMRoot=Read-Host 'Enter full VaM root folder (contains VaM.exe)'}
$root=(Resolve-Path -LiteralPath $VaMRoot).Path
Test-TargetGame $root
$m=Get-SuiteManifest $PSScriptRoot
Assert-VaM13 $root $m
if($OnlyProfile -eq 'SteamVR-OpenVR' -and !$NoFG){throw 'OFXR requires OpenXR. Native OpenVR must use -NoFG.'}
if($NativeFG){
 if($OnlyProfile -ne 'SteamVR-OpenVR' -or !$NoFG -or $FixedOnly -or $NoVRS -or $m.files.customDxgi -ne 'CE0ED5DD9DC8563D5C933C2A653D7C40DBB692DABF6EBA96A2EF9B2D250702A5'){throw 'Native68 requires VaM 13 SteamVR-OpenVR, -NoFG, and auto VRS CE0.'}
 if(!(Test-ExactFile (Join-Path $root 'VaM.exe') '80929E823D8DB6D09406FE0674730FF86D272B0FDE5AB1BF5C90ED1BD4A31727')){throw 'Native68 requires exact verified VaM 13 executable.'}
 $existingDxgi=Join-Path $root 'dxgi.dll'
 if((Test-Path -LiteralPath $existingDxgi) -and !(Test-ExactFile $existingDxgi 'CE0ED5DD9DC8563D5C933C2A653D7C40DBB692DABF6EBA96A2EF9B2D250702A5')){throw 'RENDER_APPEND_CONFLICT: Native68 cannot replace an unknown or fixed DXGI proxy.'}
 $nativeZip=Join-Path $PSScriptRoot 'native68/Native68-Minimum13Append.zip'
 if(!(Test-ExactFile $nativeZip '85CAB25D46E86A9382043E1D209CF1F9E5237F86AEB9EF305850A9118FD0E4A4')){throw 'Native68 archive missing or checksum mismatch.'}
}
if($Check){
 if($NativeFG){Write-Host "Native68 archive verified; CE0 auto VRS required."}
 Write-Host "VaM root: $root"
 foreach($profile in 'VDXR','PSP-SteamVR','PICOXR'){try{Get-RuntimeInfo $profile|Format-List}catch{Write-Warning "$profile : $_"}}
 Write-Host ('Fresh PICO gaze pair in logs: '+(Test-PicoGaze))
 Write-Host 'Read-only check. No dependencies installed and no game started.';exit 0
}
if(Test-TargetRunning $root){throw 'Exit VaM in this installation before applying files.'}
$toolRel='tools\VaMSuiteRender'
$tool=Join-Path $root $toolRel
$journal=Get-SafeTarget $root "$toolRel\transaction.json"
$existing=$null;$allowedLoaderReplacement=$null;$legacyProfile=$null
$oldFiles=New-Object 'System.Collections.Generic.List[object]'
$effective=New-Object 'System.Collections.Generic.List[object]'
$ownedPaths=@{};$effectivePaths=@{}
$oldProfiles=@();$vrsMode=if($NoVRS){'none'}elseif($FixedOnly){'fixed'}else{'auto'}
$gameVersion='1.22.0.13'
function Add-Effective([string]$relative,[string]$hash){
 $key=Get-SafeTarget $root $relative
 if($hash -notmatch '^[a-fA-F0-9]{64}$'){throw "RENDER_APPEND_CONFLICT: invalid effective hash $relative"}
 if($effectivePaths.ContainsKey($key)){
  if($effectivePaths[$key].sha256 -ne $hash){throw "RENDER_APPEND_CONFLICT: shared file differs: $relative"}
  return
 }
 $e=[pscustomobject]@{path=$relative;sha256=$hash};$effective.Add($e);$effectivePaths[$key]=$e
}
function Ensure-OldEffective([string]$relative,[string]$hash){
 $dst=Get-SafeTarget $root $relative
 if(!(Test-ExactFile $dst $hash)){throw "RENDER_APPEND_CONFLICT: existing route file differs or is missing: $relative"}
 Add-Effective $relative $hash
}
function KnownProfile([string]$name){return $name -in 'VDXR','PSP-SteamVR','PICOXR','SteamVR-OpenVR'}
if(Test-Path -LiteralPath $journal){
 if(!$AddCompatibleRoute){throw 'An existing Suite Render transaction exists. Restore it before reinstalling.'}
 $existing=Get-Content -LiteralPath $journal -Raw|ConvertFrom-Json
 if($existing.PSObject.Properties["profile"]){$legacyProfile=$existing.profile}
 if($existing.schema -notin 1,2 -or ($existing.PSObject.Properties['gameVersion'] -and $existing.gameVersion -ne $gameVersion) -or ($gameVersion -eq '1.22.0.3' -and $existing.gameVersion -ne $gameVersion) -or ($existing.schema -eq 2 -and ($existing.gameVersion -ne $gameVersion -or $existing.status -ne 'installed'))){throw 'RENDER_APPEND_CONFLICT: wrong version or incomplete transaction; restore first.'}
 if(!$existing.backup -or ![IO.Path]::IsPathRooted([string]$existing.backup)){throw 'RENDER_APPEND_CONFLICT: invalid existing backup directory.'}
 $backup=[IO.Path]::GetFullPath($existing.backup)
 if((Split-Path -Parent $backup) -ne $tool -or (Split-Path -Leaf $backup) -notmatch '^backup-[a-fA-F0-9]{32}$' -or !(Test-Path -LiteralPath (Get-SafeTarget $root "$toolRel\$(Split-Path -Leaf $backup)") -PathType Container)){throw 'RENDER_APPEND_CONFLICT: invalid existing backup directory.'}
 $backupPaths=@{}
 foreach($row in @($existing.files)){
  if(!$row -or $row.after -notmatch '^[a-fA-F0-9]{64}$' -or ($null -ne $row.before -and $row.before -notmatch '^[a-fA-F0-9]{64}$')){throw 'RENDER_APPEND_CONFLICT: invalid existing transaction row.'}
  $dst=Get-SafeTarget $root $row.path
  if($ownedPaths.ContainsKey($dst) -or !(Test-ExactFile $dst $row.after)){throw "RENDER_APPEND_CONFLICT: existing tracked file changed/missing: $($row.path)"}
  if($null -ne $row.before){
   if(!$row.backup -or ![IO.Path]::IsPathRooted([string]$row.backup)){throw "RENDER_APPEND_CONFLICT: missing original backup $($row.path)"}
   $copy=[IO.Path]::GetFullPath($row.backup)
   if((Split-Path -Parent $copy) -ne $backup -or $backupPaths.ContainsKey($copy) -or !(Test-ExactFile (Get-SafeTarget $root "$toolRel\$(Split-Path -Leaf $backup)\$(Split-Path -Leaf $copy)") $row.before)){throw "RENDER_APPEND_CONFLICT: existing backup invalid: $($row.path)"}
   $backupPaths[$copy]=$true
  }elseif($null -ne $row.backup){throw "RENDER_APPEND_CONFLICT: invalid backup row $($row.path)"}
  $ownedPaths[$dst]=$row;$oldFiles.Add($row);Add-Effective $row.path $row.after
 }
 if($existing.schema -eq 2){
  if($existing.vrsMode -ne $vrsMode){throw "RENDER_APPEND_CONFLICT: existing VRS mode $($existing.vrsMode) differs from requested $vrsMode"}
  if(!@($existing.profiles).Count -or !@($existing.effective).Count){throw 'RENDER_APPEND_CONFLICT: incomplete route metadata.'}
  foreach($r in @($existing.profiles)){if(!(KnownProfile $r) -or $r -in $oldProfiles){throw 'RENDER_APPEND_CONFLICT: invalid existing profile list.'};$oldProfiles+=@($r)}
  $seen=@{}
  foreach($row in @($existing.effective)){
   $key=Get-SafeTarget $root $row.path
   if($seen.ContainsKey($key)){throw 'RENDER_APPEND_CONFLICT: duplicate effective path.'}
   $seen[$key]=$true;Ensure-OldEffective $row.path $row.sha256
  }
  foreach($key in $ownedPaths.Keys){if(!$seen.ContainsKey($key)){throw 'RENDER_APPEND_CONFLICT: owned path absent from effective list.'}}
 }else{
  if($legacyProfile -eq 'All'){$oldProfiles=@('VDXR','PSP-SteamVR','PICOXR')}
  elseif(KnownProfile $legacyProfile){$oldProfiles=@($legacyProfile)}
  elseif($existing.PSObject.Properties['profile']){throw 'RENDER_APPEND_CONFLICT: unknown legacy profile.'}
  else{
   foreach($row in @($existing.files)){
    if($row.path -match '^VaM Suite \((VDXR|PSP-SteamVR|PICOXR|SteamVR-OpenVR) - (?:Base|VRS|OFXR|VRS \+ OFXR)\)\.bat$' -and $Matches[1] -notin $oldProfiles){$oldProfiles+=@($Matches[1])}
   }
   if(!$oldProfiles.Count){throw 'RENDER_APPEND_CONFLICT: cannot identify legacy route from transaction.'}
  }
 }
}
# Native-first -> OpenXR may replace only an untracked known Valve root loader,
# and only when an already verified independent native copy survives the change.
if($existing -and $OnlyProfile -ne 'SteamVR-OpenVR' -and $oldProfiles -contains 'SteamVR-OpenVR' -and @($oldProfiles|Where-Object {$_ -ne 'SteamVR-OpenVR'}).Count -eq 0){
 $loaderRel='VaM_Data\Plugins\openvr_api.dll';$loader=Get-SafeTarget $root $loaderRel
 if(!(Test-ExactFile $loader $m.files.oldOpenComposite) -and !(Test-ExactFile $loader $m.assets.opencomposite.sha256)){
  if($effectivePaths.ContainsKey($loader) -or !(Test-ValveLoader $loader)){throw "RENDER_APPEND_CONFLICT: existing native loader is tracked or unrecognized: $loaderRel"}
  if(!$ReplaceExisting){throw "RENDER_APPEND_CONFLICT: explicit ReplaceExisting required for $loaderRel"}
  $nativeExe=Get-SafeTarget $root 'VaMSteamVR.exe';$nativeData=Get-SafeTarget $root 'VaMSteamVR_Data'
  if(!(Test-Path -LiteralPath $nativeExe) -and !(Test-Path -LiteralPath $nativeData)){
   try{$runtime=Get-RuntimeInfo 'SteamVR-OpenVR'}catch{throw ("RENDER_APPEND_CONFLICT: verified SteamVR native runtime unavailable: "+$_.Exception.Message)}
   $steamLoader=Join-Path $runtime.RuntimeRoot 'bin\win64\openvr_api.dll'
   if(!(Test-ValveLoader $steamLoader)){throw 'RENDER_APPEND_CONFLICT: official Valve loader unavailable for independent native copy.'}
   foreach($n in 'Assembly-CSharp.dll','SteamVR.dll','SteamVR_Actions.dll'){if(!(Test-Path -LiteralPath (Get-SafeTarget $root "VaM_Data\Managed\$n") -PathType Leaf)){throw "RENDER_APPEND_CONFLICT: native copy source missing: VaM_Data\Managed\$n"}}
   if(!(Test-Path -LiteralPath (Get-SafeTarget $root 'VaM_Data\StreamingAssets') -PathType Container)){throw 'RENDER_APPEND_CONFLICT: native copy source StreamingAssets missing.'}
   $dirs=New-Object 'System.Collections.Generic.Queue[string]'
   $source=Get-SafeTarget $root 'VaM_Data';$dirs.Enqueue($source)
   while($dirs.Count -gt 0){
    $dir=$dirs.Dequeue()
    foreach($i in Get-ChildItem -LiteralPath $dir -Force){
     if($i.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "RENDER_APPEND_CONFLICT: native copy source is reparse point: $($i.FullName)"}
     if($i.PSIsContainer -and !($dir -eq $source -and $i.Name -in 'StreamingAssets','PluginCache')){$dirs.Enqueue($i.FullName)}
    }
   }
   Write-Output 'RENDER_APPEND_NATIVE_COPY_ON_LAUNCH: next native launch will prepare the verified independent SteamVR copy.'
  }else{
   $nativeApi=Get-SafeTarget $root 'VaMSteamVR_Data\Plugins\openvr_api.dll'
   if(!(Test-ExactFile $nativeExe (Get-FileDigest (Join-Path $root 'VaM.exe'))) -or !(Test-ValveLoader $nativeApi)){throw "RENDER_APPEND_CONFLICT: independent native copy incomplete/outdated; cannot replace $loaderRel"}
   foreach($n in 'Assembly-CSharp.dll','SteamVR.dll','SteamVR_Actions.dll'){
    $orig=Get-SafeTarget $root "VaM_Data\Managed\$n";$copy=Get-SafeTarget $root "VaMSteamVR_Data\Managed\$n"
    if(!(Test-Path -LiteralPath $orig -PathType Leaf) -or !(Test-ExactFile $copy (Get-FileDigest $orig))){throw "RENDER_APPEND_CONFLICT: independent native copy outdated: VaMSteamVR_Data\Managed\$n"}
   }
   $link=Get-Item -LiteralPath (Join-Path $root 'VaMSteamVR_Data\StreamingAssets') -Force -ErrorAction SilentlyContinue
   if(!$link -or $link.LinkType -ne 'Junction' -or [IO.Path]::GetFullPath(@($link.Target)[0]) -ne [IO.Path]::GetFullPath((Join-Path $root 'VaM_Data\StreamingAssets'))){throw 'RENDER_APPEND_CONFLICT: independent native copy StreamingAssets junction is missing or incorrect.'}
  }
  $allowedLoaderReplacement=$loaderRel
 }
}
$assetKind=if($FixedOnly){'fixed'}else{'custom'}
if(!$NoVRS){$vrzip=Get-Asset $m.assets.$assetKind $CacheRoot}
if(!$NoFG){$ofzip=Get-Asset $m.assets.ofxr $CacheRoot}
New-Item -ItemType Directory -Path $CacheRoot -Force|Out-Null
$stage=Join-Path $CacheRoot ('stage-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
$vr=Join-Path $stage 'vrs';$of=Join-Path $stage 'ofxr'
if(!$NoVRS){Expand-Archive -LiteralPath $vrzip -DestinationPath $vr;$wantDxgi=if($FixedOnly){$m.files.fixedDxgi}else{$m.files.customDxgi};if(!(Test-ExactFile (Join-Path $vr 'dxgi.dll') $wantDxgi)){throw 'VRS inner DLL hash mismatch'}}
if(!$NoFG){Expand-Archive -LiteralPath $ofzip -DestinationPath $of;if(!(Test-ExactFile (Join-Path $of 'XR_APILAYER_XRFrameBridge_diagnostic.dll') $m.files.ofxr)){throw 'OFXR inner DLL hash mismatch'}}
$plan=New-Object 'System.Collections.Generic.List[object]'
function Add-Plan([string]$From,[string]$To){if(!(Test-Path -LiteralPath $From -PathType Leaf)){throw "Missing staged file $From"};$plan.Add([pscustomobject]@{from=$From;to=$To;sha256=(Get-FileDigest $From)})}
if(!$NoVRS){
Add-Plan (Join-Path $vr 'dxgi.dll') 'dxgi.dll'
if($FixedOnly){
 # Preserve the upstream compatibility fields; enable fixed VRS and disable upscaling/hidden mask without assuming another runtime's optics.
 $raw=Get-Content -LiteralPath (Join-Path $vr 'vrperfkit_RSF.yml') -Raw
 $sect=''
 $rows=foreach($line in ($raw -split '\r?\n')){
  if($line -match '^([A-Za-z]+):\s*$'){$sect=$Matches[1]}
  if($sect -in 'upscaling','hiddenMask','hotkeys' -and $line -match '^\s+enabled:'){'  enabled: false'}
  elseif($sect -eq 'fixedFoveated' -and $line -match '^\s+innerRadius:'){'  innerRadius: 0.55'}
  elseif($sect -eq 'fixedFoveated' -and $line -match '^\s+midRadius:'){'  midRadius: 0.65'}
  elseif($sect -eq 'fixedFoveated' -and $line -match '^\s+outerRadius:'){'  outerRadius: 0.80'}
  else{$line}
 }
 $raw=$rows -join [Environment]::NewLine
 $fixedCfg=Join-Path $stage 'fixed.yml';$raw|Set-Content -LiteralPath $fixedCfg -Encoding Ascii
 Add-Plan $fixedCfg 'vrperfkit_RSF.yml'
}else{
 if(!(Test-ExactFile (Join-Path $vr 'vrperfkit_RSF.yml') $m.files.customConfig) -or !(Test-ExactFile (Join-Path $vr 'tracker.exe') $m.files.tracker)){throw 'Custom VRS payload hash mismatch'}
 Add-Plan (Join-Path $vr 'vrperfkit_RSF.yml') 'vrperfkit_RSF.yml'
 Add-Plan (Join-Path $vr 'tracker.exe') "$toolRel\eye\tracker.exe"
 Add-Plan (Get-Asset $m.assets.valve $CacheRoot) "$toolRel\eye\openvr_api.dll"
}
}
if($NativeFG){
 $nativeStage=Join-Path $stage 'native68'
 Expand-Archive -LiteralPath $nativeZip -DestinationPath $nativeStage
 $nativeDll=Join-Path $nativeStage 'tools/SteamVRBridge/Native68.dll'
 if(!(Test-ExactFile $nativeDll 'BF06C66EA55DED5FEB73D0D733D46B1C5F494F766D409FDF8D92DE5B79F9097D')){throw 'Native68 inner DLL hash mismatch'}
 Add-Plan $nativeDll 'tools\SteamVRBridge\Native68.dll'
 # Keep the exact complete source/NOTICE/license archive, with original paths intact.
 Add-Plan $nativeZip "$toolRel\native68\Native68-Minimum13Append.zip"
}
if(!$NoFG){
Add-Plan (Join-Path $of 'XR_APILAYER_XRFrameBridge_diagnostic.dll') "$toolRel\ofxr\XR_APILAYER_XRFrameBridge_diagnostic.dll"
# Relative local layer manifest, no registry writes.
$manifest=Join-Path $stage 'OFXR_V068.json'
@{file_format_version='1.0.0';api_layer=@{name='XR_APILAYER_XRFrameBridge_diagnostic';library_path='.\XR_APILAYER_XRFrameBridge_diagnostic.dll';api_version='1.0';implementation_version='68';description='VaM OFXR VRS serialized compatibility preview';disable_environment='XRFG_DISABLE_OFXR_BRIDGE';enable_environment='VAM_ENABLE_OFXR'}}|ConvertTo-Json -Depth 5|Set-Content -LiteralPath $manifest -Encoding Ascii
Add-Plan $manifest "$toolRel\ofxr\OFXR_V068.json"
$conf=Join-Path $stage 'ofxr_bridge.ini'
@('[ofxr]','backend=nvidia','frame_generation_ratio=2','nvidia_preset=medium','nvidia_input_scale=50','nvidia_bidirectional=0','','[diagnostics]','logging_enabled=1','max_file_mb=32','flush_each_event=0','','[overlay]','position=upper_right')|Set-Content -LiteralPath $conf -Encoding Ascii
Add-Plan $conf "$toolRel\ofxr\ofxr_bridge.ini"
}
$launchName='Launch.ps1'
$currentLaunch=Join-Path $PSScriptRoot 'Launch.ps1'
$previousLaunchHashes=@('2F425DB2A81E8AB7F3B4CD6DAAEB24820C9988C0AB66C6CE6211E5C1842C294C','F1C0923D97BE302A5E37D75CD0FCA4E9E70E753B4B3E71FB59BBA43BC9078BFE','0B076C589DF8F7EA64436A8AA0C9CC983DC73A574EC47947C6E1B664BAB170A0')
$previousLaunchPath=Get-SafeTarget $root "$toolRel\Launch.ps1"
if($existing -and !(Test-ExactFile $previousLaunchPath (Get-FileDigest $currentLaunch))){
 # One explicit known v0.5.2 launcher is intentionally retained, byte-for-byte.
 # Additional routes get a distinct launcher; neither its old BAT nor its ledger row is rewritten.
 if(!$effectivePaths.ContainsKey($previousLaunchPath) -or $effectivePaths[$previousLaunchPath].sha256 -notin $previousLaunchHashes -or !(Test-ExactFile $previousLaunchPath $effectivePaths[$previousLaunchPath].sha256)){
  throw 'RENDER_APPEND_CONFLICT: unknown existing shared Launch.ps1'
 }
 $launchName='Launch-v053.ps1'
}
foreach($name in 'Render-Common.ps1','Restore-Render.ps1','dependencies.json'){Add-Plan (Join-Path $PSScriptRoot $name) "$toolRel\$name"}
Add-Plan $currentLaunch "$toolRel\$launchName"
$api=Join-Path $root 'VaM_Data\Plugins\openvr_api.dll'
if($OnlyProfile -ne 'SteamVR-OpenVR' -and !(Test-ExactFile $api $m.files.oldOpenComposite) -and !(Test-ExactFile $api $m.assets.opencomposite.sha256)){
 Add-Plan (Get-Asset $m.assets.opencomposite $CacheRoot) 'VaM_Data\Plugins\openvr_api.dll'
}
# Build user-owned input bridges against the target's installed VaM/BepInEx, only if requested or missing and compatible.
$core=Join-Path $root 'BepInEx\core';$managed=Join-Path $root 'VaM_Data\Managed'
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if((Test-Path -LiteralPath (Join-Path $core 'BepInEx.dll')) -and (Test-Path -LiteralPath $csc)){
 foreach($kind in 'SteamVaM','PicoVaM'){
  $relative="BepInEx\plugins\$kind\$kind.dll";$target=Join-Path $root $relative
  if(Test-Path -LiteralPath $target){continue}
  $src=Join-Path $PSScriptRoot "bridge-source\$kind";$out=Join-Path $stage "$kind.dll"
  $refs=@('mscorlib','System','System.Core','UnityEngine','UnityEngine.CoreModule','Assembly-CSharp','SteamVR','SteamVR_Actions','UnityEngine.UIModule','UnityEngine.UI'|ForEach-Object {"/r:$managed\$_.dll"})
  $refs+=@("/r:$core\BepInEx.dll","/r:$core\0Harmony.dll")
  & $csc /nologo /noconfig /nostdlib+ /utf8output @refs /target:library "/out:$out" (Join-Path $src 'Bridge.cs') (Join-Path $src 'Input.cs') (Join-Path $src 'Signals.cs')
  if($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath $out)){Add-Plan $out $relative}else{Write-Warning "$kind failed to build; rendering installed without this optional input bridge."}
 }
}else{Write-Warning 'BepInEx/core or compiler missing. Input bridges not built. Install core suite separately for input compatibility.'}
function Launcher([string]$profile,[bool]$fg,[bool]$withoutVrs,[string]$entry){
 $tag=if($withoutVrs){if($fg){'OFXR'}else{'Base'}}elseif($fg){'VRS + OFXR'}else{'VRS'}
 $flag=$(if($fg){''}else{' -NoFG'}) + $(if($withoutVrs){' -NoVRS'}else{''})
 $name="VaM Suite ($profile - $tag).bat"
 $bat=Join-Path $stage ($([guid]::NewGuid().ToString('N'))+'.bat')
 @('@echo off','setlocal',('powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0tools\VaMSuiteRender\'+$entry+'" -Profile '+$profile+$flag+' %*'),'set "rc=%errorlevel%"','if not "%rc%"=="0" pause','exit /b %rc%')|Set-Content -LiteralPath $bat -Encoding Ascii
 return [pscustomobject]@{name=$name;file=$bat;hash=(Get-FileDigest $bat)}
}
$profiles=if($OnlyProfile -eq 'All'){@('VDXR','PSP-SteamVR','PICOXR')}else{@($OnlyProfile)}
$fgOptions=if($NoFG){@($false)}else{@($false,$true)}
function ExistingLauncher([string]$profile,[bool]$fg,[bool]$withoutVrs){
 foreach($entry in @('Launch.ps1',$launchName)|Select-Object -Unique){
  $test=Launcher $profile $fg $withoutVrs $entry
  if(Test-ExactFile (Get-SafeTarget $root $test.name) $test.hash){return $test}
 }
 return $null
}
foreach($profile in $profiles){foreach($fg in $fgOptions){
 $launch=Launcher $profile $fg ([bool]$NoVRS) $launchName
 if($existing -and $profile -in $oldProfiles){
  $priorLaunch=ExistingLauncher $profile $fg ([bool]$NoVRS)
  if($priorLaunch){$launch=$priorLaunch}
 }
 Add-Plan $launch.file $launch.name
}}
if($NativeFG){
 $bat=Join-Path $stage 'native68.bat'
 @('@echo off','setlocal',('powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0tools\VaMSuiteRender\'+$launchName+'" -Profile SteamVR-OpenVR -NoFG -NativeFG %*'),'set "rc=%errorlevel%"','if not "%rc%"=="0" pause','exit /b %rc%')|Set-Content -LiteralPath $bat -Encoding Ascii
 Add-Plan $bat 'VaM Suite (SteamVR-OpenVR - VRS + Native68).bat'
}
if(!$NoVRS -and !$FixedOnly -and ($OnlyProfile -in 'All','PSP-SteamVR','SteamVR-OpenVR')){
$cb=Join-Path $stage 'Calibrate-Suite-EyeVRS.bat'
$calProfile=if($OnlyProfile -eq 'SteamVR-OpenVR'){'SteamVR-OpenVR'}else{'PSP-SteamVR'}
@('@echo off','setlocal',('powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0tools\VaMSuiteRender\'+$launchName+'" -Profile '+$calProfile+' -NoFG -Calibrate'),'pause')|Set-Content -LiteralPath $cb -Encoding Ascii
$generic=Get-SafeTarget $root 'Calibrate-Suite-EyeVRS.bat'
if($existing -and (Test-Path -LiteralPath $generic) -and !(Test-ExactFile $generic (Get-FileDigest $cb))){
 Add-Plan $cb "Calibrate-Suite-EyeVRS ($calProfile).bat"
}else{Add-Plan $cb 'Calibrate-Suite-EyeVRS.bat'}
}
if($existing){
 # Every existing base launcher must have the exact old content and VRS choice.
 $hadFG=$false
 foreach($profile in $oldProfiles){
  $base=ExistingLauncher $profile $false ([bool]$NoVRS);$opposite=ExistingLauncher $profile $false (!$NoVRS)
  if($opposite){throw 'RENDER_APPEND_CONFLICT: mixed or different legacy VRS launcher modes.'}
  if(!$base){throw "RENDER_APPEND_CONFLICT: existing base launcher differs or is missing: $profile"}
  Ensure-OldEffective $base.name $base.hash
  if($profile -ne 'SteamVR-OpenVR'){
   $candidate=Launcher $profile $true ([bool]$NoVRS) $launchName
   $fgTarget=Get-SafeTarget $root $candidate.name
   if(Test-Path -LiteralPath $fgTarget){
    $fg=ExistingLauncher $profile $true ([bool]$NoVRS)
    if(!$fg){throw "RENDER_APPEND_CONFLICT: existing FG launcher differs: $($candidate.name)"}
    Ensure-OldEffective $fg.name $fg.hash;$hadFG=$true
   }
  }
 }
 if($existing.schema -eq 1){
  # Legacy transactions skipped already-identical files, so prove common files too.
  foreach($e in $plan){
   if($e.to -in 'dxgi.dll','vrperfkit_RSF.yml',"$toolRel\eye\tracker.exe","$toolRel\eye\openvr_api.dll","$toolRel\Render-Common.ps1","$toolRel\Launch.ps1","$toolRel\Restore-Render.ps1","$toolRel\dependencies.json"){
    Ensure-OldEffective $e.to $e.sha256
   }
  }
  if($hadFG){
   foreach($name in 'XR_APILAYER_XRFrameBridge_diagnostic.dll','OFXR_V068.json','ofxr_bridge.ini'){
    $r="$toolRel\ofxr\$name";$key=Get-SafeTarget $root $r
    if(!$effectivePaths.ContainsKey($key)){throw "RENDER_APPEND_CONFLICT: untracked legacy OFXR dependency $r"}
   }
  }
 }
 # OpenXR launchers use this shared root loader. Verify known existing file even if originally untracked.
 if(@($oldProfiles|Where-Object {$_ -ne 'SteamVR-OpenVR'}).Count -gt 0){
  $loaderPath='VaM_Data\Plugins\openvr_api.dll';$loader=Get-SafeTarget $root $loaderPath
  if(!(Test-ExactFile $loader $m.files.oldOpenComposite) -and !(Test-ExactFile $loader $m.assets.opencomposite.sha256)){throw 'RENDER_APPEND_CONFLICT: previously installed OpenXR loader changed.'}
  Add-Effective $loaderPath (Get-FileDigest $loader)
 }
 foreach($e in $plan){
  $key=Get-SafeTarget $root $e.to
  if($effectivePaths.ContainsKey($key) -and $effectivePaths[$key].sha256 -ne $e.sha256){throw "RENDER_APPEND_CONFLICT: shared file differs: $($e.to)"}
 }
}
# Plan all collisions before writing a single target file.
$conflicts=@(foreach($e in $plan){$p=Get-SafeTarget $root $e.to;if(Test-Path -LiteralPath $p -PathType Container){throw "Target is a directory: $p"};if((Test-Path -LiteralPath $p) -and !(Test-ExactFile $p $e.sha256)){$e.to}})
if($existing){
 $blocked=@($conflicts|Where-Object {$_ -ne $allowedLoaderReplacement -or !$ReplaceExisting})
 if($blocked.Count -gt 0){throw ("RENDER_APPEND_CONFLICT: untracked target differs; existing routes preserved. Conflicts: "+($blocked -join '; '))}
}
if($conflicts.Count -gt 0 -and !$ReplaceExisting){
 Write-Host 'These existing files differ and will be backed up if approved:'
 $conflicts|ForEach-Object {Write-Host "  $_"}
 if($existing){throw ('RENDER_APPEND_CONFLICT: existing untracked target differs; explicit ReplaceExisting required. Conflicts: '+($conflicts -join '; '))}
 if($RequireExplicitReplace -or $PlanOnly){
  throw ("RENDER_CONFLICT: no rendering target files changed. Review the listed files. Enable the installer backup-and-replace option and retry only if approved. Conflicts: "+($conflicts -join '; '))
 }
 if((Read-Host 'Replace only these listed files with verified Suite files? [y/N]') -notmatch '^[yY]$'){throw 'No target files changed.'}
}
if($PlanOnly){Write-Output 'RENDER_PLAN_PASS: no game files changed.';exit 0}
# Back up every new changed target before committing the merged write-ahead ledger.
$changes=New-Object 'System.Collections.Generic.List[object]'
$ledger=New-Object 'System.Collections.Generic.List[object]'
foreach($row in $oldFiles){$ledger.Add($row)}
$combinedProfiles=@($oldProfiles)
foreach($profile in $profiles){if($profile -notin $combinedProfiles){$combinedProfiles+=@($profile)}}
$oldEffectiveCount=$effective.Count
foreach($e in $plan){
 $dst=Get-SafeTarget $root $e.to
 Add-Effective $e.to $e.sha256
 if(Test-ExactFile $dst $e.sha256){continue}
 $prior=if(Test-Path -LiteralPath $dst -PathType Leaf){Get-FileDigest $dst}else{$null}
 $changes.Add([pscustomobject]@{entry=$e;dst=$dst;prior=$prior})
}
if(@($combinedProfiles|Where-Object {$_ -ne 'SteamVR-OpenVR'}).Count -gt 0){
 $loaderPath='VaM_Data\Plugins\openvr_api.dll';$loader=Get-SafeTarget $root $loaderPath
 if(!$effectivePaths.ContainsKey($loader)){Add-Effective $loaderPath (Get-FileDigest $loader)}
}
if($existing -and $existing.schema -eq 2 -and !$changes.Count -and $combinedProfiles.Count -eq $oldProfiles.Count -and $effective.Count -eq $oldEffectiveCount){
 Write-Output 'RENDER_APPEND_NOOP: selected route already installed; journal retained.';exit 0
}
if(!(Test-Path -LiteralPath $tool -PathType Container)){New-Item -ItemType Directory -Path $tool -Force|Out-Null}
if(!$existing){$backup=Join-Path $tool ('backup-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Path $backup|Out-Null}
$priorJournalHash=if($existing){Get-FileDigest $journal}else{$null}
$status=if($existing){'appending'}else{'installing'}
$firstProfile=if($existing -and $legacyProfile){$legacyProfile}else{$OnlyProfile}
function Save-Journal {
 $tmp=Get-SafeTarget $root "$toolRel\transaction-$([guid]::NewGuid().ToString('N')).tmp"
 @{schema=2;gameVersion=$gameVersion;profile=$firstProfile;profiles=@($combinedProfiles);vrsMode=$vrsMode;status=$status;backup=$backup;files=@($ledger.ToArray());effective=@($effective.ToArray())}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $tmp -Encoding UTF8
 if(Test-Path -LiteralPath $journal){$previous=Get-SafeTarget $root "$toolRel\journal-prior-$([guid]::NewGuid().ToString('N')).json";[IO.File]::Replace($tmp,$journal,$previous)}else{[IO.File]::Move($tmp,$journal)}
}
try{
 foreach($change in $changes){
  $e=$change.entry;$dst=Get-SafeTarget $root $e.to
  $now=if(Test-Path -LiteralPath $dst -PathType Leaf){Get-FileDigest $dst}else{$null}
  if($now -ne $change.prior){throw "RENDER_APPEND_CONFLICT: target changed during plan: $($e.to)"}
  $copy=$null
  if($null -ne $change.prior){
   $copy=Get-SafeTarget $root "$toolRel\$(Split-Path -Leaf $backup)\$([guid]::NewGuid().ToString('N')).bak"
   [IO.File]::Copy($dst,$copy,$false)
   if(!(Test-ExactFile $copy $change.prior)){throw 'Backup hash mismatch'}
  }
  $ledger.Add([pscustomobject]@{path=$e.to;before=$change.prior;backup=$copy;after=$e.sha256})
 }
 if($existing -and !(Test-ExactFile $journal $priorJournalHash)){throw 'RENDER_APPEND_CONFLICT: journal changed during plan.'}
 Save-Journal
 foreach($change in $changes){
  $e=$change.entry;$dst=Get-SafeTarget $root $e.to
  $now=if(Test-Path -LiteralPath $dst -PathType Leaf){Get-FileDigest $dst}else{$null}
  if($now -ne $change.prior){throw "RENDER_APPEND_CONFLICT: target changed before write: $($e.to)"}
  $parent=Split-Path -Parent $dst;if(!(Test-Path -LiteralPath $parent)){New-Item -ItemType Directory -Path $parent -Force|Out-Null}
  Copy-Item -LiteralPath $e.from -Destination $dst -Force
  if(!(Test-ExactFile $dst $e.sha256)){throw "Install verification failed: $($e.to)"}
 }
 foreach($e in $effective){if(!(Test-ExactFile (Get-SafeTarget $root $e.path) $e.sha256)){throw "RENDER_APPEND_CONFLICT: effective route verification failed: $($e.path)"}}
 $status='installed';Save-Journal
 if($existing){Write-Output ('RENDER_APPEND_PASS profiles='+($combinedProfiles -join ',')+' added='+$changes.Count)}
 Write-Host 'INSTALL PASS: selected launch files created. No game started. Select the corresponding runtime before launch.'
 Write-Host 'For missing gaze, fixed VRS is selected automatically at launch. Use -Check before testing.'
}catch{Write-Warning 'Installation interrupted. Transaction ledger retained. Use Restore-Render.ps1 to restore verified individual files.';throw}
