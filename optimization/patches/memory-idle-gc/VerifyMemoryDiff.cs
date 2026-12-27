using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Security.Cryptography;using Mono.Cecil;using Mono.Cecil.Cil;
class VerifyMemoryDiff {
 static void Need(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static IEnumerable<TypeDefinition> Flatten(IEnumerable<TypeDefinition> types){foreach(var t in types){yield return t;foreach(var n in Flatten(t.NestedTypes))yield return n;}}
 static string Operand(MethodDefinition m,object o) {
  if(o==null)return "";
  if(o is Instruction)return "target:"+m.Body.Instructions.IndexOf((Instruction)o);
  if(o is Instruction[])return string.Join(",",((Instruction[])o).Select(i=>m.Body.Instructions.IndexOf(i).ToString()).ToArray());
  if(o is VariableDefinition)return "local:"+((VariableDefinition)o).Index;
  if(o is ParameterDefinition)return "param:"+((ParameterDefinition)o).Index;
  if(o is MemberReference){var a=(MemberReference)o;return a.FullName;}
  return o.ToString();
 }
 static string MethodCode(MethodDefinition m){
  if(!m.HasBody)return "";
  var b=m.Body;
  return string.Join("\n",b.Instructions.Select(i=>i.OpCode.Code+":"+Operand(m,i.Operand)).ToArray())+"\n"+
   string.Join(",",b.Variables.Select(v=>v.VariableType.FullName).ToArray())+"\n"+
   string.Join(";",b.ExceptionHandlers.Select(e=>e.HandlerType+":"+Operand(m,e.TryStart)+":"+Operand(m,e.TryEnd)+":"+Operand(m,e.HandlerStart)+":"+Operand(m,e.HandlerEnd)+":"+Operand(m,e.FilterStart)+":"+((e.CatchType==null)?"":e.CatchType.FullName)).ToArray());
 }
 static string ResourceHash(Resource r){var e=r as EmbeddedResource;if(e==null)return r.ToString();using(var h=SHA256.Create())using(var s=e.GetResourceStream())return BitConverter.ToString(h.ComputeHash(s));}
 static void Main(string[] args){
  using(var a=ModuleDefinition.ReadModule(args[0]))using(var b=ModuleDefinition.ReadModule(args[1])){
   var ma=Flatten(a.Types).SelectMany(t=>t.Methods).ToDictionary(m=>m.FullName);
   var mb=Flatten(b.Types).SelectMany(t=>t.Methods).ToDictionary(m=>m.FullName);
   string tick="System.Void Quest3TriggerUI.PresetSweepGate::Tick()",helper="System.Boolean Quest3TriggerUI.PresetSweepGate::ShouldDeferInteractiveIdleGc(System.Single)";
   Need(mb.Count==ma.Count+1&&mb.ContainsKey(helper),"method count");
   var changed=new List<string>();
   foreach(var p in ma){Need(mb.ContainsKey(p.Key),"missing method "+p.Key);if(MethodCode(p.Value)!=MethodCode(mb[p.Key]))changed.Add(p.Key);}
   Need(changed.Count==1&&changed[0]==tick,"changed methods "+string.Join(",",changed.ToArray()));
   Need(a.AssemblyReferences.Select(x=>x.FullName).SequenceEqual(b.AssemblyReferences.Select(x=>x.FullName)),"assembly references changed");
   Need(a.Resources.Count==b.Resources.Count,"resources count");
   foreach(var r in a.Resources){var s=b.Resources.Single(x=>x.Name==r.Name);Need(ResourceHash(r)==ResourceHash(s),"resource hash changed");}
   Need(a.Assembly.FullName==b.Assembly.FullName,"assembly identity changed");
   Console.WriteLine("PASS unchanged existing methods="+(ma.Count-1)+", Tick only + new helper; all resources and assembly refs unchanged, original assembly identity retained");
  }
 }
}
