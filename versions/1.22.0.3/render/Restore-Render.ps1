param([string]$VaMRoot)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Render-Common.ps1')
if(!$VaMRoot){$VaMRoot=Read-Host 'Enter full VaM root folder'}
$root=(Resolve-Path -LiteralPath $VaMRoot).Path;Test-TargetGame $root
if(Test-TargetRunning $root){throw 'Exit VaM first.'}
$tool=Join-Path $root 'tools\VaMSuiteRender';$journal=Join-Path $tool 'transaction.json'
if(!(Test-Path -LiteralPath $journal)){throw 'No Suite Render transaction found'}
$j=Get-Content -LiteralPath $journal -Raw|ConvertFrom-Json
if($j.gameVersion -ne '1.22.0.3'){throw 'Wrong render transaction version; use the matching installer.'}
# Verify each destination and backup first; never restore over user edits.
foreach($e in $j.files){
 $p=Get-SafeTarget $root $e.path
 if(Test-Path -LiteralPath $p){$cur=Get-FileDigest $p;if($cur -ne $e.after -and $cur -ne $e.before){throw "User-changed file: $p. Restore stopped."}}
 if($e.before){
  $copy=[IO.Path]::GetFullPath($e.backup)
  if(!$copy.StartsWith($tool+'\',[StringComparison]::OrdinalIgnoreCase) -or !(Test-ExactFile $copy $e.before)){throw 'Missing or invalid verified backup'}
 }
}
$files=@($j.files);[array]::Reverse($files)
foreach($e in $files){
 $p=Get-SafeTarget $root $e.path
 if($e.before){Copy-Item -LiteralPath $e.backup -Destination $p -Force;if(!(Test-ExactFile $p $e.before)){throw "Restore verify failed: $p"}}
 elseif(Test-ExactFile $p $e.after){Remove-Item -LiteralPath $p}
}
Move-Item -LiteralPath $journal -Destination (Join-Path $tool ('restored-'+[guid]::NewGuid().ToString('N')+'.json'))
Write-Host 'RESTORE PASS: only verified transaction files restored or removed; calibration, logs and unrelated files preserved.'
