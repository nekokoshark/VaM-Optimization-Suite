param(
 [Parameter(Mandatory=$true)][string]$OfficialAssembly,
 [Parameter(Mandatory=$true)][string]$OutputAssembly,
 [Parameter(Mandatory=$true)][string]$CecilPath
)
$ErrorActionPreference='Stop'
$expected='6817470F0F82D668461FBA2E58CE2A954AB5AE68F0F9DA693330AB2CB50FE6BB'
$src=[IO.Path]::GetFullPath($OfficialAssembly)
$dst=[IO.Path]::GetFullPath($OutputAssembly)
if($src -eq $dst -or [IO.File]::Exists($dst)){throw 'Use an unused output path, never overwrite an official/game file.'}
if((Get-FileHash -LiteralPath $src -Algorithm SHA256).Hash -ne $expected){throw 'Unexpected official 1.22.0.3 assembly hash.'}
[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($CecilPath))|Out-Null
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new();$resolver.AddSearchDirectory([IO.Path]::GetDirectoryName($src));$rp=[Mono.Cecil.ReaderParameters]::new();$rp.AssemblyResolver=$resolver
$a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($src,$rp)
$m=$a.MainModule
$sc=$m.Types|Where-Object Name -eq 'SuperController'
$hair=$m.GetTypes()|Where-Object FullName -eq 'GPUTools.Hair.Scripts.Runtime.Render.HairRender'
$target=$sc.Methods|Where-Object { $_.FullName -eq 'System.Collections.IEnumerator SuperController::AddAtomByType(System.String,System.String,System.Boolean,System.Boolean,System.Boolean)' }
if(!$sc -or !$hair -or !$target -or @($target).Count -ne 1){throw 'Official source contract missing.'}
if(@($sc.Methods|Where-Object {$_.Name -eq 'AddAtomByType' -and $_.Parameters.Count -eq 2}).Count -or @($hair.Methods|Where-Object Name -eq 'Update').Count){throw 'Bridge already present or ambiguous.'}
for($i=2;$i -lt 5;$i++){if(!$target.Parameters[$i].HasConstant -or $target.Parameters[$i].Constant -ne $false){throw 'Native default mismatch.'}}
$wrap=[Mono.Cecil.MethodDefinition]::new('AddAtomByType',([Mono.Cecil.MethodAttributes]([int][Mono.Cecil.MethodAttributes]::Public -bor [int][Mono.Cecil.MethodAttributes]::HideBySig)),$target.ReturnType)
$wrap.Parameters.Add([Mono.Cecil.ParameterDefinition]::new('type',[Mono.Cecil.ParameterAttributes]::None,$m.TypeSystem.String))
$wrap.Parameters.Add([Mono.Cecil.ParameterDefinition]::new('useuid',[Mono.Cecil.ParameterAttributes]::None,$m.TypeSystem.String))
$p=$wrap.Body.GetILProcessor()
foreach($op in 'Ldarg_0','Ldarg_1','Ldarg_2','Ldc_I4_0','Ldc_I4_0','Ldc_I4_0'){$p.Emit([Mono.Cecil.Cil.OpCodes]::$op)}
$p.Emit([Mono.Cecil.Cil.OpCodes]::Call,$target)
$p.Emit([Mono.Cecil.Cil.OpCodes]::Ret)
$sc.Methods.Add($wrap)
# A real Unity MonoBehaviour message entry point: the established 13
# implementation is intentionally a ret body, and ResidentHairAA/HairInterior
# Harmony postfixes perform per-frame tracking on this exact Unity event.
# Do not move it to Dispatch, which changes callback frequency/visibility.
$update=[Mono.Cecil.MethodDefinition]::new('Update',([Mono.Cecil.MethodAttributes]([int][Mono.Cecil.MethodAttributes]::Private -bor [int][Mono.Cecil.MethodAttributes]::HideBySig)),$m.TypeSystem.Void)
$update.Body.GetILProcessor().Emit([Mono.Cecil.Cil.OpCodes]::Ret)
$hair.Methods.Add($update)
$a.Write($dst)
$a.Dispose()
# Re-read source and candidate. Ensure the only semantic IL additions are the
# two new methods, with unchanged existing methods/fields and assembly ID.
$orig=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($src)
$cand=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($dst)
if($orig.Name.FullName -ne $cand.Name.FullName -or $orig.MainModule.Mvid -ne $cand.MainModule.Mvid){throw 'Identity mismatch'}
$origMethods=@{};$candMethods=@{};$origFields=@{};$candFields=@{}
function MethodRecord($md){
 if(!$md.HasBody){return $md.Attributes.ToString()+'/'+$md.ImplAttributes.ToString()+'/nobody'}
 $instructions=($md.Body.Instructions|ForEach-Object ToString)-join "`n"
 $locals=($md.Body.Variables|ForEach-Object {$_.VariableType.FullName})-join ';'
 $eh=($md.Body.ExceptionHandlers|ForEach-Object {"$($_.HandlerType):$($_.TryStart.Offset)-$($_.TryEnd.Offset):$($_.HandlerStart.Offset)-$($_.HandlerEnd.Offset):$($_.FilterStart.Offset):$($_.CatchType.FullName)"})-join ';'
 return ($md.Attributes.ToString()+'/'+$md.ImplAttributes.ToString()+'/'+$md.Body.InitLocals+'/'+$locals+'/'+$eh+'/'+$instructions)
}
foreach($t in $orig.MainModule.GetTypes()){foreach($md in $t.Methods){$origMethods[$md.FullName]=MethodRecord $md};foreach($f in $t.Fields){$origFields[$f.FullName]=$f.Attributes.ToString()}}
foreach($t in $cand.MainModule.GetTypes()){foreach($md in $t.Methods){$candMethods[$md.FullName]=MethodRecord $md};foreach($f in $t.Fields){$candFields[$f.FullName]=$f.Attributes.ToString()}}
foreach($k in $origMethods.Keys){if(!$candMethods.ContainsKey($k) -or $candMethods[$k] -cne $origMethods[$k]){throw "Original method changed: $k"}}
foreach($k in $origFields.Keys){if(!$candFields.ContainsKey($k) -or $candFields[$k] -cne $origFields[$k]){throw "Original field changed: $k"}}
$extra=@($candMethods.Keys|Where-Object {!$origMethods.ContainsKey($_)}|Sort-Object)
if($extra.Count -ne 2 -or $candFields.Count -ne $origFields.Count){throw 'Unexpected member additions'}
if($extra -notcontains 'System.Collections.IEnumerator SuperController::AddAtomByType(System.String,System.String)' -or $extra -notcontains 'System.Void GPUTools.Hair.Scripts.Runtime.Render.HairRender::Update()'){throw 'Unexpected bridge methods'}
if((Get-FileHash -LiteralPath $src -Algorithm SHA256).Hash -ne $expected){throw 'Source modified'}
[pscustomobject]@{
 Status='PASS';OfficialSha256=$expected;CandidateSha256=(Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash;
 ExistingMethodsUnchanged=$origMethods.Count;ExistingFieldsUnchanged=$origFields.Count;AddedMethods=$extra;
 AssemblyIdentity=$cand.Name.FullName;Mvid=$cand.MainModule.Mvid.ToString()
}|ConvertTo-Json -Depth 4
$orig.Dispose();$cand.Dispose()


