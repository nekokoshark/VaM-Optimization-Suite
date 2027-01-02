param([ValidateSet('Check','Install','Restore')][string]$Action,[ValidateSet('03','13')][string]$Version,[Parameter(Mandatory=$true)][string]$GameRoot)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).ProviderPath.TrimEnd('\','/')
$base='VaMSuiteCompatibilityFixes'
function Target([string]$relative){
 $p=[IO.Path]::GetFullPath((Join-Path $root $relative))
 if(!$p.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Unsafe compatibility target: $relative"}
 for($q=$p;$q -ne $root;$q=Split-Path -Parent $q){if(Test-Path -LiteralPath $q){if((Get-Item -LiteralPath $q -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Reparse target refused: $q"}}}
 return $p
}
function Sha([string]$path){if(Test-Path -LiteralPath $path -PathType Leaf){(Get-FileHash -LiteralPath $path).Hash}else{$null}}
function Closed{foreach($p in Get-Process VaM,VaMSteamVR -ErrorAction SilentlyContinue){if(!$p.Path -or (Split-Path -Parent $p.Path) -eq $root){throw 'Close target game before compatibility repairs.'}}}
$entries=@(
 [pscustomobject]@{id='Keybindings22';file='Aery.VaM.KeybindingsCompatibility.dll';path='BepInEx/plugins/Aery.KeybindingsCompatibility/Aery.VaM.KeybindingsCompatibility.dll';sha='8356D508718135DA4A33EB33C1A786BE7DFEE83148A4C14640406FDF2B6B6B46'},
 [pscustomobject]@{id='ZIP64';file='Aery.VaM.Zip64Compat.Patcher.dll';path='BepInEx/patchers/Aery.VaM.Zip64Compat.Patcher.dll';sha='1D4FE24967950E01EA44B66297528D6C492671BAA515161AFD561369E7CCBCBE'}
)
$journal=Target "$base/state.json"
$state=$null
if(Test-Path -LiteralPath $journal){
 $state=Get-Content -LiteralPath $journal -Raw|ConvertFrom-Json
 if($state.schema -ne 1 -or $state.root -ne $root -or $state.version -ne $Version -or $state.status -notin 'installing','installed','restoring','restored'){throw 'Invalid compatibility fix transaction.'}
 $seen=@{}
 foreach($row in @($state.files)){
  if(!$row){continue}
  $known=$entries|Where-Object {$_.path -ceq $row.path -and $_.sha -eq $row.sha}
  if(!$known -or $seen.ContainsKey($row.path)){throw 'Unknown compatibility fix transaction row.'}
  $seen[$row.path]=$true
  $actual=Sha (Target $row.path)
  if($state.status -ne 'restored' -and $actual -and $actual -ne $row.sha){throw "Tracked file changed: $($row.path)"}
  if($state.status -eq 'installed' -and !$actual){throw "Tracked file missing: $($row.path)"}
 }
}
function Save{
 New-Item -ItemType Directory -Path (Split-Path -Parent $journal) -Force|Out-Null
 $temp=Target "$base/state-$([guid]::NewGuid().ToString('N')).tmp"
 [IO.File]::WriteAllText($temp,($state|ConvertTo-Json -Depth 6),[Text.UTF8Encoding]::new($false))
 if(Test-Path -LiteralPath $journal){[IO.File]::Replace($temp,$journal,$temp+".previous");Remove-Item -LiteralPath ($temp+".previous")}else{[IO.File]::Move($temp,$journal)}
}
if($Action -eq 'Restore'){
 if(!$state -or $state.status -eq 'restored'){Write-Output 'COMMON_FIX_RESTORE_PASS no active transaction';exit 0}
 Closed
 $state.status='restoring';Save
 foreach($row in @($state.files)){
  if(!$row){continue}
  $dest=Target $row.path
  if(Test-Path -LiteralPath $dest){if((Sha $dest) -ne $row.sha){throw "Tracked file changed: $($row.path)"};Remove-Item -LiteralPath $dest}
 }
 $state.status='restored';Save
 Write-Output 'COMMON_FIX_RESTORE_PASS';exit 0
}
if($state -and $state.status -notin 'installed','restored'){throw 'Interrupted compatibility fix transaction; restore first.'}
$exe=if($Version -eq '03'){'9F5959A81214322C8246D4915308BCEB06AD23F9675B20B9E88B39E028A93BFD'}else{'80929E823D8DB6D09406FE0674730FF86D272B0FDE5AB1BF5C90ED1BD4A31727'}
$unity=if($Version -eq '03'){'29A6B8BC7F71DA08556D4F8A35D257F90D09D0D83B9F28B7DF5BEF3B5EFB534B'}else{'0D13B2B805782B22F22B92503FFEB8B7B819302F20B7BB590EA636B670FFA268'}
if((Sha (Target 'VaM.exe')) -ne $exe -or (Sha (Target 'UnityPlayer.dll')) -ne $unity){throw 'Wrong VaM version / Unity build.'}
# Require a completed, locally owned suite installation. No standalone activation of an unknown loader.
$owned=$false
foreach($relative in 'VaMSuiteOptimization/state.json','VaMSuiteUIOnly/state.json'){
 $p=Target $relative
 if(Test-Path -LiteralPath $p){$s=Get-Content -LiteralPath $p -Raw|ConvertFrom-Json;$r=if($s.root){$s.root}else{$s.gameRoot};if($s.status -eq 'installed' -and $r -eq $root){$owned=$true}}
}
if(!$owned){Write-Output 'COMMON_FIX_PENDING=0; skip: no completed suite base installation';exit 0}
$loader=@{'BepInEx/core/Mono.Cecil.dll'='7AE470288FFF4A402899C254D0A76CEFEF55877F5C54F96E83C797CC5BB6E2F6';'VaM_Data/Managed/Mono.Cecil.dll'='7AE470288FFF4A402899C254D0A76CEFEF55877F5C54F96E83C797CC5BB6E2F6';'BepInEx/core/BepInEx.dll'='3DF1208D575A2A7ACA799417F496CE135C70DA59ED78B597589F0C8191396859';'BepInEx/core/BepInEx.Preloader.dll'='D9D3CD18AE39897EBB3AA3CD9968824EA7D199A06ABB9255A46F9E659139717C';'BepInEx/core/0Harmony.dll'='5F422DF002042E72DB8BE2FBD55DD768DCA0085CCF00F1C45A574D32C25CE3CF'}
foreach($k in $loader.Keys){if((Sha (Target $k)) -ne $loader[$k]){Write-Output "COMMON_FIX_PENDING=0; skip: incompatible loader $k";exit 0}}
function KeybindingContract{
 try{
  [Reflection.Assembly]::LoadFrom((Target 'BepInEx/core/Mono.Cecil.dll'))|Out-Null
  $a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Target 'VaM_Data/Managed/Assembly-CSharp.dll'))
  $p=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $PSScriptRoot 'Aery.VaM.KeybindingsCompatibility.dll'))
  try{
   if($a.Name.Name -ne 'Assembly-CSharp'){return $false}
   $members=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
   foreach($t in $a.MainModule.GetTypes()){foreach($m in $t.Methods){$members.Add($m.FullName)|Out-Null};foreach($f in $t.Fields){$members.Add($f.FullName)|Out-Null}}
   foreach($m in $p.MainModule.GetMemberReferences()){if($m.DeclaringType.Scope.Name -eq 'Assembly-CSharp' -and !$members.Contains($m.FullName)){return $false}}
   foreach($t in $p.MainModule.GetTypeReferences()){if($t.Scope.Name -eq 'Assembly-CSharp' -and !$a.MainModule.GetType($t.FullName)){return $false}}
   $wrap=$a.MainModule.GetType('DynamicCSharp.ScriptAssembly')
   return [bool]($wrap.Methods|Where-Object {$_.Name -eq '.ctor' -and $_.Parameters.Count -eq 2 -and $_.Parameters[0].ParameterType.FullName -eq 'DynamicCSharp.ScriptDomain' -and $_.Parameters[1].ParameterType.FullName -eq 'System.Reflection.Assembly'}|Select-Object -First 1)
  }finally{$p.Dispose();$a.Dispose()}
 }catch{Write-Warning "Keybindings API contract failed: $($_.Exception.Message)";return $false}
}
$plan=@()
foreach($e in $entries){
 $source=Join-Path $PSScriptRoot $e.file;if((Sha $source) -ne $e.sha){throw "Compatibility payload checksum mismatch: $($e.file)"}
 $dest=Target $e.path;$actual=Sha $dest
 if(Test-Path -LiteralPath $dest){if($actual -eq $e.sha){Write-Output "COMMON_FIX $($e.id) installed; retain ownership"}else{Write-Warning "COMMON_FIX $($e.id) skip: existing differing file $($e.path)"};continue}
 $allowed=if($e.id -eq 'ZIP64'){(Sha (Target 'VaM_Data/Managed/ICSharpCode.SharpZipLib.dll')) -eq '40B3D590F95191F3E33E5D00E534FA40F823D9B1BB2A9AFE05F139C4E0A3AF8D'}else{KeybindingContract}
 if(!$allowed){Write-Output "COMMON_FIX $($e.id) skip: contract not matched";continue}
 $plan+=@($e);Write-Output "COMMON_FIX $($e.id) available"
}
Write-Output "COMMON_FIX_PENDING=$($plan.Count)"
if($Action -eq 'Check' -or !$plan.Count){exit 0}
Closed
if(!$state -or $state.status -eq 'restored'){$state=[pscustomobject]@{schema=1;root=$root;version=$Version;status='installing';files=@()}}
else{$state.status='installing'}
Save
foreach($e in $plan){
 $dest=Target $e.path;if(Test-Path -LiteralPath $dest){throw "Existing differing component: $($e.path)"}
 $state.files=@($state.files)+[pscustomobject]@{path=$e.path;sha=$e.sha};Save
 New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force|Out-Null
 $stage=$dest+'.'+[guid]::NewGuid().ToString('N')+'.stage'
 try{[IO.File]::Copy((Join-Path $PSScriptRoot $e.file),$stage,$false);if((Sha $stage) -ne $e.sha){throw 'Compatibility stage checksum mismatch'};[IO.File]::Move($stage,$dest)}finally{if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage}}
}
$state.status='installed';Save;Write-Output 'COMMON_FIX_INSTALL_PASS'
