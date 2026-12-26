using System;using System.Linq;using System.Collections.Generic;using Mono.Cecil;using Mono.Cecil.Cil;
class VerifyFull {
 static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts){foreach(var t in ts){yield return t;foreach(var n in All(t.NestedTypes))yield return n;}}
 static string I(MethodBody b,Instruction i){if(i==null)return "end";return b.Instructions.IndexOf(i).ToString();}
 static string Signature(MethodDefinition m){if(!m.HasBody)return "";
 var b=m.Body;return string.Join("|",b.Instructions.Select(i=>i.OpCode.Code+":"+(i.Operand is Instruction?I(b,(Instruction)i.Operand):i.Operand is Instruction[]?string.Join(",",((Instruction[])i.Operand).Select(x=>I(b,x))):Convert.ToString(i.Operand))))+";"+string.Join("|",b.Variables.Select(v=>v.VariableType.FullName))+";"+string.Join("|",b.ExceptionHandlers.Select(h=>h.HandlerType+":"+I(b,h.TryStart)+":"+I(b,h.TryEnd)+":"+I(b,h.HandlerStart)+":"+I(b,h.HandlerEnd)+":"+I(b,h.FilterStart)+":"+h.CatchType));}
 static void Need(bool x,string note){if(!x)throw new Exception(note);}
 static bool Calls(MethodDefinition m,string type,string name){return m.HasBody&&m.Body.Instructions.Any(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).DeclaringType.Name==type && ((MethodReference)i.Operand).Name==name);}
 static int Main(string[] args){try{using(var a=AssemblyDefinition.ReadAssembly(args[0]))using(var b=AssemblyDefinition.ReadAssembly(args[1])){
 var old=All(a.MainModule.Types).SelectMany(t=>t.Methods).ToDictionary(x=>x.FullName);
 var newer=All(b.MainModule.Types).SelectMany(t=>t.Methods).ToDictionary(x=>x.FullName);
 var missing=old.Keys.Where(k=>!newer.ContainsKey(k)).ToArray();Need(missing.Length==0,"missing original methods");
 var changed=old.Keys.Where(k=>Signature(old[k])!=Signature(newer[k])).ToArray();
 foreach(var k in changed)Need(k.Contains("SceneQuickActions::OpenUiAssistClothingEditor(System.Boolean)")||k.Contains("Bc7MaterialProbe::")||k.Contains("BrowserAssistScanAccelerator::")||k.Contains("LiveSetCensus::")||k.Contains("LoadAttributionProbe::"),"unexpected change "+k);
 var types=All(b.MainModule.Types).ToArray();
 var p=types.Single(x=>x.Name=="PersonPresetActions");var label=p.Methods.Single(x=>x.Name=="Label");
 var labels=label.Body.Instructions.Where(x=>x.OpCode==OpCodes.Ldstr).Select(x=>(string)x.Operand).ToArray();
 foreach(var l in new[]{"换脸","换身","换头","换发型","换皮肤","换服装","叠加","叠加（无化妆）","化妆","换外观","外观＋服装"})Need(labels.Contains(l),"missing menu: "+l);
 var ui=types.Single(x=>x.Name=="UiAssistHudLink");
 Need(Calls(ui.Methods.Single(x=>x.Name=="EnsurePdPersonActions"),"PersonPresetActions","Label"),"actual UI missing labels");
 Need(Calls(ui.Methods.Single(x=>x.Name=="ApplyPdPersonAction"),"PersonPresetActions","Apply"),"actual UI missing actions");
 foreach(var n in new[]{"PersonUndo","SceneAppearanceMemory","SceneAppearanceStore","EmbodyInputOwner","LegacyPoseDock","PresetMorphSections","PersonPresetClothing"})Need(types.Any(t=>t.Name==n),"lost "+n);
 var q=types.Single(x=>x.Name=="SceneQuickActions").Methods.Single(x=>x.Name=="OpenUiAssistClothingEditor"&&x.Parameters.Count==1);
 Need(Calls(q,"UiAssistAceBinding","FindActive")&&Calls(q,"UiAssistAceBinding","RefreshIfReused")&&Calls(q,"UiAssistHudLink","RememberClothingEditor"),"ACE compatible route missing");
 Need(b.MainModule.Resources.Count==0,"unexpected embedded assets");Need(!b.MainModule.AssemblyReferences.Any(x=>x.Name.StartsWith("Quest3TriggerUI_payload_")),"stale assembly reference");
 // Verify branch targets after serialization; a malformed short branch is not a valid instruction target.
 foreach(var m in newer.Values.Where(x=>x.HasBody))foreach(var i in m.Body.Instructions){
 if(i.OpCode.OperandType==OperandType.InlineBrTarget||i.OpCode.OperandType==OperandType.ShortInlineBrTarget)Need(i.Operand is Instruction && m.Body.Instructions.Contains((Instruction)i.Operand),"invalid branch: "+m.FullName);
 if(i.OpCode.OperandType==OperandType.InlineSwitch)Need(((Instruction[])i.Operand).All(x=>m.Body.Instructions.Contains(x)),"invalid switch target");
 }
 Console.WriteLine("FULL_MENU_PASS labels=11 actual label/action bindings verified");Console.WriteLine("PRESERVATION_PASS baseMethods="+old.Count+" newMethods="+(newer.Count-old.Count)+" changed="+changed.Length+" unchanged="+(old.Count-changed.Length)+" removed=0");Console.WriteLine("ACE_ENTRY_PASS opening and refresh use capability binding; original clothing dock retained");Console.WriteLine("PORTABILITY_PASS branch targets valid; no embedded assets or stale payload references");return 0;
 }}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
