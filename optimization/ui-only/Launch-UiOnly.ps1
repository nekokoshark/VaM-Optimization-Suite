param([switch]$Desktop,[switch]$Check,[switch]$ElevationRetry)
$ErrorActionPreference='Stop'
$env:PSModulePath=(Join-Path $env:windir 'System32/WindowsPowerShell/v1.0/Modules')+';'+(Join-Path $env:ProgramFiles 'WindowsPowerShell/Modules')
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..')).TrimEnd('\','/')
$exe=Join-Path $root 'VaM.exe';$api=Join-Path $root 'VaM_Data/Plugins/openvr_api.dll'
if(!(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'VaM.exe not found.'}
if(!(Test-Path -LiteralPath (Join-Path $root 'BepInEx/plugins/Quest3TriggerUI/ui-compatibility.receipt') -PathType Leaf)){throw 'UI-only compatibility receipt missing. Re-run the installer.'}
$envs=@{};$mode=if($Desktop){'Desktop'}else{'Existing VR loader'}
if(!$Desktop -and (Test-Path -LiteralPath $api -PathType Leaf)){
 $sha=[Security.Cryptography.SHA256]::Create();$stream=[IO.File]::OpenRead($api);try{$h=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')}finally{$stream.Dispose();$sha.Dispose()}
 $native=$h -in @('74EEB0C989D10E8AAF20DA5AE2BC1FA7DD34E74FD3C54F9CCE40544878E4E157','31F3FE4852266A8B01911505FF088259CEA7560AFEF361B6996CECADEFBA176A')
 $oc=$h -in @('D0BD5C02751986040FB3BCEEC4B8A40928D4F3502C7C4419FEF3864B670FEA02','827AD85F3606A4DC4A8F5561A8CA69E4C6C1B5D2B9CD3315A461B9270B08242C')
 if($native){
  $vrp=Join-Path $env:LOCALAPPDATA 'openvr/openvrpaths.vrpath'
  if(Test-Path -LiteralPath $vrp){
   $vrRoot=(Get-Content -LiteralPath $vrp -Raw|ConvertFrom-Json).runtime[0]
   $client=Join-Path $vrRoot 'bin/vrclient_x64.dll'
   if(Test-Path -LiteralPath $client -PathType Leaf){$envs['VAM_STEAM_INPUT']='1';$envs['VAM_STEAM_CLIENT']=(Resolve-Path -LiteralPath $client).Path;$envs['VAM_STEAM_API']=(Resolve-Path -LiteralPath $api).Path;$mode='Native SteamVR'}
  }
 }elseif($oc){
  $active=(Get-ItemProperty 'HKLM:\SOFTWARE\Khronos\OpenXR\1' -ErrorAction SilentlyContinue).ActiveRuntime
  if($active -and (Test-Path -LiteralPath $active -PathType Leaf)){
   $runtime=(Get-Content -LiteralPath $active -Raw|ConvertFrom-Json).runtime
   $lib=if([IO.Path]::IsPathRooted($runtime.library_path)){$runtime.library_path}else{Join-Path (Split-Path -Parent $active) $runtime.library_path}
   if((Test-Path -LiteralPath $lib -PathType Leaf) -and $runtime.name -match '^PICO XR Runtime$' -and (Split-Path -Leaf $lib) -eq 'picostreaming-openxr.dll'){$envs['VAM_PICO_INPUT']='1';$mode='Existing PICO OpenXR'}
   elseif((Test-Path -LiteralPath $lib -PathType Leaf) -and $runtime.name -match '^SteamVR$' -and (Split-Path -Leaf $lib) -eq 'vrclient_x64.dll'){$envs['VAM_STEAM_INPUT']='1';$envs['VAM_STEAM_CLIENT']=(Resolve-Path -LiteralPath $lib).Path;$envs['VAM_STEAM_API']=(Resolve-Path -LiteralPath $api).Path;$mode='Existing SteamVR OpenXR'}
   elseif($runtime.name -match '^VirtualDesktopXR'){$mode='Existing VDXR'}
  }
 }
}
Write-Output "UI_ONLY_LAUNCH mode=$mode no runtime/driver files changed; SteamInput=$($envs.ContainsKey('VAM_STEAM_INPUT')) PicoInput=$($envs.ContainsKey('VAM_PICO_INPUT'))"
if(!$Desktop -and $mode -eq 'Existing VR loader'){Write-Warning 'The existing loader/runtime is unrecognized. No special controller bridge enabled; use your existing working launcher or select a supported runtime.'}
if($Check){exit 0}
$psi=[Diagnostics.ProcessStartInfo]::new();$psi.FileName=$exe;$psi.WorkingDirectory=$root;$psi.UseShellExecute=$false;$psi.Arguments=if($Desktop){'-vrmode None'}else{'-vrmode OpenVR'}
foreach($k in 'VAM_STEAM_INPUT','VAM_STEAM_CLIENT','VAM_STEAM_API','VAM_PICO_INPUT'){$psi.EnvironmentVariables.Remove($k)}
foreach($k in $envs.Keys){$psi.EnvironmentVariables[$k]=$envs[$k]}
try{[Diagnostics.Process]::Start($psi)|Out-Null}
catch{
 $e=$_.Exception;while($e -and -not ($e -is [ComponentModel.Win32Exception])){$e=$e.InnerException}
 if(!$e -or $e.NativeErrorCode -ne 740){throw}
 if($ElevationRetry){throw 'VaM requires elevation. Run SteamVR and VaM at matching privileges.'}
 $args1='-NoProfile -ExecutionPolicy RemoteSigned -File "'+$PSCommandPath+'" -ElevationRetry'
 if($Desktop){$args1+=' -Desktop'}
 Start-Process -FilePath (Join-Path $env:windir 'System32/WindowsPowerShell/v1.0/powershell.exe') -ArgumentList $args1 -Verb RunAs
}
