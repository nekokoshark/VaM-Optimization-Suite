
using System;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;
class VerifyHead {
 static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> input){foreach(var t in input){yield return t;foreach(var n in Types(t.NestedTypes))yield return n;}}
 static string I(Instruction i){var p=i.Operand;
 if(p is Instruction)return ((Instruction)p).Offset.ToString();
 if(p is Instruction[])return string.Join(",",((Instruction[])p).Select(x=>x.Offset.ToString()).ToArray());
 if(p is VariableDefinition)return ((VariableDefinition)p).Index.ToString();
 if(p is ParameterDefinition)return ((ParameterDefinition)p).Index.ToString();
 if(p is MemberReference)return ((MemberReference)p).FullName;
 return p==null?"":p.ToString();}
 static string B(MethodDefinition m){
 if(!m.HasBody)return "";
 return string.Join("\n",m.Body.Instructions.Select(x=>x.OpCode+" "+I(x)).ToArray())+"\n"+
 string.Join(";",m.Body.ExceptionHandlers.Select(e=>e.HandlerType+":"+e.TryStart+":"+e.TryEnd+":"+e.HandlerStart+":"+e.HandlerEnd+":"+e.FilterStart+":"+e.CatchType).ToArray());
 }
 static void Require(bool b,string m){if(!b)throw new Exception(m);}
 static int Main(string[] args){
 try{
 using(var a=AssemblyDefinition.ReadAssembly(args[0]))using(var b=AssemblyDefinition.ReadAssembly(args[1])){
 var old=Types(a.MainModule.Types).SelectMany(t=>t.Methods).ToDictionary(m=>m.FullName);
 var now=Types(b.MainModule.Types).SelectMany(t=>t.Methods).ToDictionary(m=>m.FullName);
 var different=old.Keys.Where(k=>!now.ContainsKey(k)||B(old[k])!=B(now[k])).ToArray();
 Console.WriteLine("OLD_METHODS="+old.Count+" NEW_METHODS="+now.Count+" CHANGED="+string.Join(";",different));
 Require(different.Length==1&&different[0].Contains("::EnsurePdPersonOverlay()"),"unexpected method diff");
 var ar=a.MainModule.AssemblyReferences.Select(x=>x.FullName).OrderBy(x=>x).ToArray();
 var br=b.MainModule.AssemblyReferences.Select(x=>x.FullName).OrderBy(x=>x).ToArray();
 Require(ar.SequenceEqual(br),"assembly refs changed: "+string.Join(";",br.Except(ar).ToArray()));
 var ensure=now[different[0]];
 var calls=ensure.Body.Instructions.Where(x=>x.Operand is MethodReference).Select(x=>((MethodReference)x.Operand).Name).ToArray();
 Require(calls.Count(n=>n=="CreatePdOverlayButton")==2&&calls.Count(n=>n=="AddPdHeadChoice")==1,"existing button calls changed");
 var head=now.Values.Single(m=>m.Name=="ApplyPdHeadChoice");
 Require(head.Body.Instructions.Any(x=>x.Operand is MethodReference&&((MethodReference)x.Operand).DeclaringType.Name=="PresetHeadApply"&&((MethodReference)x.Operand).Name=="Apply"),"no head dispatch");
 var loader=now.Values.Single(m=>m.Name=="LoadHeadExtractedPreset");
 var l=loader.Body.Instructions.Where(x=>x.Operand is MethodReference).Select(x=>((MethodReference)x.Operand).DeclaringType.Name=="Action"?"Action."+((MethodReference)x.Operand).Name:((MethodReference)x.Operand).Name).ToArray();
 Require(Array.IndexOf(l,"GetPresetNameFromFilePath")<Array.IndexOf(l,"Action.Invoke")&&Array.IndexOf(l,"Action.Invoke")<Array.IndexOf(l,"CallPresetFileAction"),"head callback ordered after validation and before native hair dispatch");
 Console.WriteLine("PUBLIC_HEAD_IL_PASS original methods unchanged except 1 overlay; assembly references identical; action wired; hair dispatch ordered");
 }
 return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
