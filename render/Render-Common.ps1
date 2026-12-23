Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
function Get-FileDigest([string]$Path){(Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash}
function Test-ExactFile([string]$Path,[string]$Digest){
 (Test-Path -LiteralPath $Path -PathType Leaf) -and ((Get-FileDigest $Path) -eq $Digest)
}
function Get-SuiteManifest([string]$Directory){Get-Content -LiteralPath (Join-Path $Directory 'dependencies.json') -Raw | ConvertFrom-Json}
function Get-Asset([object]$Spec,[string]$CacheRoot){
 if(!(Test-Path -LiteralPath $CacheRoot)){New-Item -ItemType Directory -Path $CacheRoot -Force|Out-Null}
 $dest=Join-Path $CacheRoot $Spec.name
 if(Test-ExactFile $dest $Spec.sha256){return $dest}
 if(Test-Path -LiteralPath $dest){throw "Cache checksum mismatch: $dest. Move the bad file aside first."}
 $tmp=Join-Path $CacheRoot ($Spec.name+'.'+[guid]::NewGuid().ToString('N')+'.download')
 if($Spec.url -notmatch '^https://'){throw 'Only HTTPS dependency downloads allowed'}
 Write-Host "Downloading $($Spec.name) from $($Spec.url)"
 & curl.exe --fail --location --proto '=https' --proto-redir '=https' --connect-timeout 20 --max-time 300 --silent --show-error $Spec.url -o $tmp
 if($LASTEXITCODE -ne 0 -or !(Test-ExactFile $tmp $Spec.sha256)){throw "Download failed or checksum changed: $($Spec.name). Partial file kept at $tmp"}
 Move-Item -LiteralPath $tmp -Destination $dest
 return $dest
}
function Get-RuntimeInfo([string]$Profile){
 $paths=Join-Path $env:LOCALAPPDATA 'openvr\openvrpaths.vrpath'
 switch($Profile){
  'VDXR' {$manifest=Join-Path $env:ProgramFiles 'Virtual Desktop Streamer\OpenXR\virtualdesktop-openxr.json';$name='^VirtualDesktopXR';$dll='virtualdesktop-openxr.dll'}
  'PSP-SteamVR' {
   if(!(Test-Path -LiteralPath $paths)){throw 'SteamVR runtime path file missing'}
   $r=(Get-Content -LiteralPath $paths -Raw|ConvertFrom-Json).runtime[0];$manifest=Join-Path $r 'steamxr_win64.json';$name='^SteamVR$';$dll='vrclient_x64.dll'
  }
  'PICOXR' {$manifest=Join-Path $env:ProgramFiles 'PICO Streaming Service\openxr_runtime_pc\PicoStreamingXRRuntime\picostreaming-openxr.json';$name='^PICO XR Runtime$';$dll='picostreaming-openxr.dll'}
  default {throw "Unknown profile $Profile"}
 }
 if(!(Test-Path -LiteralPath $manifest -PathType Leaf)){throw "Runtime not installed: $manifest"}
 $json=(Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json).runtime
 if($json.name.Trim() -notmatch $name){throw 'Runtime manifest name mismatch'}
 if([IO.Path]::IsPathRooted($json.library_path)){$p=$json.library_path}else{$p=Join-Path (Split-Path -Parent $manifest) $json.library_path}
 $lib=(Resolve-Path -LiteralPath $p).Path
 if((Split-Path -Leaf $lib) -ne $dll){throw "Runtime library mismatch: $lib"}
 $active=(Get-ItemProperty 'HKLM:\SOFTWARE\Khronos\OpenXR\1' -ErrorAction SilentlyContinue).ActiveRuntime
 [pscustomobject]@{Profile=$Profile;Manifest=(Resolve-Path -LiteralPath $manifest).Path;Library=$lib;Active=[bool]($active -and ($active -eq (Resolve-Path -LiteralPath $manifest).Path))}
}
function Get-PicoGazeFiles{
 @((Join-Path $env:LOCALAPPDATA 'PICO Connect\logs\ps_server\ps_service.log'),(Join-Path $env:ProgramData 'PICO Connect\logs\ps_server\ps_service.log'))
}
function Test-PicoGaze([string[]]$Paths=(Get-PicoGazeFiles),[datetime]$Now=[datetime]::UtcNow){
 foreach($p in $Paths){
  if(!(Test-Path -LiteralPath $p -PathType Leaf)){continue}
  $f=Get-Item -LiteralPath $p
  if(($Now-$f.LastWriteTimeUtc).TotalSeconds -gt 15){continue}
  try{$lines=Get-Content -LiteralPath $p -Tail 400 -ErrorAction Stop}catch{continue}
  $left=$lines | Where-Object {$_ -match 'left_gaze_point_2d=\s*[-+]?\d+(?:\.\d+)?\s*,\s*[-+]?\d+(?:\.\d+)?'} | Select-Object -Last 1
  $right=$lines | Where-Object {$_ -match 'right_gaze_point_2d=\s*[-+]?\d+(?:\.\d+)?\s*,\s*[-+]?\d+(?:\.\d+)?'} | Select-Object -Last 1
  if($left -and $right){return $true}
 }
 return $false
}
function Get-EyeMode([string]$Profile,[bool]$HasGaze,[bool]$TrackerReady,[bool]$Calibrated,[bool]$SteamRunning,[bool]$CustomVrs){
 if(!$CustomVrs){return 'FIXED: upstream VRS only'}
 if(!$HasGaze){return 'FIXED: no recent PICO gaze pair'}
 if($Profile -ne 'PSP-SteamVR'){return 'FIXED: OpenVR tracker not verified on direct OpenXR runtimes'}
 if(!$SteamRunning){return 'FIXED: SteamVR not running'}
 if(!$TrackerReady){return 'FIXED: tracker component unavailable'}
 if(!$Calibrated){return 'CALIBRATION_REQUIRED'}
 return 'EYE_CANDIDATE'
}
function Test-TargetGame([string]$Root){
 if(!(Test-Path -LiteralPath (Join-Path $Root 'VaM.exe') -PathType Leaf) -or !(Test-Path -LiteralPath (Join-Path $Root 'VaM_Data\Plugins\openvr_api.dll') -PathType Leaf)){throw 'Select the VaM root containing VaM.exe and VaM_Data\Plugins\openvr_api.dll'}
}
function Test-TargetRunning([string]$Root){
 @((Get-Process VaM,VaMSteamVR -ErrorAction SilentlyContinue)|Where-Object {$_.Path -and (Split-Path $_.Path -Parent) -eq $Root}).Count -gt 0
}
function Get-SafeTarget([string]$Root,[string]$Relative){
 if([IO.Path]::IsPathRooted($Relative) -or (($Relative -split '[\\/]') -contains '..')){throw "Invalid relative path: $Relative"}
 $p=[IO.Path]::GetFullPath((Join-Path $Root $Relative))
 if(!$p.StartsWith($Root.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Invalid target: $p"}
 $walk=$p
 while($walk -and $walk -ne $Root){
  if(Test-Path -LiteralPath $walk){
   $item=Get-Item -LiteralPath $walk -Force
   if(($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw "Reparse-point target rejected: $walk"}
  }
  $walk=Split-Path -Parent $walk
 }
 return $p
}

function Assert-VaM13([string]$Root,[object]$Manifest){
 $unity=Join-Path $Root 'UnityPlayer.dll';$assembly=Join-Path $Root 'VaM_Data\Managed\Assembly-CSharp.dll'
 if(!(Test-ExactFile $unity $Manifest.game.unityPlayer)){throw 'UnityPlayer does not match the supported VaM 1.22.0.13 reference'}
 if(!(Test-Path -LiteralPath $assembly -PathType Leaf) -or $Manifest.game.assemblyAccepted -notcontains (Get-FileDigest $assembly)){throw 'Assembly-CSharp.dll is not one of the supported VaM 1.22.0.13 clean/optimized hashes'}
}
