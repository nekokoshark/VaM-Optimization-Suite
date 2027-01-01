[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][Alias('Root')][string]$GameRoot,
    [ValidateSet('Check','Install','Restore')][string]$Action='Check',
    [string]$AccelerationZip,[ValidateSet('03','13')][string]$Version,[string]$Payload
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).ProviderPath.TrimEnd('\')
$profile=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'bootstrap-profile.json') -Raw|ConvertFrom-Json
$archiveSha='7cc671305d8dcdda069298b6f9456c3398150914ee4acd42de2213d2690d81a4'
$baseCecil='5b7e868ccf7e720a6179c7373581f0f4046003798b2eaca020be9a6cafd6b607'
$targetCecil='7ae470288fff4a402899c254d0a76cefef55877f5c54f96e83c797cc5bb6e2f6'
$paths=@('winhttp.dll','BepInEx/core/0Harmony.dll','BepInEx/core/0Harmony20.dll','BepInEx/core/BepInEx.dll','BepInEx/core/BepInEx.Harmony.dll','BepInEx/core/BepInEx.Preloader.dll','BepInEx/core/HarmonyXInterop.dll','BepInEx/core/Mono.Cecil.dll','BepInEx/core/Mono.Cecil.Mdb.dll','BepInEx/core/Mono.Cecil.Pdb.dll','BepInEx/core/Mono.Cecil.Rocks.dll','BepInEx/core/MonoMod.RuntimeDetour.dll','BepInEx/core/MonoMod.Utils.dll')
$licNames=@('BepInEx.txt','HarmonyX.txt','MonoCecil.txt','MonoMod.txt','UnityDoorstop.txt')
if($profile.version -ne '1.22.0.3' -or $profile.archiveSha256 -ne $archiveSha -or $profile.cecilOriginal -ne $baseCecil -or $profile.cecilTarget -ne $targetCecil -or $profile.files.'BepInEx/core/Mono.Cecil.dll' -ne $targetCecil -or @($profile.files.PSObject.Properties).Count -ne 13){throw 'Invalid 03 bootstrap profile.'}
$hashes=[ordered]@{}
foreach($n in $paths){
    $h=$profile.files.PSObject.Properties[$n].Value
    if($h -notmatch '^[a-fA-F0-9]{64}$'){throw "Missing lock for $n"}
    $hashes[$n]=$h
}
function Sha([string]$p){if(-not (Test-Path -LiteralPath $p -PathType Leaf)){throw "Missing $p"};(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
function RequireHash([string]$p,[string]$expected){$s=Sha $p;if($s -ne $expected){throw "Unknown SHA256 for $p ($s)"}}
function HashBytes([byte[]]$bytes){$s=[Security.Cryptography.SHA256]::Create();try{[BitConverter]::ToString($s.ComputeHash($bytes)).Replace('-','').ToLowerInvariant()}finally{$s.Dispose()}}
$exe=if($Version -eq '03'){'9f5959a81214322c8246d4915308bceb06ad23f9675b20b9e88b39e028a93bfd'}else{'80929e823d8db6d09406fe0674730ff86d272b0fde5ab1bf5c90ed1bd4a31727'}
$unity=if($Version -eq '03'){'29a6b8bc7f71da08556d4f8a35d257f90d09d0d83b9f28b7df5bef3b5efb534b'}else{'0d13b2b805782b22f22b92503ffeb8b7b819302f20b7bb590ea636b670ffa268'}
RequireHash (Join-Path $root 'VaM.exe') $exe
RequireHash (Join-Path $root 'UnityPlayer.dll') $unity
if($Action -eq 'Install'){& (Join-Path $PSScriptRoot 'Check-UiOnly.ps1') -Version $Version -GameRoot $root -Payload $Payload | Out-Host}
$cecil=Join-Path $root 'VaM_Data\Managed\Mono.Cecil.dll'
$meta=Join-Path $root 'VaMOptimizationSuite\ui-only-bootstrap'
$backup=Join-Path $meta 'Mono.Cecil.original.dll'
$receipt=Join-Path $meta 'receipt.json'
$configBytes=[Text.Encoding]::ASCII.GetBytes(('[UnityDoorstop]','enabled=true','targetAssembly=BepInEx\core\BepInEx.Preloader.dll','' -join [Environment]::NewLine))
$hashes['doorstop_config.ini']=HashBytes $configBytes
$tracked=Test-Path -LiteralPath $receipt -PathType Leaf
if($tracked){
    $r=Get-Content -LiteralPath $receipt -Raw|ConvertFrom-Json
    if($r.version -ne $gameVersion -or $r.archiveSha256 -ne $archiveSha -or $r.cecilOriginal -ne $baseCecil -or $r.cecilTarget -ne $targetCecil){throw 'Unknown bootstrap receipt.'}
    RequireHash $backup $baseCecil
}
$current=Sha $cecil
if($current -notin @($baseCecil,$targetCecil)){throw 'Unknown managed Mono.Cecil. Will not overwrite.'}
# Preserve mode can reuse a complete, exactly matching external loader without adopting ownership.
if($PreserveCore -and !$tracked -and $current -eq $targetCecil){
    $external=$true
    foreach($n in $hashes.Keys){
        $f=Join-Path $root $n
        if(!(Test-Path -LiteralPath $f -PathType Leaf) -or (Sha $f) -ne $hashes[$n]){$external=$false;break}
    }
    if($external){Write-Output ('PRESERVE_BOOTSTRAP_EXTERNAL_'+$Action+'_PASS existing loader retained, no ownership taken');exit 0}
}
$present=0
foreach($n in $hashes.Keys){
    $p=Join-Path $root $n
    if(Test-Path -LiteralPath $p){
        if(-not $tracked){throw "Pre-existing BepInEx/doorstop file without a suite bootstrap receipt: $n"}
        RequireHash $p $hashes[$n]
        $present++
    }
}
if(-not $tracked -and $current -ne $baseCecil){throw 'Pre-existing managed Cecil modification without a suite bootstrap receipt.'}
$state=if($present -eq 0 -and $current -eq $baseCecil){'Original'}elseif($present -eq $hashes.Count -and $current -eq $targetCecil){'Installed'}else{'Partial'}
if($Action -eq 'Check'){
    Write-Output "UI_BOOTSTRAP_CHECK state=$state files=$present/$($hashes.Count) cecil=$current tracked=$tracked"
    if($state -eq 'Partial'){exit 1};exit 0
}
if(($Action -eq 'Install' -and $state -eq 'Installed') -or ($Action -eq 'Restore' -and $state -eq 'Original')){
    Write-Output ('UI_BOOTSTRAP_'+$Action+'_PASS already-in-requested-state')
    exit 0
}
foreach($p in @(Get-Process -ErrorAction SilentlyContinue|Where-Object{$_.ProcessName -in @('VaM','VaMSteamVR')})){
    $exePath=$p.Path
    if(-not $exePath){throw "Cannot identify running VaM process $($p.Id); close before proceeding."}
    if([string]::Equals([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($exePath)).TrimEnd('\'),$root,[StringComparison]::OrdinalIgnoreCase)){throw 'Close this VaM instance before bootstrap changes.'}
}
function WriteNew([string]$dest,[byte[]]$bytes,[string]$expected){
    if((HashBytes $bytes) -ne $expected){throw "Unexpected source bytes for $dest"}
    if(Test-Path -LiteralPath $dest){RequireHash $dest $expected;return}
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($dest)) -Force|Out-Null
    $stage=$dest+'.'+[Guid]::NewGuid().ToString('N')+'.stage'
    try{[IO.File]::WriteAllBytes($stage,$bytes);RequireHash $stage $expected;[IO.File]::Move($stage,$dest);RequireHash $dest $expected}
    finally{if(Test-Path -LiteralPath $stage -PathType Leaf){Remove-Item -LiteralPath $stage -Force}}
}
function ReplaceCecil([byte[]]$bytes,[string]$before,[string]$after){
    if((HashBytes $bytes) -ne $after){throw 'Unknown Cecil replacement bytes.'}
    RequireHash $cecil $before
    $stage=$cecil+'.'+[Guid]::NewGuid().ToString('N')+'.stage';$displaced=$stage+'.displaced'
    try{[IO.File]::WriteAllBytes($stage,$bytes);RequireHash $stage $after;[IO.File]::Replace($stage,$cecil,$displaced);RequireHash $cecil $after}
    finally{foreach($p in @($stage,$displaced)){if(Test-Path -LiteralPath $p -PathType Leaf){Remove-Item -LiteralPath $p -Force}}}
}
if($Action -eq 'Install'){
    if(-not $AccelerationZip){throw 'Pass the locked public VaM_Load_Acceleration_1.8.26-r5.zip via -AccelerationZip.'}
    RequireHash $AccelerationZip $archiveSha
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $AccelerationZip).ProviderPath)
    function ReadEntry([string]$name){
        $entry=$zip.GetEntry($name);if(-not $entry){throw "Missing archive entry $name"}
        $stream=$entry.Open();$m=[IO.MemoryStream]::new()
        try{$stream.CopyTo($m);return ,$m.ToArray()}finally{$m.Dispose();$stream.Dispose()}
    }
    try{
        $bytes=@{}
        foreach($n in $paths){
            $bytes[$n]=ReadEntry ('VaMAcceleration/payload/'+$n)
            if((HashBytes $bytes[$n]) -ne $hashes[$n]){throw "Archive entry hash mismatch $n"}
        }
        $lic=@{};foreach($n in $licNames){$lic[$n]=ReadEntry ('VaMAcceleration/licenses/'+$n)}
        $notice=ReadEntry 'THIRD_PARTY_NOTICES.md'
        if(-not $tracked){
            New-Item -ItemType Directory -Path $meta -Force|Out-Null
            $orig=[IO.File]::ReadAllBytes($cecil)
            WriteNew $backup $orig $baseCecil
            $r=[ordered]@{version=$gameVersion;archiveSha256=$archiveSha;cecilOriginal=$baseCecil;cecilTarget=$targetCecil}
            $receiptBytes=[Text.Encoding]::UTF8.GetBytes(($r|ConvertTo-Json -Compress))
            WriteNew $receipt $receiptBytes (HashBytes $receiptBytes)
        }
        foreach($n in $licNames){WriteNew (Join-Path $meta ('licenses/'+$n)) $lic[$n] (HashBytes $lic[$n])}
        WriteNew (Join-Path $meta 'THIRD_PARTY_NOTICES.md') $notice (HashBytes $notice)
        foreach($n in $paths){WriteNew (Join-Path $root $n) $bytes[$n] $hashes[$n]}
        if($current -eq $baseCecil){ReplaceCecil $bytes['BepInEx/core/Mono.Cecil.dll'] $baseCecil $targetCecil}
        WriteNew (Join-Path $root 'doorstop_config.ini') $configBytes $hashes['doorstop_config.ini']
        RequireHash $backup $baseCecil;RequireHash $cecil $targetCecil
        foreach($n in $hashes.Keys){RequireHash (Join-Path $root $n) $hashes[$n]}
        Write-Output 'UI_BOOTSTRAP_Install_PASS genericLoader=13 config=1 managedCecil=1'
    }finally{$zip.Dispose()}
}else{
    if(-not $tracked){throw 'Missing bootstrap receipt.'}
    if($current -eq $targetCecil){ReplaceCecil ([IO.File]::ReadAllBytes($backup)) $targetCecil $baseCecil}
    foreach($n in @('doorstop_config.ini')+$paths){
        $p=Join-Path $root $n
        if(Test-Path -LiteralPath $p -PathType Leaf){RequireHash $p $hashes[$n];Remove-Item -LiteralPath $p -Force}
    }
    RequireHash $cecil $baseCecil
    Write-Output 'UI_BOOTSTRAP_Restore_PASS originalCecil=1 genericLoaderRemoved=13 configRemoved=1'
}
