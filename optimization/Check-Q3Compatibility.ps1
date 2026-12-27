param([Parameter(Mandatory=$true)][string]$GameRoot)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).Path
function ReportAssembly([string]$relative){
    $path=Join-Path $root $relative
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){Write-Output "RUNTIME_MISSING $relative"; return}
    try{
        $name=[Reflection.AssemblyName]::GetAssemblyName($path)
        Write-Output ("RUNTIME {0} {1}" -f $name.Name,$name.Version)
    } catch {Write-Output "RUNTIME_UNREADABLE $relative"}
}
ReportAssembly 'VaM_Data/Managed/mscorlib.dll'
ReportAssembly 'VaM_Data/Managed/System.Core.dll'
ReportAssembly 'BepInEx/core/0Harmony.dll'
$payload=Join-Path $root 'BepInEx/plugins/Quest3TriggerUI/Quest3TriggerUI.payload.dll.disabled'
if(Test-Path -LiteralPath $payload -PathType Leaf){
    Write-Output ('Q3_PAYLOAD_SHA256='+ (Get-FileHash -LiteralPath $payload -Algorithm SHA256).Hash)
} else {Write-Output 'Q3_PAYLOAD_MISSING'}
$dock=Join-Path $root 'BepInEx/config/Quest3TriggerUI.preset-dock.txt'
if(Test-Path -LiteralPath $dock -PathType Leaf){
    $lines=@(Get-Content -LiteralPath $dock -Encoding UTF8)
    $v2=$lines.Count -gt 0 -and $lines[0].Trim().TrimStart([char]0xFEFF) -eq '#v2'
    $person=@($lines|Where-Object {$_ -match '^0\|'})
    Write-Output ('Q3_DOCK v2={0} totalRows={1} personRows={2}' -f $v2,(@($lines|Where-Object {$_ -match '^\d+\|'}).Count),$person.Count)
} else {Write-Output 'Q3_DOCK_MISSING_OR_NOT_YET_CREATED'}
$appearance=Join-Path $root 'Custom/Atom/Person/Appearance'
if(Test-Path -LiteralPath $appearance -PathType Container){
    try{
        $presets=@(Get-ChildItem -LiteralPath $appearance -File -Filter '*.vap' -Recurse -ErrorAction Stop)
        $jpg=0
        foreach($f in $presets){if(Test-Path -LiteralPath ([IO.Path]::ChangeExtension($f.FullName,'.jpg')) -PathType Leaf){$jpg++}}
        Write-Output ('Q3_LOCAL_APPEARANCE presets={0} jpg={1}' -f $presets.Count,$jpg)
    } catch {Write-Output 'Q3_LOCAL_APPEARANCE scan incomplete'}
}
$log=Join-Path $root 'BepInEx/LogOutput.log'
if(Test-Path -LiteralPath $log -PathType Leaf){
    $lines=@(Get-Content -LiteralPath $log -Tail 5000 -ErrorAction Stop)
    foreach($pair in @(
        @{name='payload_ready_seen';pattern='Quest 3 full VR keyboard .* ready'},
        @{name='ace_dock_seen';pattern='\[ACE\] dock shell'},
        @{name='ace_fallback_seen';pattern='UIAssist clothing editor open failed'},
        @{name='runtime_error_seen';pattern='ReflectionTypeLoadException|InvalidProgramException|Invalid IL code|InvalidHarmonyPatchArgumentException'}
    )){
        $seen=@($lines | Where-Object {$_ -match $pair.pattern}).Count -gt 0
        Write-Output ('Q3_RECENT_LOG {0}={1}' -f $pair.name,$seen)
    }
    Write-Output 'Q3_RECENT_LOG is a bounded historical sample, not a live capability check.'
}
& (Join-Path $PSScriptRoot 'Check-OptionalDependencies.ps1') -GameRoot $root
