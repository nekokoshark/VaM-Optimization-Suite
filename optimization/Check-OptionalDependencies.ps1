param([Parameter(Mandatory=$true)][string]$GameRoot)
# Advisory only: never activate, download, or edit third-party plugins/configuration.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).Path
$packages=Join-Path $root 'AddonPackages'
$ui=@()
$catalog=@()
$partial=$false
if(Test-Path -LiteralPath $packages -PathType Container){
    $dirs=New-Object 'System.Collections.Generic.Stack[string]'
    $dirs.Push($packages)
    while($dirs.Count -gt 0){
        $dir=$dirs.Pop()
        try{
            foreach($f in @(Get-ChildItem -LiteralPath $dir -File -Filter 'JayJayWon.*.var' -ErrorAction Stop)){
                if($f.Name -match '^JayJayWon\.UIAssist(?:\([^)]*\))?\.\d+\.var$'){
                    if(Test-Path -LiteralPath $f.FullName -PathType Leaf){$ui+=$f.Name}
                } elseif($f.Name -match '^JayJayWon\.AtomStorablesCatalogue\.\d+\.var$'){
                    if(Test-Path -LiteralPath $f.FullName -PathType Leaf){$catalog+=$f.Name}
                }
            }
            foreach($d in @(Get-ChildItem -LiteralPath $dir -Directory -ErrorAction Stop)){
                if($d.Attributes -band [IO.FileAttributes]::ReparsePoint){$partial=$true;continue}
                $dirs.Push($d.FullName)
            }
        } catch {
            $partial=$true
        }
    }
} else {$partial=$true}
$ui=@($ui|Sort-Object -Unique)
$catalog=@($catalog|Sort-Object -Unique)
if($ui.Count){Write-Output ('OPTIONAL_UIASSIST_PRESENT: '+($ui -join ', '))}
else{Write-Output 'OPTIONAL_UIASSIST_NOT_FOUND: ACE requires a legally installed UIAssist version that provides ACE.'}
if($catalog.Count){Write-Output ('OPTIONAL_ATOM_CATALOGUE_PRESENT: '+($catalog -join ', '))}
else{Write-Output 'OPTIONAL_ATOM_CATALOGUE_NOT_FOUND: Check the dependencies of your UIAssist package.'}
if($partial){Write-Output 'OPTIONAL_DEPENDENCY_SCAN_PARTIAL: linked or unreadable folders were not traversed; results may be incomplete.'}
Write-Output 'OPTIONAL_UIASSIST_SETUP: Add UIAssist.cslist via VaM Session Plugins / Add Plugin, then enable it. Package presence cannot prove the plugin is active or provides ACE; unsupported versions use native Clothing.'

Write-Output "HAIR_DEPENDENCIES: Sally.OnePassHair.4 (CC0) = Hair / One Pass Hair; included in Performance install."
Write-Output "HAIR_DEPENDENCIES: DreamVAM HairMagic 2 (CC BY-SA) = Hair / Hair Magic; adapted host, source and attribution included; no separate VAR required."
