param([ValidateSet('03','13')][string]$Version,[Parameter(Mandatory=$true)][string]$GameRoot,[Parameter(Mandatory=$true)][string]$Payload)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GameRoot).ProviderPath
function Hash([string]$p){if(!(Test-Path -LiteralPath $p -PathType Leaf)){throw "Missing file: $p"};(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash}
$exeExpected=if($Version -eq '03'){'9F5959A81214322C8246D4915308BCEB06AD23F9675B20B9E88B39E028A93BFD'}else{'80929E823D8DB6D09406FE0674730FF86D272B0FDE5AB1BF5C90ED1BD4A31727'}
$unityExpected=if($Version -eq '03'){'29A6B8BC7F71DA08556D4F8A35D257F90D09D0D83B9F28B7DF5BEF3B5EFB534B'}else{'0D13B2B805782B22F22B92503FFEB8B7B819302F20B7BB590EA636B670FFA268'}
if((Hash (Join-Path $root 'VaM.exe')) -ne $exeExpected -or (Hash (Join-Path $root 'UnityPlayer.dll')) -ne $unityExpected){throw 'Wrong VaM version / Unity build.'}
$mono=Join-Path $root 'Mono/EmbedRuntime/mono.dll';$core=Join-Path $root 'VaM_Data/Managed/Assembly-CSharp.dll'
[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'MonoExportContract.dll'))|Out-Null
$expected=Get-Content (Join-Path $PSScriptRoot 'mono-required-exports.json') -Raw|ConvertFrom-Json
$exports=[MonoExportContract]::Read($mono);$missing=@($expected|Where-Object {$_ -cnotin $exports})
if($missing.Count){throw "Mono runtime missing required original exports: $($missing -join ', ')"} 
Write-Host "UI_MONO_EXPORT_CHECK_PASS exports=$($exports.Count) original=$($expected.Count); runtime not yet proven"
[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'Mono.Cecil.dll'))|Out-Null
[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PreserveTypeContract.dll'))|Out-Null
$a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($core);$b=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($Payload)
try{
 if($a.Name.Name -ne 'Assembly-CSharp'){throw 'Unexpected core assembly identity'}
 $types=@{};$members=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
 foreach($t in $a.MainModule.GetTypes()){$types[$t.FullName]=$t;foreach($m in $t.Methods){$members.Add($m.FullName)|Out-Null};foreach($f in $t.Fields){$members.Add($f.FullName)|Out-Null}}
 $refs=@($b.MainModule.GetMemberReferences()|Where-Object {$_.DeclaringType.Scope.Name -eq 'Assembly-CSharp'})
 $unknown=@()
 foreach($x in $refs){if($members.Contains($x.FullName)){continue}
  if($x.DeclaringType.IsGenericInstance){
   $t=$types[$x.DeclaringType.GetElementType().FullName]
   if($x -is [Mono.Cecil.MethodReference] -and $t){
    $name=$x.FullName.Replace($x.DeclaringType.FullName,$t.FullName)
    if($members.Contains($name)){continue}
   }
  }
  $unknown+=$x.FullName
 }
 if($unknown.Count){throw "UI core contract missing $($unknown.Count) member(s): $($unknown|Select-Object -First 5)"}
 $contracts=Get-Content (Join-Path $PSScriptRoot 'head-contracts.json') -Raw|ConvertFrom-Json
 $head=$true
 foreach($prop in $contracts.$Version.PSObject.Properties){
  $t=$types[$prop.Name]
  if(!$t -or ([VaM.Memory.PreserveTypeContract]::Digest($t) -notin @($prop.Value))){$head=$false;Write-Host "UI_HEAD_CONTRACT_MISMATCH $($prop.Name)"}
 }
 Write-Host "UI_CORE_API_CHECK_PASS references=$($refs.Count) headAllowed=$head"
 [pscustomobject]@{coreSha=(Hash $core);monoSha=(Hash $mono);headAllowed=$head}
}finally{$a.Dispose();$b.Dispose()}
