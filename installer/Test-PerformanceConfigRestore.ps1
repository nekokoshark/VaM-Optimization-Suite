param([Parameter(Mandatory=$true)][string]$FixtureRoot)
$ErrorActionPreference='Stop'
$fixture=[IO.Path]::GetFullPath($FixtureRoot)
if(Test-Path -LiteralPath $fixture){throw 'Use a new fixture directory'}
New-Item -ItemType Directory -Path $fixture | Out-Null
$script=Join-Path (Split-Path -Parent $PSScriptRoot) 'optimization/patches/upstream-installer/Install-Performance.ps1'
$cfg='BepInEx/config/vam.performance.unified.cfg'
$dll='BepInEx/plugins/Fixture.dll'
$encoding=New-Object Text.UTF8Encoding($false)
function Put([string]$p,[string]$content){
    New-Item -ItemType Directory -Path (Split-Path -Parent $p) -Force|Out-Null
    [IO.File]::WriteAllText($p,$content,$encoding)
}
function Hash([string]$p){
    if(Test-Path -LiteralPath $p -PathType Leaf){return (Get-FileHash -LiteralPath $p).Hash.ToLowerInvariant()}
    return $null
}
function Assert([bool]$ok,[string]$label){if(!$ok){throw "FAIL $label"}}
function Fixture([string]$name,[bool]$original,[string]$mode){
    $root=Join-Path $fixture $name
    $folder=Join-Path $root 'VaMPerformance/backups/20261201-v05'
    $config=Join-Path $root $cfg
    $binary=Join-Path $root $dll
    Put (Join-Path $root 'VaM.exe') 'fixture exe'
    Put (Join-Path $root 'UnityPlayer.dll') 'fixture unity'
    Put (Join-Path $root 'VaM_Data/Managed/Assembly-CSharp.dll') 'fixture assembly'
    Put $config 'initial installed config'
    Put $binary 'installed dll'
    $after=Hash $config;$bAfter=Hash $binary
    $originalConfig=Join-Path $folder ('files/'+$cfg)
    $originalDll=Join-Path $folder ('files/'+$dll)
    if($original){Put $originalConfig 'original user config'}
    Put $originalDll 'original dll'
    $before=Hash $originalConfig;$bBefore=Hash $originalDll
    $rows=@(
        [pscustomobject]@{path=$cfg;before=$before;after=$after;backup=('files/'+$cfg)},
        [pscustomobject]@{path=$dll;before=$bBefore;after=$bAfter;backup=('files/'+$dll)}
    )
    $state=Join-Path $folder 'state.json'
    Put $state ([pscustomobject]@{game=$root;packageVersion='0.7.70-r2';status='installed';entries=$rows}|ConvertTo-Json -Depth 8)
    switch($mode){
      'modified' {Put $config 'user changed settings'}
      'missing' {Move-Item -LiteralPath $config -Destination ($config+'.bak')}
      'unknownDll' {Put $config 'user changed settings';Put $binary 'unknown DLL'}
      'badBackup' {Put $config 'user changed settings';Put $originalConfig 'corrupted backup'}
      'interrupted' {Put $config 'user changed settings';Put $binary 'original dll'}
      'directory' {Remove-Item -LiteralPath $config;New-Item -ItemType Directory -Path $config|Out-Null}
    }
    [pscustomobject]@{root=$root;folder=$folder;config=$config;binary=$binary;before=$before;bBefore=$bBefore;current=Hash $config;bCurrent=Hash $binary;state=$state}
}
function Run($f,[string]$targetScript=$script,[string]$action='Restore'){
    $out=@(& "$env:windir/System32/WindowsPowerShell/v1.0/powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File $targetScript -Action $action -GameRoot $f.root -BackupPath $f.folder 2>&1)
    [pscustomobject]@{code=$LASTEXITCODE;text=($out -join [Environment]::NewLine)}
}
function CheckSaved($f,$result){
    $lines=@($result.text -split '[\r\n]+'|Where-Object {$_ -like 'RESTORE_USER_CONFIG_SAVED *'})
    Assert ($lines.Count -eq 1) ('saved marker '+$result.text)
    $saved=$lines[0].Substring('RESTORE_USER_CONFIG_SAVED '.Length)
    Assert ((Hash $saved) -eq $f.current) 'saved exact bytes'
    Assert ($result.text.Contains('RESTORE_USER_CONFIG_SHA256 '+$f.current)) 'saved SHA log'
    return $saved
}
foreach($original in @($false,$true)){
    $f=Fixture ("modified-"+$original) $original 'modified'
    $r=Run $f
    Assert ($r.code -eq 0) $r.text
    $saved=CheckSaved $f $r
    Assert ((Hash $f.config) -eq $f.before -and (Hash $f.binary) -eq $f.bBefore) 'restore exact pre-state'
    $again=Run $f
    Assert ($again.code -eq 0 -and $again.text.Contains('restored=0') -and !$again.text.Contains('RESTORE_USER_CONFIG_SAVED') -and (Hash $saved) -eq $f.current) 'idempotent restore'
    Write-Output "PASS modified original=$original, exact preservation + repeated restore"
}
foreach($mode in @('unknownDll','badBackup','directory')){
    $f=Fixture $mode $true $mode
    $beforeState=Hash $f.state
    $r=Run $f
    Assert ($r.code -ne 0 -and (Hash $f.state) -eq $beforeState -and (Hash $f.config) -eq $f.current -and (Hash $f.binary) -eq $f.bCurrent -and !(Test-Path -LiteralPath (Join-Path $f.folder 'user-config-backups'))) "blocked $mode"
    Write-Output "PASS $mode blocks before mutation"
}
foreach($original in @($false,$true)){
    $f=Fixture ("missing-"+$original) $original 'missing'
    $bak=Hash ($f.config+'.bak')
    $r=Run $f
    Assert ($r.code -eq 0 -and (Hash $f.config) -eq $f.before -and (Hash ($f.config+'.bak')) -eq $bak -and !(Test-Path -LiteralPath (Join-Path $f.folder 'user-config-backups'))) 'missing preserves renamed config'
    Write-Output "PASS renamed original=$original leaves .bak intact"
}
$f=Fixture 'interrupted' $true 'interrupted'
# Simulate a prior interrupted attempt that already made a verified uniquely named preservation copy.
$old=Join-Path $f.folder 'user-config-backups/prior-interrupted.cfg'
Put $old 'user changed settings'
$r=Run $f
Assert ($r.code -eq 0 -and (Hash $old) -eq $f.current) 'retry preserves previous copy'
$saved=CheckSaved $f $r
Assert ($saved -ne $old -and (Hash $f.binary) -eq $f.bBefore -and (Hash $f.config) -eq $f.before) 'interrupted retry done'
Write-Output 'PASS interrupted retry records separate exact copy'
# Reinstall through the unmodified Install entry using a fake pinned payload and fixture-only compatibility script.
$package=Join-Path $fixture 'package';$scripts=Join-Path $package 'scripts'
New-Item -ItemType Directory -Path $scripts -Force|Out-Null
$installer=Join-Path $scripts 'Install-Performance.ps1';Copy-Item -LiteralPath $script -Destination $installer
Put (Join-Path $scripts 'Test-Compatibility.ps1') 'param([string]$GameRoot); exit 0'
$payload=Join-Path $package 'VaMPerformance/payload'
Put (Join-Path $payload $cfg) 'initial installed config'
Put (Join-Path $payload $dll) 'installed dll'
$manifest=[pscustomobject]@{packageVersion='fixture';unityPlayerSha256=(Hash (Join-Path $f.root 'UnityPlayer.dll'));files=@(
   [pscustomobject]@{path=$cfg;sha256=(Hash (Join-Path $payload $cfg));preserveExisting=$false},
   [pscustomobject]@{path=$dll;sha256=(Hash (Join-Path $payload $dll));preserveExisting=$false})}
Put (Join-Path $package 'VaMPerformance/payload.json') ($manifest|ConvertTo-Json -Depth 8)
$r=Run $f $installer 'Install'
Assert ($r.code -eq 0 -and $r.text.Contains('INSTALL_PASS') -and (Hash $f.config) -eq (Hash (Join-Path $payload $cfg)) -and (Hash $saved) -eq $f.current) ('reinstall '+$r.text)
Write-Output 'PASS reinstall works and preservation copy remains'
$again=Run $f
Assert ($again.code -ne 0) 'restored older transaction cannot overwrite new install'
Write-Output 'PASS prior transaction cannot overwrite reinstall'
$f=Fixture 'reparse-parent' $true 'modified'
$dir=Split-Path -Parent $f.config
$target=Join-Path $fixture 'reparse-parent-original'
Move-Item -LiteralPath $dir -Destination $target
New-Item -ItemType Junction -Path $dir -Target $target | Out-Null
$r=Run $f
Assert ($r.code -ne 0 -and $r.text.Contains('TARGET_NOT_REGULAR_FILE') -and (Hash $f.config) -eq $f.current -and (Hash $f.binary) -eq $f.bCurrent -and !(Test-Path -LiteralPath (Join-Path $f.folder 'user-config-backups'))) 'reparse parent blocked'
Write-Output 'PASS reparse config ancestor blocked'
$f=Fixture 'reparse-save' $true 'modified'
$other=Join-Path $fixture 'reparse-save-target'
New-Item -ItemType Directory -Path $other | Out-Null
New-Item -ItemType Junction -Path (Join-Path $f.folder 'user-config-backups') -Target $other | Out-Null
$r=Run $f
Assert ($r.code -ne 0 -and $r.text.Contains('TARGET_NOT_REGULAR_FILE') -and (Hash $f.config) -eq $f.current -and (Hash $f.binary) -eq $f.bCurrent -and @(Get-ChildItem -LiteralPath $other).Count -eq 0) 'reparse save directory blocked'
Write-Output 'PASS reparse preservation directory blocked'
Write-Output 'PERFORMANCE_CONFIG_RESTORE_FIXTURE_PASS'