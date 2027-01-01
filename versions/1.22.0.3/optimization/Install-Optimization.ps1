[CmdletBinding()]
param(
    [ValidateSet('Check','Install','Restore')][string]$Action='Check',
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [ValidateSet('VDXR','PSP-SteamVR','PICOXR','SteamVR-OpenVR')][string]$Profile='PSP-SteamVR',
    [string]$PackageDir,
    [switch]$Offline,[switch]$BC7,[switch]$AllowExternalCache,
    [switch]$SkipPerformance,[switch]$SkipPrebuild,[switch]$PreserveCore
)
$ErrorActionPreference='Stop'
if($PreserveCore){$SkipPerformance=$true;$SkipPrebuild=$true}
if(!$PackageDir){$PackageDir=Join-Path $PSScriptRoot 'packages'}
$version='1.22.0.3'
$root=(Resolve-Path -LiteralPath $GameRoot).ProviderPath.TrimEnd('\','/')
$lock=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'dependencies.lock.json') -Raw|ConvertFrom-Json).optimization
$coreBase='6817470f0f82d668461fba2e58ce2a954ab5ae68f0f9da693330ab2cb50fe6bb'
$coreTarget='bfec3721587603814f277babca2d49e2674a65a6940d44e58c711b318020d89d'
if($lock.targetGameVersion -ne $version -or $lock.core.base -ne $coreBase -or $lock.core.target -ne $coreTarget -or $lock.certified -isnot [bool]){throw 'Invalid independent 03 lock.'}
if($Action -ne 'Check' -and $lock.certified -ne $true){throw 'VERSION_NOT_CERTIFIED: 03 installer candidate is read-only until all release gates pass.'}
if($Action -eq 'Install' -and $AllowExternalCache){throw '03 candidate never controls external/shared caches.'}
$availableExtensions=@();$selectedExtensions=@();$bc7Archive=@()
foreach($group in @('performanceCompatibility','bc7Compatibility')){
    $spec=$lock.$group
    if($null -eq $spec){continue}
    if($spec.runtimeValidated -isnot [bool] -or !$spec.files){throw 'Invalid 03 extension profile.'}
    $availableExtensions+=@($spec.files)
    if(($group -eq 'performanceCompatibility' -and !$SkipPerformance) -or ($group -eq 'bc7Compatibility' -and $BC7)){$selectedExtensions+=@($spec.files)}
}
if($Action -eq 'Install' -and ((!$SkipPerformance -and !$lock.performanceCompatibility) -or ($BC7 -and !$lock.bc7Compatibility))){throw 'Selected 03 extension is absent.'}
if($lock.bc7Compatibility){$bc7Archive=@($lock.bc7Compatibility.archiveFiles)}
if($Action -eq 'Install' -and !$SkipPrebuild){Write-Output '03_PREBUILD_SKIPPED: full loading acceleration is not admitted.'}
function Sha([string]$p){if(Test-Path -LiteralPath $p -PathType Leaf){return (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()};return $null}
function RequireHash([string]$p,[string]$h){$a=Sha $p;if($a -ne $h){throw "Unexpected SHA256 for $p ($a)"}}
function Child([string]$base,[string]$rel){
    if([IO.Path]::IsPathRooted($rel) -or ($rel -split '[/\\]') -contains '..'){throw "Unsafe path $rel"}
    $b=[IO.Path]::GetFullPath($base).TrimEnd('\','/')
    $p=[IO.Path]::GetFullPath((Join-Path $b $rel))
    if(-not $p.StartsWith($b+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Path escaped: $rel"};return $p
}
function NoReparse([string]$p){
    while($p -ne $root){
        if(Test-Path -LiteralPath $p){if((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Reparse-point target refused: $p"}}
        $parent=Split-Path -Parent $p;if(!$parent -or $parent -eq $p){throw 'Root boundary mismatch'};$p=$parent
    }
}
function GameFile([string]$rel){$p=Child $root $rel;NoReparse $p;return $p}
RequireHash (GameFile 'VaM.exe') '9f5959a81214322c8246d4915308bceb06ad23f9675b20b9e88b39e028a93bfd'
RequireHash (GameFile 'UnityPlayer.dll') '29a6b8bc7f71da08556d4f8a35d257f90d09d0d83b9f28b7df5bef3b5efb534b'
$stateDir=GameFile 'VaMSuiteOptimization'
$stateFile=GameFile 'VaMSuiteOptimization/state.json'
$core=GameFile 'VaM_Data/Managed/Assembly-CSharp.dll'
$coreBackup=GameFile 'VaMSuiteOptimization/core03.original.dll'
$state=$null
$monoPath=GameFile 'Mono/EmbedRuntime/mono.dll'
$monoAccepted=@('3c4bdfdee7f942d4f04f02f919e7e57d4d3a1bf966e317cd821742f35b775eda','4829439127752424c4ee6d42c3e379337e125a470df51492ae2493455a336201')
if(Test-Path -LiteralPath $stateFile -PathType Leaf){
    $state=Get-Content -LiteralPath $stateFile -Raw|ConvertFrom-Json
    if($state.gameVersion -ne $version -or $state.root -ne $root -or $state.status -notin @('installing','installed','restoring','restored')){throw 'Wrong or unknown 03 suite transaction.'}
}
if($state){
    if($Action -eq 'Restore'){$PreserveCore=[bool]$state.preserveCore}
    elseif($state.status -ne 'restored' -and [bool]$state.preserveCore -ne [bool]$PreserveCore){throw 'Restore the existing optimization transaction before changing core modes.'}
}
function RunPS([string]$script,[string[]]$argList){
    $power=Join-Path $env:windir 'System32\WindowsPowerShell\v1.0\powershell.exe'
    & $power -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File $script @argList
    if($LASTEXITCODE -ne 0){throw "Child transaction failed: $script ($LASTEXITCODE)"}
}
function Bootstrap([string]$op,[string]$zip){
    $a=@('-GameRoot',$root,'-Action',$op);if($zip){$a+=@('-AccelerationZip',$zip)};if($PreserveCore){$a+='-PreserveCore'}
    RunPS (Join-Path $PSScriptRoot 'Install-Bootstrap03.ps1') $a
}
function Mono([string]$op){RunPS (Join-Path $PSScriptRoot 'Install-Mono03.ps1') @('-GameRoot',$root,'-Action',$op)}
function CheckCore {
    $actual=Sha $core
    if($PreserveCore){if((Sha $monoPath) -notin $monoAccepted){throw 'Uncertified Mono in preserve mode; no files changed.'};RunPS (Join-Path $PSScriptRoot 'Test-Preserve03Core.ps1') @('-GameRoot',$root)|Out-Host;return $actual}
    if($actual -notin @($coreBase,$coreTarget)){throw 'Unknown 03 game core; leave it untouched.'}
    if($actual -eq $coreTarget){if(!$state -or !$state.coreAttempted){throw 'Untracked core bridge.'};RequireHash $coreBackup $coreBase}
    return $actual
}
function CheckFiles {
    if(!$state){return}
    $allowed=@('BepInEx/plugins/SteamVaM/SteamVaM.dll','BepInEx/plugins/PicoVaM/PicoVaM.dll',$lock.memoryCompatibility.path,'BepInEx/config/aery.vam03.memorycandidate.cfg',$lock.quest3Compatibility.path,'BepInEx/plugins/Quest3TriggerUI/Quest3TriggerUI.HotLoader.dll')+@($lock.quest3Data.files.path)+@($availableExtensions|ForEach-Object {$_.path})+@($bc7Archive|ForEach-Object {$_.path})+@($lock.clothCompatibility.target)+@($lock.stockSpCompatibility.target)
    $seen=@{}
    foreach($f in @($state.files)){
        if($null -eq $f){continue}
        if($f.path -cnotin $allowed -or $f.sha256 -notmatch '^[a-fA-F0-9]{64}$' -or $seen.ContainsKey($f.path) -or $f.kind -notin @('file','config') -or ($f.kind -eq 'config' -and $f.path -ne 'BepInEx/config/aery.vam03.memorycandidate.cfg')){throw 'Unknown or duplicate 03 journal file entry.'}
        $seen[$f.path]=$true
        if($null -eq $f){continue};$p=GameFile $f.path;$a=Sha $p
        if($f.kind -eq 'config'){if($a -and $a -ne $f.sha256){Write-Output "USER_CONFIG_RETAINED $($f.path)"};continue}
        if($a -and $a -ne $f.sha256){throw "Tracked file changed: $($f.path)"}
        if($state.status -eq 'installed' -and !$a){throw "Tracked file missing: $($f.path)"}
    }
}
if($Action -eq 'Check'){
    $actual=CheckCore;CheckFiles
    Bootstrap 'Check' '';if(!$PreserveCore){Mono 'Check'}
    foreach($p in $lock.sources.PSObject.Properties){RequireHash (Child $PSScriptRoot $p.Name) $p.Value}
    RequireHash (Child $PSScriptRoot $lock.memoryCompatibility.file) $lock.memoryCompatibility.sha256
    foreach($f in $availableExtensions){RequireHash (Child $PSScriptRoot $f.file) $f.sha256}
    foreach($f in @($lock.localGeneratorRuntime.files)){if($f){RequireHash (Child $PSScriptRoot $f.file) $f.sha256}}
    $q3=Join-Path $PSScriptRoot 'q3/q3-profile.json'
    if(Test-Path -LiteralPath $q3){$q=Get-Content -LiteralPath $q3 -Raw|ConvertFrom-Json;Write-Output "Q3_PORTABLE_RUNTIME_CERTIFIED=$($q.runtimeSmoke.portableCandidate)"}else{Write-Output 'Q3_SKIPPED manifest missing'}
    Write-Output "OPTIMIZATION03_CHECK_PASS certified=$($lock.certified) core=$actual noWrites=1"
    exit 0
}
foreach($p in @(Get-Process -ErrorAction SilentlyContinue|Where-Object {$_.ProcessName -in @('VaM','VaMSteamVR')})){
    $exe=$p.Path;if(!$exe){throw 'Cannot identify VaM process; close normally first.'}
    if([string]::Equals([IO.Path]::GetDirectoryName($exe).TrimEnd('\'),$root,[StringComparison]::OrdinalIgnoreCase)){throw 'Target VaM is running; close normally first.'}
}
function SaveState {
    New-Item -ItemType Directory -Path $stateDir -Force|Out-Null
    $temp=$stateFile+'.'+[Guid]::NewGuid().ToString('N')+'.stage';$displaced=$temp+'.previous'
    try{
        [IO.File]::WriteAllText($temp,($state|ConvertTo-Json -Depth 10),[Text.UTF8Encoding]::new($false))
        if(Test-Path -LiteralPath $stateFile){[IO.File]::Replace($temp,$stateFile,$displaced)}else{[IO.File]::Move($temp,$stateFile)}
    }finally{foreach($x in @($temp,$displaced)){if(Test-Path -LiteralPath $x -PathType Leaf){Remove-Item -LiteralPath $x -Force}}}
}
function AddTracked([string]$rel,[string]$source,[string]$expected,[string]$kind='file'){
    $dest=GameFile $rel
    if(Test-Path -LiteralPath $dest){throw "Pre-existing file not owned by fresh 03 transaction: $rel"}
    RequireHash $source $expected
    $state.files=@($state.files)+[pscustomobject]@{path=$rel;sha256=$expected;kind=$kind}
    SaveState
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($dest)) -Force|Out-Null
    $stage=$dest+'.'+[Guid]::NewGuid().ToString('N')+'.stage'
    try{[IO.File]::Copy($source,$stage);RequireHash $stage $expected;[IO.File]::Move($stage,$dest);RequireHash $dest $expected}
    finally{if(Test-Path -LiteralPath $stage -PathType Leaf){Remove-Item -LiteralPath $stage -Force}}
}
function LocalArchive($spec){
    $p=Child $PackageDir $spec.filename
    if(!(Test-Path -LiteralPath $p -PathType Leaf)){throw "Missing pinned archive: $($spec.filename). Use installer package cache; this candidate never downloads implicitly."}
    RequireHash $p $spec.sha256;return $p
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
function StageZip([string]$archive,[string]$entry,[string]$output,[string]$expected){
    $z=[IO.Compression.ZipFile]::OpenRead($archive);try{
        $e=$z.GetEntry($entry);if(!$e){throw "Missing $entry"}
        $i=$e.Open();$o=[IO.File]::Create($output);try{$i.CopyTo($o)}finally{$o.Dispose();$i.Dispose()}
    }finally{$z.Dispose()};RequireHash $output $expected
}
function GetBC7Cache {
    $prefs=GameFile 'prefs.json';$part='Cache'
    if(Test-Path -LiteralPath $prefs -PathType Leaf){$j=Get-Content -LiteralPath $prefs -Raw|ConvertFrom-Json;if($j.cacheFolder){if($j.cacheFolder -isnot [string]){throw 'Invalid cache folder'};$part=$j.cacheFolder}}
    $base=if([IO.Path]::IsPathRooted($part)){$part}else{Join-Path $root $part}
    $cache=[IO.Path]::GetFullPath((Join-Path $base 'Textures'))
    if(!$cache.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw '03 BC7 supports only a cache inside the selected 03 game root, never a shared cache.'}
    NoReparse $cache;return $cache
}
function RunBC7([string]$action,[string]$transaction=''){
    foreach($f in @($lock.bc7Compatibility.files)+$bc7Archive){RequireHash (GameFile $f.path) $f.sha256}
    $tool=GameFile 'VaMSuiteOptimization/BC7-03-tools'
    $python=Join-Path $tool 'runtime/python/python.exe';$convert=Join-Path $tool 'Convert-BC7-03.py'
    $args1=@('-B',$convert,$action,'--game',$root)
    if($action -eq 'restore'){$args1+=@('--transaction',$transaction)}else{$args1+=@('--texconv',(Join-Path $tool 'tools/texconv.exe'))}
    & $python @args1
    if($LASTEXITCODE -ne 0){throw "BC7 03 $action failed; keep its guard and transaction for recovery."}
}
function RestoreCore {
    $a=Sha $core
    if($a -eq $coreBase){return}
    if($a -ne $coreTarget){throw 'Core changed after install; cannot restore automatically.'}
    RequireHash $coreBackup $coreBase
    $stage=$core+'.'+[Guid]::NewGuid().ToString('N')+'.stage';$displaced=$stage+'.displaced'
    try{[IO.File]::Copy($coreBackup,$stage);RequireHash $stage $coreBase;[IO.File]::Replace($stage,$core,$displaced);RequireHash $core $coreBase}
    finally{foreach($p in @($stage,$displaced)){if(Test-Path -LiteralPath $p -PathType Leaf){Remove-Item -LiteralPath $p -Force}}}
}
if($Action -eq 'Restore'){
    if(!$state){throw 'No independent 03 transaction to restore.'}
    if($PreserveCore){$actual=Sha $core}else{$actual=CheckCore};CheckFiles
    if($state.status -eq 'restored'){Write-Output 'OPTIMIZATION03_RESTORE_PASS already-restored';exit 0}
    # A separately converted BC7 cache still needs the loader guard. Never remove it
    # until each exact owned conversion transaction has been restored.
    $bcRoot=GameFile 'VaMOptimizationSuite/BC7-03'
    if(Test-Path -LiteralPath $bcRoot -PathType Container){
        foreach($folder in Get-ChildItem -LiteralPath $bcRoot -Directory){
            $j=GameFile ('VaMOptimizationSuite/BC7-03/'+$folder.Name+'/state.json')
            if(!(Test-Path -LiteralPath $j -PathType Leaf)){throw 'Unknown BC7 conversion folder; keep the loader guard.'}
            $rec=Get-Content -LiteralPath $j -Raw|ConvertFrom-Json
            if($rec.root -ne $root){throw 'Unknown BC7 transaction root; retain guard.'};if($rec.status -ne 'restored'){RunBC7 'restore' $folder.FullName}
        }
    }
    $state.status='restoring';SaveState
    for($i=@($state.files).Count-1;$i -ge 0;$i--){
        $f=$state.files[$i];$dest=GameFile $f.path;$actual=Sha $dest
        if(!$actual){continue}
        if($f.kind -eq 'config' -and $actual -ne $f.sha256){Write-Output "USER_CONFIG_RETAINED $($f.path)";continue}
        RequireHash $dest $f.sha256;Remove-Item -LiteralPath $dest -Force
    }
    if($state.coreAttempted){RestoreCore}
    if($state.monoAttempted){Mono 'Restore'}
    if($state.bootstrapAttempted){Bootstrap 'Restore' ''}
    if(!$PreserveCore){RequireHash $core $coreBase}else{Write-Output 'PRESERVE03_RESTORE: core and Mono not modified.'}
    $state.status='restored';SaveState
    Write-Output 'OPTIMIZATION03_RESTORE_PASS'
    exit 0
}
if($state -and $state.status -eq 'installed'){
    $actual=CheckCore;CheckFiles;Bootstrap 'Check' '';if(!$PreserveCore){Mono 'Check'}
    if(!$PreserveCore -and $actual -ne $coreTarget){throw 'Installed core mismatch.'}
    if($PreserveCore){RequireHash $core $state.coreBefore;RequireHash $monoPath $state.monoBefore}
    Write-Output 'OPTIMIZATION03_INSTALL_PASS already-installed';exit 0
}
if($state -and $state.status -ne 'restored'){throw 'Interrupted 03 transaction. Restore before retrying.'}
$unknownPreserved=$false
if($PreserveCore){$a=CheckCore;$unknownPreserved=$a -notin @($coreBase,$coreTarget);if($unknownPreserved -and $BC7){throw 'BC7 is not certified for unknown preserved cores; select memory-only compatibility.'}}else{RequireHash $core $coreBase}
foreach($p in $lock.sources.PSObject.Properties){RequireHash (Child $PSScriptRoot $p.Name) $p.Value}
$zip=LocalArchive $lock.acceleration
$memorySrc=Child $PSScriptRoot $lock.memoryCompatibility.file;$memoryHash=$lock.memoryCompatibility.sha256
if($PreserveCore){$memorySrc=Child $PSScriptRoot $lock.preserveCore03.memoryFile;$memoryHash=$lock.preserveCore03.memorySha256}
RequireHash $memorySrc $memoryHash
$memoryCfg='BepInEx/config/aery.vam03.memorycandidate.cfg'
$withMemory=!(Test-Path -LiteralPath (GameFile $memoryCfg))
if(!$withMemory){Write-Output 'MEMORY03_SKIPPED: existing config retained; do not implicitly activate.'}
$q3Ready=$false;$q3Profile=Join-Path $PSScriptRoot 'q3/q3-profile.json'
$q3Payload=$lock.quest3Compatibility.file;$q3Hash=$lock.quest3Compatibility.sha256
if($PreserveCore){$q3Payload=$lock.preserveCore03.file;$q3Hash=$lock.preserveCore03.sha256;RequireHash (Child $PSScriptRoot $q3Payload) $q3Hash}
if(!$SkipPerformance -and $lock.quest3Compatibility.nativeControlsCandidate){
    $n=$lock.quest3Compatibility.nativeControlsCandidate;$nm=Get-Content -LiteralPath (Child $PSScriptRoot $n.manifest) -Raw|ConvertFrom-Json
    if($nm.version -ne $version -or $nm.sha256 -ne $n.sha256 -or $nm.basePortableSha256 -ne $lock.quest3Compatibility.sha256 -or $nm.apiRefsResolved -ne 22 -or $nm.policyFixtureCases -ne 9){throw 'Invalid 03 native control candidate contract.'}
    RequireHash (Child $PSScriptRoot $n.file) $n.sha256;$q3Payload=$n.file;$q3Hash=$n.sha256
}
if(Test-Path -LiteralPath $q3Profile){
    $q=Get-Content -LiteralPath $q3Profile -Raw|ConvertFrom-Json
    if($q.version -eq $version -and $q.runtimeSmoke.portableCandidate -eq $true -and $q.portableCandidateSha256 -eq $lock.quest3Compatibility.sha256){
        RequireHash (Child $PSScriptRoot $lock.quest3Compatibility.file) $lock.quest3Compatibility.sha256
        $q3Zip=LocalArchive $lock.quest3Data;$q3Ready=$true
    }
}
if($unknownPreserved){$q3Ready=$false;Write-Output 'PRESERVE03_UNKNOWN_CORE: memory modules only; radial UI, input bridge, patched GC and native performance not certified.'}
if(!$q3Ready){Write-Output 'Q3_SKIPPED: portable ordinary radial UI runtime gate not confirmed.'}
foreach($f in $selectedExtensions){RequireHash (Child $PSScriptRoot $f.file) $f.sha256}
if(!$SkipPerformance -and $lock.localGeneratorRuntime){foreach($f in $lock.localGeneratorRuntime.files){RequireHash (Child $PSScriptRoot $f.file) $f.sha256}}
$targetPaths=@($selectedExtensions|ForEach-Object {$_.path});if(!$unknownPreserved){$targetPaths+=@('BepInEx/plugins/SteamVaM/SteamVaM.dll','BepInEx/plugins/PicoVaM/PicoVaM.dll')}
$bcCache=$null
if($BC7){
    if(Get-Process VaM,VaMSteamVR,VaMOpenXR -ErrorAction SilentlyContinue){throw 'Close all VaM processes before 03 BC7 conversion.'}
    $bcCache=GetBC7Cache
    if($bc7Archive.Count -eq 0){throw 'Missing locked BC7 runtime archive entries'}
    $targetPaths+=@($bc7Archive|ForEach-Object {$_.path})
}
if(!$SkipPerformance){$targetPaths+=@($lock.clothCompatibility.target,$lock.stockSpCompatibility.target)}
if($withMemory){$targetPaths+=@($lock.memoryCompatibility.path,$memoryCfg)}
if($q3Ready){$targetPaths+=@($lock.quest3Compatibility.path,'BepInEx/plugins/Quest3TriggerUI/Quest3TriggerUI.HotLoader.dll');$targetPaths+=@($lock.quest3Data.files.path)}
foreach($p in $targetPaths){if(Test-Path -LiteralPath (GameFile $p)){throw "Pre-existing candidate file $p; no overwrite."}}
# Child check first ensures no foreign bootstrap/Mono state can be adopted.
if(!$PreserveCore){RequireHash $monoPath $monoAccepted[0]}
if(!$PreserveCore){RequireHash (GameFile 'VaM_Data/Managed/Mono.Cecil.dll') '5b7e868ccf7e720a6179c7373581f0f4046003798b2eaca020be9a6cafd6b607'}else{if((Sha (GameFile 'VaM_Data/Managed/Mono.Cecil.dll')) -notin @('5b7e868ccf7e720a6179c7373581f0f4046003798b2eaca020be9a6cafd6b607','7ae470288fff4a402899c254d0a76cefef55877f5c54f96e83c797cc5bb6e2f6')){throw 'Preserve03 existing Cecil is not compatible; no changes.'}}
Bootstrap 'Check' '';if(!$PreserveCore){Mono 'Check'}
$state=[pscustomobject]@{schema=1;gameVersion=$version;root=$root;status='installing';profile=$Profile;bootstrapAttempted=$false;monoAttempted=$false;coreAttempted=$false;preserveCore=[bool]$PreserveCore;coreBefore=(Sha $core);monoBefore=(Sha $monoPath);files=@()}
SaveState
$build=GameFile ('VaMSuiteOptimization/build03-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $build|Out-Null
$generationWork=$null;$generatedCloth=$null;$generatedStock=$null
try{
    if(!$SkipPerformance -and $lock.localGeneratorRuntime -and (Test-Path -LiteralPath (GameFile 'VaM_Data/resources.assets') -PathType Leaf)){
        # Build user-owned local shader data BEFORE changing the original core.
        # The private open-source runtime is taken from the pinned r5 and 03 archives.
        $tempBase=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
        $generationWork=Join-Path $tempBase ('VaMSuiteShader03-'+[Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $generationWork|Out-Null
        $pyRoot=Join-Path $generationWork 'python';$deps=Join-Path $generationWork 'deps'
        try{
            foreach($item in $lock.localGeneratorRuntime.archiveFiles){
                $prefix='VaMAcceleration/runtime/python/'
                if(!$item.entry.StartsWith($prefix,[StringComparison]::Ordinal)){throw 'Unexpected private Python entry'}
                $dest=Child $pyRoot $item.entry.Substring($prefix.Length)
                New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force|Out-Null
                StageZip $zip $item.entry $dest $item.sha256
            }
            Expand-Archive -LiteralPath (Child $PSScriptRoot 'local-generator-runtime/CPython312-extra-stdlib.zip') -DestinationPath $pyRoot -Force
            Expand-Archive -LiteralPath (Child $PSScriptRoot 'local-generator-runtime/UnityPy03-CP312-x64.zip') -DestinationPath $deps
            $python=Join-Path $pyRoot 'python.exe'
            if((Sha $python) -ne '372c2eae555b344520bf147be0096e009069aeca4e7f78d6aecea6d53158056a'){throw 'Private Python binary hash mismatch'}
            $cloth=Join-Path $generationWork 'ClothBlocks03.local.assetbundle'
            try{
                & $python -I -B (Child $PSScriptRoot 'local-generator-runtime/Run-Asset03.py') $deps (Child $PSScriptRoot 'cloth/generator/generate_cloth03.py') --game-root $root --output $cloth
                if($LASTEXITCODE -ne 0){throw 'Cloth generator refused'};RequireHash $cloth $lock.clothCompatibility.sha256;$generatedCloth=$cloth
            }catch{Write-Warning 'Cloth03 local generation rejected; the candidate remains off.'}
            $stockDir=Join-Path $generationWork 'stock'
            try{
                RunPS (Child $PSScriptRoot 'hair/stocksp-external/Generate-StockSP03.ps1') @('-GameRoot',$root,'-OutputDirectory',$stockDir,'-Python',$python,'-UnityPyDependencies',$deps)
                $stock=Join-Path $stockDir 'StockSP.data';RequireHash $stock $lock.stockSpCompatibility.sha256;$generatedStock=$stock
            }catch{Write-Warning 'StockSP03 local generation rejected; the candidate remains off.'}
        }catch{Write-Warning ('03 local shader tools unavailable; both candidates remain off: '+$_.Exception.Message)}
    }
    $state.bootstrapAttempted=$true;SaveState;Bootstrap 'Install' $zip
    if(!$PreserveCore){
    $state.monoAttempted=$true;SaveState;Mono 'Install'
    $localCore=Join-Path $build 'Assembly-CSharp.03.bridge.dll'
    RunPS (Child $PSScriptRoot $lock.core.builder) @('-OfficialAssembly',$core,'-OutputAssembly',$localCore,'-CecilPath',(GameFile 'BepInEx/core/Mono.Cecil.dll'))
    RequireHash $localCore $coreTarget
    if(Test-Path -LiteralPath $coreBackup){RequireHash $coreBackup $coreBase}else{[IO.File]::Copy($core,$coreBackup);RequireHash $coreBackup $coreBase}
    $state.coreAttempted=$true;SaveState
    RequireHash $core $coreBase
    $displaced=$localCore+'.displaced'
    [IO.File]::Replace($localCore,$core,$displaced);RequireHash $core $coreTarget
    Remove-Item -LiteralPath $displaced -Force
    }else{RequireHash $core $state.coreBefore;RequireHash $monoPath $state.monoBefore;Write-Output 'PRESERVE_CORE03: Assembly-CSharp and Mono untouched; patched GC and native performance extensions skipped.'}
    if(!$unknownPreserved){
    $inputs=Join-Path $build 'input'
    RunPS (Join-Path $PSScriptRoot 'Build-InputBridge.ps1') @('-GameRoot',$root,'-OutputDir',$inputs,'-Profile','Both')
    foreach($name in @('SteamVaM','PicoVaM')){
        $src=Join-Path $inputs ($name+'.dll');$digest=Sha $src;if(!$digest){throw "Missing input bridge $name"}
        AddTracked "BepInEx/plugins/$name/$name.dll" $src $digest
    }
    }
    if($withMemory){
        AddTracked $lock.memoryCompatibility.path $memorySrc $memoryHash
        $cfg=Join-Path $build 'memory.cfg'
        $memoryEnabled=if($lock.memoryCompatibility.defaultEnabled){'true'}else{'false'};[IO.File]::WriteAllLines($cfg,@('[Candidate]',('Enabled = '+$memoryEnabled),''),[Text.Encoding]::ASCII)
        AddTracked $memoryCfg $cfg (Sha $cfg) 'config'
        if($PreserveCore){Write-Output 'MEMORY03_PRESERVE: runtime contract controls module admission.'}else{Write-Output 'MEMORY03_RELEASE: eight independently verified modules; no experimental modules packaged.'}
    }
    foreach($f in $selectedExtensions){AddTracked $f.path (Child $PSScriptRoot $f.file) $f.sha256}
    if(!$SkipPerformance){
        Write-Output 'PERFORMANCE03_CANDIDATES_STAGED: independent components; opt-in modules default off until explicitly enabled.'
        if($generatedCloth){AddTracked $lock.clothCompatibility.target $generatedCloth $lock.clothCompatibility.sha256;Write-Output 'CLOTH03_LOCAL_GENERATED module default off.'}
        if($generatedStock){AddTracked $lock.stockSpCompatibility.target $generatedStock $lock.stockSpCompatibility.sha256;Write-Output 'STOCKSP03_LOCAL_GENERATED only AA compatibility (default off), no speedup claim.'}
    }
    if($BC7){
        $idx=0
        foreach($f in $bc7Archive){$tmp=Join-Path $build ('bc7-'+($idx++));StageZip $zip $f.entry $tmp $f.sha256;AddTracked $f.path $tmp $f.sha256}
        if(Test-Path -LiteralPath $bcCache -PathType Container){RunBC7 'check';RunBC7 'convert'}else{Write-Output 'BC7_03_TOOLS_STAGED: no native cached textures exist yet; converter and guard installed.'}
    }
    if($q3Ready){
        AddTracked $lock.quest3Compatibility.path (Child $PSScriptRoot $q3Payload) $q3Hash
        $hot='BepInEx/plugins/Quest3TriggerUI/Quest3TriggerUI.HotLoader.dll'
        $hs=Join-Path $build 'Quest3TriggerUI.HotLoader.dll'
        StageZip $zip ('VaMAcceleration/payload/'+$hot) $hs $lock.quest3Compatibility.hotLoaderSha256
        AddTracked $hot $hs $lock.quest3Compatibility.hotLoaderSha256
        foreach($d in $lock.quest3Data.files){$tmp=Join-Path $build ([IO.Path]::GetFileName($d.path));StageZip $q3Zip $d.path $tmp $d.sha256;AddTracked $d.path $tmp $d.sha256}
        Write-Output 'Q3_03 ordinary radial candidate; VR and advanced controls not certified.'
    }
    $state.status='installed';SaveState
    if(!$PreserveCore){RequireHash $core $coreTarget}else{RequireHash $core $state.coreBefore;RequireHash $monoPath $state.monoBefore};CheckFiles
    Write-Output 'OPTIMIZATION03_INSTALL_PASS baselineCandidate=1'
}catch{
    Write-Warning 'Install interrupted with a durable 03 transaction. Use Restore to recover only verified owned files.'
    throw
}finally{
    if($generationWork -and (Test-Path -LiteralPath $generationWork -PathType Container)){
        $resolved=(Resolve-Path -LiteralPath $generationWork).Path
        if($resolved -eq $generationWork -and $resolved.StartsWith($tempBase+'\VaMSuiteShader03-',[StringComparison]::OrdinalIgnoreCase) -and !$((Get-Item -LiteralPath $resolved -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){Remove-Item -LiteralPath $resolved -Force -Recurse}
    }
}




