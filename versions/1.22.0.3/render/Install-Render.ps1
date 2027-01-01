param([string]$VaMRoot,[string]$CacheRoot=(Join-Path $env:LOCALAPPDATA 'VaM-Optimization-Suite\render-cache'),[switch]$Check,[switch]$FixedOnly,[switch]$ReplaceExisting,[switch]$BuildInputBridges,[ValidateSet('All','VDXR','PSP-SteamVR','PICOXR','SteamVR-OpenVR')][string]$OnlyProfile='All',[switch]$NoVRS,[switch]$NoFG,[switch]$RequireExplicitReplace,[switch]$PlanOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Render-Common.ps1')
if(!$VaMRoot){$VaMRoot=Read-Host 'Enter full VaM root folder (contains VaM.exe)'}
$root=(Resolve-Path -LiteralPath $VaMRoot).Path
Test-TargetGame $root
$m=Get-SuiteManifest $PSScriptRoot
Assert-VaM03 $root $m
if($OnlyProfile -eq 'SteamVR-OpenVR' -and !$NoFG){throw 'OFXR requires OpenXR. Native OpenVR must use -NoFG.'}
if($Check){
 Write-Host "VaM root: $root"
 foreach($profile in 'VDXR','PSP-SteamVR','PICOXR'){try{Get-RuntimeInfo $profile|Format-List}catch{Write-Warning "$profile : $_"}}
 Write-Host ('Fresh PICO gaze pair in logs: '+(Test-PicoGaze))
 Write-Host 'Read-only check. No dependencies installed and no game started.';exit 0
}
if(Test-TargetRunning $root){throw 'Exit VaM in this installation before applying files.'}
$toolRel='tools\VaMSuiteRender'
$tool=Join-Path $root $toolRel
if(Test-Path -LiteralPath (Join-Path $tool 'transaction.json')){throw 'An existing Suite Render transaction exists. Restore it before reinstalling.'}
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
foreach($name in 'Render-Common.ps1','Launch.ps1','Restore-Render.ps1','dependencies.json'){Add-Plan (Join-Path $PSScriptRoot $name) "$toolRel\$name"}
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
$profiles=if($OnlyProfile -eq 'All'){@('VDXR','PSP-SteamVR','PICOXR')}else{@($OnlyProfile)}
$fgOptions=if($NoFG){@($false)}else{@($false,$true)}
foreach($profile in $profiles){
 foreach($fg in $fgOptions){
  $tag=if($NoVRS){if($fg){'OFXR'}else{'Base'}}elseif($fg){'VRS + OFXR'}else{'VRS'}
  $flag=$(if($fg){''}else{' -NoFG'}) + $(if($NoVRS){' -NoVRS'}else{''})
  $name="VaM Suite ($profile - $tag).bat"
  $bat=Join-Path $stage $name
  @('@echo off','setlocal',('powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0tools\VaMSuiteRender\Launch.ps1" -Profile '+$profile+$flag+' %*'),'set "rc=%errorlevel%"','if not "%rc%"=="0" pause','exit /b %rc%')|Set-Content -LiteralPath $bat -Encoding Ascii
  Add-Plan $bat $name
 }
}
if(!$NoVRS -and !$FixedOnly -and ($OnlyProfile -in 'All','PSP-SteamVR','SteamVR-OpenVR')){
$cb=Join-Path $stage 'Calibrate-Suite-EyeVRS.bat'
$calProfile=if($OnlyProfile -eq 'SteamVR-OpenVR'){'SteamVR-OpenVR'}else{'PSP-SteamVR'}
@('@echo off','setlocal',('powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0tools\VaMSuiteRender\Launch.ps1" -Profile '+$calProfile+' -NoFG -Calibrate'),'pause')|Set-Content -LiteralPath $cb -Encoding Ascii
Add-Plan $cb 'Calibrate-Suite-EyeVRS.bat'
}
# Plan all collisions before writing a single target file.
$conflicts=@(foreach($e in $plan){$p=Get-SafeTarget $root $e.to;if(Test-Path -LiteralPath $p -PathType Container){throw "Target is a directory: $p"};if((Test-Path -LiteralPath $p) -and !(Test-ExactFile $p $e.sha256)){$e.to}})
if($conflicts.Count -gt 0 -and !$ReplaceExisting){
 Write-Host 'These existing files differ and will be backed up if approved:'
 $conflicts|ForEach-Object {Write-Host "  $_"}
 if($RequireExplicitReplace -or $PlanOnly){
  throw ("RENDER_CONFLICT: no rendering target files changed. Review the listed files. Enable the installer backup-and-replace option and retry only if approved. Conflicts: "+($conflicts -join '; '))
 }
 if((Read-Host 'Replace only these listed files with verified Suite files? [y/N]') -notmatch '^[yY]$'){throw 'No target files changed.'}
}
if($PlanOnly){Write-Output 'RENDER_PLAN_PASS: no game files changed.';exit 0}
# backup every changed file and retain an auditable ledger.
$backup=Join-Path $tool ('backup-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Path $backup -Force|Out-Null
$ledger=New-Object 'System.Collections.Generic.List[object]'
$journal=Join-Path $tool 'transaction.json'
function Save-Journal { @{schema=1;gameVersion='1.22.0.3';backup=$backup;files=@($ledger.ToArray())}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $journal -Encoding UTF8 }
Save-Journal
try{
 foreach($e in $plan){
  $dst=Get-SafeTarget $root $e.to
  if(Test-ExactFile $dst $e.sha256){continue}
  $prior=$null;$copy=$null
  if(Test-Path -LiteralPath $dst -PathType Leaf){$prior=Get-FileDigest $dst;$copy=Join-Path $backup ("{0:D4}.bak" -f $ledger.Count);Copy-Item -LiteralPath $dst -Destination $copy;if((Get-FileDigest $copy) -ne $prior){throw 'Backup hash mismatch'}}
  $record=[pscustomobject]@{path=$e.to;before=$prior;backup=$copy;after=$e.sha256};$ledger.Add($record);Save-Journal
  $parent=Split-Path -Parent $dst;if(!(Test-Path -LiteralPath $parent)){New-Item -ItemType Directory -Path $parent -Force|Out-Null}
  Copy-Item -LiteralPath $e.from -Destination $dst -Force
  if(!(Test-ExactFile $dst $e.sha256)){throw "Install verification failed: $($e.to)"}
 }
 Write-Host 'INSTALL PASS: selected launch files created. No game started. Select the corresponding runtime before launch.'
 Write-Host 'For missing gaze, fixed VRS is selected automatically at launch. Use -Check before testing.'
}catch{Write-Warning 'Installation interrupted. Transaction ledger retained. Use Restore-Render.ps1 to restore verified individual files.';throw}
