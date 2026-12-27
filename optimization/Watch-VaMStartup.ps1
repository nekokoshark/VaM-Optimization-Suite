param(
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [ValidateRange(30,1800)][int]$DurationSeconds=300,
    [ValidateRange(0,600)][int]$WaitForStartSeconds=120
)
# Advisory, opt-in observation only. Never attaches a debugger, terminates a
# process, reads scene data, or changes VaM files/settings.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).Path.TrimEnd('\','/')
if(!(Test-Path -LiteralPath (Join-Path $root 'VaM.exe') -PathType Leaf)){throw 'Select the folder containing VaM.exe.'}
$names=@('VaM.exe','VaMSteamVR.exe','VaMOpenXR.exe')
function FindGame {
    @(Get-CimInstance Win32_Process -Filter "Name='VaM.exe' OR Name='VaMSteamVR.exe' OR Name='VaMOpenXR.exe'" -ErrorAction Stop | Where-Object {
        $_.ExecutablePath -and [IO.Path]::GetDirectoryName($_.ExecutablePath).TrimEnd('\','/') -ieq $root -and $_.Name -in $names
    })
}
function SnapshotLog {
    $log=Join-Path $root 'BepInEx/LogOutput.log'
    $item=Get-Item -LiteralPath $log -ErrorAction SilentlyContinue
    if(!$item){return 'missing'}
    return ('{0}:{1}' -f $item.Length,$item.LastWriteTimeUtc.Ticks)
}
$wait=[Diagnostics.Stopwatch]::StartNew()
Write-Output 'STARTUP_WATCH: start VaM normally if it is not running. No changes will be made.'
while($true){
    $game=@(FindGame)
    if($game.Count -gt 1){throw 'Multiple matching VaM processes; exit extras before observing.'}
    if($game.Count -eq 1){break}
    if($wait.Elapsed.TotalSeconds -ge $WaitForStartSeconds){Write-Output 'STARTUP_WATCH_NO_PROCESS';exit 0}
    Start-Sleep -Seconds 2
}
$pidWatch=[int]$game[0].ProcessId
$started=$game[0].CreationDate
$watch=[Diagnostics.Stopwatch]::StartNew()
$lastCpu=[decimal]$game[0].KernelModeTime+[decimal]$game[0].UserModeTime
$lastIo=[decimal]$game[0].ReadTransferCount+[decimal]$game[0].WriteTransferCount
$lastLog=SnapshotLog
$quiet=0.0;$lastAt=0.0;$next=15.0
Write-Output ('STARTUP_WATCH_PID={0} durationSeconds={1}' -f $pidWatch,$DurationSeconds)
while($watch.Elapsed.TotalSeconds -lt $DurationSeconds){
    Start-Sleep -Seconds 3
    $process=Get-CimInstance Win32_Process -Filter "ProcessId=$pidWatch" -ErrorAction Stop
    if(!$process -or $process.CreationDate -ne $started){Write-Output 'STARTUP_WATCH_PROCESS_EXITED';break}
    $now=$watch.Elapsed.TotalSeconds;$elapsed=$now-$lastAt;$lastAt=$now
    $cpu=[decimal]$process.KernelModeTime+[decimal]$process.UserModeTime
    $io=[decimal]$process.ReadTransferCount+[decimal]$process.WriteTransferCount
    $log=SnapshotLog
    $cpuMs=[Math]::Max(0,[double](($cpu-$lastCpu)/10000))
    $ioBytes=[Math]::Max(0,[double]($io-$lastIo))
    $logChanged=$lastLog -ne $log
    # Low CPU + no I/O + no log progress is only a clue, not deadlock proof.
    if(!$logChanged -and $ioBytes -eq 0 -and $cpuMs -lt (50*$elapsed)){$quiet+=$elapsed}else{$quiet=0;$next=15.0}
    if($quiet -ge $next){
        Write-Output ('STARTUP_WATCH_QUIET seconds={0:N0} cpuMs={1:N0} ioBytes={2:N0} logChanged={3}; possible wait or idle, not proof of a hang' -f $quiet,$cpuMs,$ioBytes,$logChanged)
        $next=if($next -lt 30){30.0}elseif($next -lt 60){60.0}else{$next+60.0}
    }
    $lastCpu=$cpu;$lastIo=$io;$lastLog=$log
}
Write-Output 'STARTUP_WATCH_FINISHED: no process or game state was changed.'
