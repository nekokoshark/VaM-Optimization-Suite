param([Parameter(Mandatory=$true)][string]$FixtureRoot,[string]$KnownValveLoader)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$fixture=[IO.Path]::GetFullPath($FixtureRoot)
if(Test-Path -LiteralPath $fixture){throw 'Use new fixture directory'}
New-Item -ItemType Directory -Path $fixture|Out-Null
$encoding=New-Object Text.UTF8Encoding($false)
function Put([string]$p,[string]$text){
 New-Item -ItemType Directory -Path (Split-Path -Parent $p) -Force|Out-Null
 [IO.File]::WriteAllText($p,$text,$encoding)
}
function Sha([string]$p){return (Get-FileHash -LiteralPath $p).Hash}
function Check([bool]$ok,[string]$message){if(!$ok){throw "FAIL $message"}}
function Snapshot([string]$root){$h=@{};Get-ChildItem -LiteralPath $root -Recurse -File|ForEach-Object {$h[$_.FullName.Substring($root.Length)]=Sha $_.FullName};return $h}
function Same($a,$b){if($a.Count -ne $b.Count){return $false};foreach($n in $a.Keys){if(!$b.ContainsKey($n) -or $a[$n] -ne $b[$n]){return $false}};return $true}
function Run($f,[string[]]$options,[bool]$restore=$false){
 $script=Join-Path $f.scripts $(if($restore){'Restore-Render.ps1'}else{'Install-Render.ps1'})
 $args=@('-NoProfile','-NonInteractive','-ExecutionPolicy','RemoteSigned','-File',$script,'-VaMRoot',$f.root)
 if(!$restore){$args+=@('-CacheRoot',$f.cache);$args+=$options}
 $oldPref=$ErrorActionPreference;$ErrorActionPreference="Continue"
 try{$out=@(& "$env:windir/System32/WindowsPowerShell/v1.0/powershell.exe" @args 2>&1);$rc=$LASTEXITCODE}finally{$ErrorActionPreference=$oldPref}
 return [pscustomobject]@{code=$rc;text=($out -join [Environment]::NewLine)}
}
function New-Game($folder,$name,[string]$loader='opencomposite'){
 $root=Join-Path $folder $name
 foreach($pair in @(@('VaM.exe','fixture exe'),@('UnityPlayer.dll','fixture Unity'),@('VaM_Data/Managed/Assembly-CSharp.dll','fixture core'),@('VaM_Data/Managed/SteamVR.dll','fixture SteamVR'),@('VaM_Data/Managed/SteamVR_Actions.dll','fixture actions'),@('dxgi.dll','original dxgi'))){Put (Join-Path $root $pair[0]) $pair[1]}
 New-Item -ItemType Directory -Path (Join-Path $root 'VaM_Data/StreamingAssets') -Force|Out-Null
 $api=Join-Path $root 'VaM_Data/Plugins/openvr_api.dll'
 Put $api 'fixture OpenComposite'
 if($loader -eq 'unknown'){Put $api 'unrecognized loader'}
 if($loader -eq 'valve'){Copy-Item -LiteralPath $KnownValveLoader -Destination $api -Force}
 return [pscustomobject]@{root=$root;scripts=(Join-Path $folder 'scripts');cache=(Join-Path $folder 'cache');journal=(Join-Path $root 'tools/VaMSuiteRender/transaction.json')}
}
function Prepare([string]$version){
 $folder=Join-Path $fixture $version
 $source=if($version -eq '1.22.0.13'){Join-Path $repo 'render'}else{Join-Path $repo "versions/$version/render"}
 $scripts=Join-Path $folder 'scripts';$cache=Join-Path $folder 'cache'
 New-Item -ItemType Directory -Path $scripts,$cache -Force|Out-Null
 foreach($name in 'Install-Render.ps1','Restore-Render.ps1','Render-Common.ps1','Launch.ps1','dependencies.json'){Copy-Item -LiteralPath (Join-Path $source $name) -Destination $scripts}
 $f=New-Game $folder 'game'
 $manifest=Get-Content -LiteralPath (Join-Path $scripts 'dependencies.json') -Raw|ConvertFrom-Json
 $manifest.game.unityPlayer=Sha (Join-Path $f.root 'UnityPlayer.dll')
 $manifest.game.assemblyAccepted=@(Sha (Join-Path $f.root 'VaM_Data/Managed/Assembly-CSharp.dll'))
 if($version -eq '1.22.0.3'){$manifest.game.exe=Sha (Join-Path $f.root 'VaM.exe');$manifest.game.certified=$true}
 foreach($kind in 'fixed','custom'){
  $dir=Join-Path $folder "asset-$kind"
  Put (Join-Path $dir 'dxgi.dll') "fixture $kind dxgi"
  Put (Join-Path $dir 'vrperfkit_RSF.yml') "fixedFoveated: no settings fixture"
  if($kind -eq 'custom'){Put (Join-Path $dir 'tracker.exe') 'fixture tracker';$manifest.files.tracker=Sha (Join-Path $dir 'tracker.exe');$manifest.files.customConfig=Sha (Join-Path $dir 'vrperfkit_RSF.yml');$manifest.files.customDxgi=Sha (Join-Path $dir 'dxgi.dll')}
  else{$manifest.files.fixedDxgi=Sha (Join-Path $dir 'dxgi.dll')}
  $zip=Join-Path $cache $manifest.assets.$kind.name
  Compress-Archive -Path (Join-Path $dir '*') -DestinationPath $zip
  $manifest.assets.$kind.sha256=Sha $zip
 }
 $of=Join-Path $folder 'asset-ofxr';Put (Join-Path $of 'XR_APILAYER_XRFrameBridge_diagnostic.dll') 'fixture OFXR'
 $manifest.files.ofxr=Sha (Join-Path $of 'XR_APILAYER_XRFrameBridge_diagnostic.dll')
 $zip=Join-Path $cache $manifest.assets.ofxr.name;Compress-Archive -Path (Join-Path $of '*') -DestinationPath $zip;$manifest.assets.ofxr.sha256=Sha $zip
 Put (Join-Path $cache $manifest.assets.valve.name) 'fixture tracker Valve'
 $manifest.assets.valve.sha256=Sha (Join-Path $cache $manifest.assets.valve.name)
 Put (Join-Path $cache $manifest.assets.opencomposite.name) 'fixture OpenComposite'
 $manifest.assets.opencomposite.sha256=Sha (Join-Path $cache $manifest.assets.opencomposite.name)
 $manifest.files.oldOpenComposite=$manifest.assets.opencomposite.sha256
 Put (Join-Path $scripts 'dependencies.json') ($manifest|ConvertTo-Json -Depth 12)
 return $f
}
foreach($version in '1.22.0.13','1.22.0.3'){
 $f=Prepare $version
 $original=Snapshot $f.root
 $a=@('-OnlyProfile','VDXR','-FixedOnly','-NoFG','-ReplaceExisting')
 $r=Run $f $a;Check ($r.code -eq 0) $r.text
 $b=@('-OnlyProfile','SteamVR-OpenVR','-FixedOnly','-NoFG','-AddCompatibleRoute')
 $before=Snapshot $f.root
 $r=Run $f ($b+@('-PlanOnly'));Check ($r.code -eq 0 -and $r.text.Contains('RENDER_PLAN_PASS') -and (Same $before (Snapshot $f.root))) $r.text
 $r=Run $f $b;Check ($r.code -eq 0 -and $r.text.Contains('RENDER_APPEND_PASS')) $r.text
 $j=Get-Content -LiteralPath $f.journal -Raw|ConvertFrom-Json
 Check ($j.schema -eq 2 -and $j.status -eq 'installed' -and $j.profiles.Count -eq 2 -and $j.vrsMode -eq 'fixed') 'journal'
 $before=Snapshot $f.root;$r=Run $f $b
 Check ($r.code -eq 0 -and $r.text.Contains('RENDER_APPEND_NOOP') -and (Same $before (Snapshot $f.root))) $r.text
 $c=@('-OnlyProfile','PICOXR','-NoFG','-AddCompatibleRoute')
 $r=Run $f $c;Check ($r.code -ne 0 -and $r.text.Contains('RENDER_APPEND_CONFLICT') -and (Same $before (Snapshot $f.root))) 'VRS conflict'
 $tracked=Join-Path $f.root $j.files[0].path;$old=[IO.File]::ReadAllBytes($tracked);Put $tracked 'modified tracked file'
 $broken=Snapshot $f.root;$r=Run $f @('-OnlyProfile','PICOXR','-FixedOnly','-NoFG','-AddCompatibleRoute')
 Check ($r.code -ne 0 -and $r.text.Contains('RENDER_APPEND_CONFLICT') -and (Same $broken (Snapshot $f.root))) 'tracked changed'
 [IO.File]::WriteAllBytes($tracked,$old)
 $row=$j.files|Where-Object {$_.before}|Select-Object -First 1
 $old=[IO.File]::ReadAllBytes($row.backup);Put $row.backup 'damaged backup'
 $broken=Snapshot $f.root;$r=Run $f @('-OnlyProfile','PICOXR','-FixedOnly','-NoFG','-AddCompatibleRoute')
 Check ($r.code -ne 0 -and $r.text.Contains('RENDER_APPEND_CONFLICT') -and (Same $broken (Snapshot $f.root))) 'backup changed'
 [IO.File]::WriteAllBytes($row.backup,$old)
 $r=Run $f @() $true;Check ($r.code -eq 0) $r.text
 foreach($n in $original.Keys){Check ((Sha ($f.root+$n)) -eq $original[$n]) ('restored '+$n)}
 foreach($e in $j.files){if(!$e.before){Check (!(Test-Path -LiteralPath (Join-Path $f.root $e.path))) ('removed '+$e.path)}}
 Write-Output "PASS $version fixed append/plan/noop/conflicts/full restore"
 # Convert fresh journal into old schema1 without profile: prove inference and shared bytes.
 $folder=Split-Path -Parent $f.root;$g=New-Game $folder 'legacy'
 $r=Run $g @('-OnlyProfile','PSP-SteamVR','-NoFG','-ReplaceExisting');Check ($r.code -eq 0) $r.text
 $j=Get-Content -LiteralPath $g.journal -Raw|ConvertFrom-Json
 $legacy=@{schema=1;backup=$j.backup;files=$j.files};if($version -eq '1.22.0.3'){$legacy.gameVersion=$version}
 Put $g.journal ($legacy|ConvertTo-Json -Depth 8)
 $generic=Join-Path $g.root 'Calibrate-Suite-EyeVRS.bat';$genericHash=Sha $generic
 $r=Run $g @('-OnlyProfile','SteamVR-OpenVR','-NoFG','-AddCompatibleRoute');Check ($r.code -eq 0 -and (Sha $generic) -eq $genericHash -and (Test-Path -LiteralPath (Join-Path $g.root 'Calibrate-Suite-EyeVRS (SteamVR-OpenVR).bat'))) $r.text
 $r=Run $g @() $true;Check ($r.code -eq 0) $r.text
 Write-Output "PASS $version legacy inferred auto append/calibration preservation/restore"
 # Native-first root loader is already recognized OpenComposite and need not change.
 $g=New-Game $folder 'native-known'
 $r=Run $g @('-OnlyProfile','SteamVR-OpenVR','-NoFG','-NoVRS','-ReplaceExisting');Check ($r.code -eq 0) $r.text
 $r=Run $g @('-OnlyProfile','PICOXR','-NoVRS','-NoFG','-AddCompatibleRoute');Check ($r.code -eq 0) $r.text
 $r=Run $g @() $true;Check ($r.code -eq 0) $r.text
 $g=New-Game $folder 'native-unknown' 'unknown'
 $r=Run $g @('-OnlyProfile','SteamVR-OpenVR','-NoVRS','-NoFG','-ReplaceExisting');Check ($r.code -eq 0) $r.text
 $before=Snapshot $g.root
 $r=Run $g @('-OnlyProfile','PICOXR','-NoVRS','-NoFG','-ReplaceExisting','-AddCompatibleRoute');Check ($r.code -ne 0 -and $r.text.Contains('RENDER_APPEND_CONFLICT') -and (Same $before (Snapshot $g.root))) 'unknown loader'
 Write-Output "PASS $version native-first known OpenComposite, unknown loader refused"
}
# Additional isolated cases use the same prepared packages and real entry point.
foreach($version in '1.22.0.13','1.22.0.3'){
 $folder=Join-Path $fixture $version
 $g=New-Game $folder 'fg-shared'
 $r=Run $g @('-OnlyProfile','VDXR','-FixedOnly','-ReplaceExisting');Check ($r.code -eq 0) $r.text
 $r=Run $g @('-OnlyProfile','PSP-SteamVR','-FixedOnly','-AddCompatibleRoute');Check ($r.code -eq 0) $r.text
 $c=Join-Path $g.root 'VaM Suite (PICOXR - VRS).bat';Put $c 'third party custom BAT'
 $before=Snapshot $g.root
 $r=Run $g @('-OnlyProfile','PICOXR','-FixedOnly','-AddCompatibleRoute','-ReplaceExisting');Check ($r.code -ne 0 -and $r.text.Contains('RENDER_APPEND_CONFLICT') -and $r.text.Contains('PICOXR - VRS') -and (Same $before (Snapshot $g.root))) ('A/B/C clash '+$r.text)
 $r=Run $g @() $true;Check ($r.code -eq 0 -and (Get-Content -LiteralPath $c -Raw) -eq 'third party custom BAT') $r.text
 Write-Output "PASS $version shared OFXR plus unrelated third-party C refusal/restore"
 if($KnownValveLoader){
  $g=New-Game $folder 'native-valve-ready' 'valve'
  Copy-Item -LiteralPath (Join-Path $g.root 'VaM.exe') -Destination (Join-Path $g.root 'VaMSteamVR.exe')
  foreach($name in 'Assembly-CSharp.dll','SteamVR.dll','SteamVR_Actions.dll'){
   $dst=Join-Path $g.root "VaMSteamVR_Data/Managed/$name";New-Item -ItemType Directory -Path (Split-Path -Parent $dst) -Force|Out-Null
   Copy-Item -LiteralPath (Join-Path $g.root "VaM_Data/Managed/$name") -Destination $dst
  }
  $nativeApi=Join-Path $g.root 'VaMSteamVR_Data/Plugins/openvr_api.dll';New-Item -ItemType Directory -Path (Split-Path -Parent $nativeApi) -Force|Out-Null
  Copy-Item -LiteralPath $KnownValveLoader -Destination $nativeApi
  New-Item -ItemType Junction -Path (Join-Path $g.root 'VaMSteamVR_Data/StreamingAssets') -Target (Join-Path $g.root 'VaM_Data/StreamingAssets')|Out-Null
  $r=Run $g @('-OnlyProfile','SteamVR-OpenVR','-NoFG','-NoVRS','-ReplaceExisting');Check ($r.code -eq 0) $r.text
  $r=Run $g @('-OnlyProfile','PICOXR','-NoFG','-NoVRS','-AddCompatibleRoute','-ReplaceExisting');Check ($r.code -eq 0) $r.text
  $r=Run $g @() $true;Check ($r.code -eq 0 -and (Sha (Join-Path $g.root 'VaM_Data/Plugins/openvr_api.dll')) -eq (Sha $KnownValveLoader) -and (Sha $nativeApi) -eq (Sha $KnownValveLoader)) $r.text
  Write-Output "PASS $version native-first exact signed Valve independent copy and restoration"
  # Synthetic runtime manifest only in fixture LocalAppData. The official Valve loader remains actual signed bytes.
  # This tests deferred copy admission, not real runtime loading/VR.
  $fakeRuntime=Join-Path $folder 'synthetic-steam-runtime';$fakeApp=Join-Path $folder 'synthetic-appdata'
  Put (Join-Path $fakeRuntime 'bin/vrclient_x64.dll') 'fixture path only, not runtime'
  $loaderDest=Join-Path $fakeRuntime 'bin/win64/openvr_api.dll';New-Item -ItemType Directory -Path (Split-Path -Parent $loaderDest) -Force|Out-Null
  Copy-Item -LiteralPath $KnownValveLoader -Destination $loaderDest
  Put (Join-Path $fakeApp 'openvr/openvrpaths.vrpath') (@{runtime=@($fakeRuntime)}|ConvertTo-Json)
  $g=New-Game $folder 'native-valve-deferred' 'valve'
  $r=Run $g @('-OnlyProfile','SteamVR-OpenVR','-NoFG','-NoVRS','-ReplaceExisting');Check ($r.code -eq 0) $r.text
  $envBefore=$env:LOCALAPPDATA
  try{$env:LOCALAPPDATA=$fakeApp;$r=Run $g @('-OnlyProfile','PICOXR','-NoFG','-NoVRS','-AddCompatibleRoute','-ReplaceExisting')}finally{$env:LOCALAPPDATA=$envBefore}
  Check ($r.code -eq 0 -and $r.text.Contains('RENDER_APPEND_NATIVE_COPY_ON_LAUNCH') -and !(Test-Path -LiteralPath (Join-Path $g.root 'VaMSteamVR.exe'))) $r.text
  $r=Run $g @() $true;Check ($r.code -eq 0 -and (Sha (Join-Path $g.root 'VaM_Data/Plugins/openvr_api.dll')) -eq (Sha $KnownValveLoader)) $r.text
  Write-Output "PASS $version native-first deferred independent copy (fixture runtime path, actual Valve loader)"
 }
}
Write-Output 'COMPATIBLE_ROUTE_APPEND_FIXTURE_PASS'