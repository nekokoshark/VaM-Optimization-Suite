using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
class MergeIdleGc {
 static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
 static string Hash(string p){using(var f=File.OpenRead(p))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");}
 static TypeDefinition ByName(ModuleDefinition m,string n){var t=m.GetType(n); if(t==null)throw new Exception("Missing "+n);return t;}
 static MethodDefinition ResolveMethod(TypeDefinition t,MethodReference m){
  return t.Methods.Single(d=>d.Name==m.Name && d.ReturnType.FullName==m.ReturnType.FullName &&
   d.Parameters.Select(p=>p.ParameterType.FullName).SequenceEqual(m.Parameters.Select(p=>p.ParameterType.FullName)));
 }
 static void Main(string[] args){
  Need(args.Length==4,"usage input knownSHA donor output");
  Need(!File.Exists(args[3]),"output already exists");
  Need(Hash(args[0])==args[1].ToUpperInvariant(),"exact base hash differs");
  using(var m=ModuleDefinition.ReadModule(args[0]))using(var donor=ModuleDefinition.ReadModule(args[2])){
   var before=m.AssemblyReferences.Select(a=>a.FullName).OrderBy(s=>s).ToArray();
   var t=ByName(m,"Quest3TriggerUI.PresetSweepGate");var dt=ByName(donor,t.FullName);
   var ui=ByName(m,"VaM.Memory.UiBridge");
   var dm=dt.Methods.Single(x=>x.Name=="ShouldDeferInteractiveIdleGc");
   Need(!t.Methods.Any(x=>x.Name==dm.Name),"already patched");
   Need(!t.Fields.Any(x=>x.Name=="_idleInteractiveDeferAt"),"existing field");
   var field=new FieldDefinition("_idleInteractiveDeferAt",FieldAttributes.Private|FieldAttributes.Static,m.TypeSystem.Single);
   t.Fields.Add(field);
   var nm=new MethodDefinition(dm.Name,MethodAttributes.Private|MethodAttributes.Static|MethodAttributes.HideBySig,m.TypeSystem.Boolean);
   nm.Parameters.Add(new ParameterDefinition("now",ParameterAttributes.None,m.TypeSystem.Single));
   t.Methods.Add(nm);nm.Body.InitLocals=dm.Body.InitLocals;nm.Body.MaxStackSize=dm.Body.MaxStackSize;
   var vmap=new Dictionary<VariableDefinition,VariableDefinition>();foreach(var v in dm.Body.Variables){
    var n=new VariableDefinition(m.ImportReference(v.VariableType));vmap.Add(v,n);nm.Body.Variables.Add(n);
   }
   var map=new Dictionary<Instruction,Instruction>();
   foreach(var i in dm.Body.Instructions){var ni=Instruction.Create(OpCodes.Nop);ni.OpCode=i.OpCode;map.Add(i,ni);nm.Body.Instructions.Add(ni);}
   foreach(var i in dm.Body.Instructions) {
    object o=i.Operand;var ni=map[i];
    if(o is Instruction)ni.Operand=map[(Instruction)o];
    else if(o is Instruction[])ni.Operand=((Instruction[])o).Select(x=>map[x]).ToArray();
    else if(o is VariableDefinition)ni.Operand=vmap[(VariableDefinition)o];
    else if(o is ParameterDefinition)ni.Operand=nm.Parameters[((ParameterDefinition)o).Index];
    else if(o is MethodReference){
      var mr=(MethodReference)o;
      ni.Operand=mr.DeclaringType.FullName==t.FullName?ResolveMethod(t,mr):
        mr.DeclaringType.FullName==ui.FullName?ResolveMethod(ui,mr):m.ImportReference(mr);
    } else if(o is FieldReference){
      var fr=(FieldReference)o;
      ni.Operand=fr.DeclaringType.FullName==t.FullName? t.Fields.Single(f=>f.Name==fr.Name && f.FieldType.FullName==fr.FieldType.FullName):m.ImportReference(fr);
    } else if(o is TypeReference)ni.Operand=m.ImportReference((TypeReference)o);
    else ni.Operand=o;
   }
   foreach(var e in dm.Body.ExceptionHandlers){
    var h=new ExceptionHandler(e.HandlerType);
    h.TryStart=map[e.TryStart]; h.TryEnd=e.TryEnd==null?null:map[e.TryEnd];
    h.HandlerStart=map[e.HandlerStart]; h.HandlerEnd=e.HandlerEnd==null?null:map[e.HandlerEnd];
    h.FilterStart=e.FilterStart==null?null:map[e.FilterStart];
    if(e.CatchType!=null)h.CatchType=m.ImportReference(e.CatchType);
    nm.Body.ExceptionHandlers.Add(h);
   }
   var tick=t.Methods.Single(x=>x.Name=="Tick"&&x.Parameters.Count==0);
   var il=tick.Body.GetILProcessor();var ins=tick.Body.Instructions;
   var idle=ins.Single(x=>x.Operand is string && (string)x.Operand=="idle growth watchdog");
   Need(idle.Previous.OpCode==OpCodes.Brfalse_S||idle.Previous.OpCode==OpCodes.Brfalse,"idle guard shape");
   var guard=idle.Previous;var ret=(Instruction)guard.Operand;
   Need(ret.OpCode==OpCodes.Ret && idle.Next.Operand is MethodReference && ((MethodReference)idle.Next.Operand).Name=="RunGc","idle branch shape");
   Need(guard.Previous.Operand is MethodReference && ((MethodReference)guard.Previous.Operand).Name=="IdleGcDue","guard predecessor");
   Need(guard.Previous.Previous.OpCode==OpCodes.Ldloc_0 && tick.Body.Variables[0].VariableType.FullName=="System.Single","now local shape");
   // Only new path: normal optional idle GC (no pending sweep/GC).
   il.InsertBefore(idle,Instruction.Create(OpCodes.Ldloc_0));
   il.InsertBefore(idle,Instruction.Create(OpCodes.Call,nm));
   il.InsertBefore(idle,Instruction.Create(OpCodes.Brtrue,ret));
   // Enlarge Tick's existing short branch forms when writing.
   var expand=new Dictionary<OpCode,OpCode>{{OpCodes.Br_S,OpCodes.Br},{OpCodes.Brfalse_S,OpCodes.Brfalse},{OpCodes.Brtrue_S,OpCodes.Brtrue},{OpCodes.Beq_S,OpCodes.Beq},{OpCodes.Bge_S,OpCodes.Bge},{OpCodes.Bgt_S,OpCodes.Bgt},{OpCodes.Ble_S,OpCodes.Ble},{OpCodes.Blt_S,OpCodes.Blt},{OpCodes.Bne_Un_S,OpCodes.Bne_Un},{OpCodes.Bge_Un_S,OpCodes.Bge_Un},{OpCodes.Bgt_Un_S,OpCodes.Bgt_Un},{OpCodes.Ble_Un_S,OpCodes.Ble_Un},{OpCodes.Blt_Un_S,OpCodes.Blt_Un},{OpCodes.Leave_S,OpCodes.Leave}};
   foreach(var i in ins){OpCode op;if(expand.TryGetValue(i.OpCode,out op))i.OpCode=op;}
   Need(before.SequenceEqual(m.AssemblyReferences.Select(a=>a.FullName).OrderBy(s=>s)),"unexpected assembly ref");
   Need(nm.Body.Instructions.Where(i=>i.Operand is MemberReference).All(i=>((MemberReference)i.Operand).DeclaringType.Scope.Name!="IdleGcPolicyDonor.dll"),"unexpected donor ref");
   m.Write(args[3]);Console.WriteLine("MEMORY_GC_SELECTIVE_CANDIDATE "+Hash(args[3]));
  }
  using(var m=ModuleDefinition.ReadModule(args[3])){
   var p=ByName(m,"Quest3TriggerUI.PresetSweepGate");
   Need(p.Methods.Any(x=>x.Name=="ShouldDeferInteractiveIdleGc"),"write check");
   Console.WriteLine("WRITE_CHECK_PASS metadata reopened "+m.Assembly.FullName);
  }
 }
}
