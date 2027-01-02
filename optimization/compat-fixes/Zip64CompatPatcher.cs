using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MA=Mono.Cecil.MethodAttributes;
using PI=Mono.Cecil.ParameterAttributes;

// BepInEx preloader contract. Patches the in-memory AssemblyDefinition only;
// no original ZIP DLL/file writes, no reference to the live SharpZipLib types.
public static class Zip64CompatPatcher {
 public static IEnumerable<string> TargetDLLs { get { return new[]{"ICSharpCode.SharpZipLib.dll"}; } }
 const string Identity="ICSharpCode.SharpZipLib, Version=0.86.0.518, Culture=neutral, PublicKeyToken=1b03e6acf1164f73";
 const string Mvid="8e8fa28d-216a-43ec-8dcb-2258d1f7bf00";
 const string Fingerprint="C04893E8A7631E2259A50A90278045744590FD9EC2C2A9ECE7918F4420C620FF";
 const string GuardMethodName="Aery_CertifiedRedundantZip64";
 static string Sha(string x){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(x))).Replace("-","");}
 static TypeReference Primitive(ModuleDefinition m,TypeReference t){
  switch(t.FullName){case "System.Boolean":return m.TypeSystem.Boolean;case "System.Int16":return m.TypeSystem.Int16;case "System.Int32":return m.TypeSystem.Int32;case "System.UInt32":return m.TypeSystem.UInt32;case "System.Int64":return m.TypeSystem.Int64;case "System.UInt64":return m.TypeSystem.UInt64;case "System.Byte":return m.TypeSystem.Byte;case "System.Byte[]":return new ArrayType(m.TypeSystem.Byte);default:throw new InvalidOperationException("Unexpected donor type "+t.FullName);}
 }
 static MethodDefinition CloneGuard(ModuleDefinition m,TypeDefinition zip){
  using(var stream=typeof(Zip64CompatPatcher).Assembly.GetManifestResourceStream("Zip64Guard.dll")){
   if(stream==null)throw new InvalidOperationException("Missing embedded guard");
   using(var donor=AssemblyDefinition.ReadAssembly(stream)){
    var src=donor.MainModule.GetType("Zip64Guard").Methods.Single(x=>x.Name=="CanRetain32");
    if(src.Body.HasExceptionHandlers)throw new InvalidOperationException("Unexpected donor handlers");
    var dst=new MethodDefinition(GuardMethodName,MA.Private|MA.Static|MA.HideBySig,Primitive(m,src.ReturnType));
    foreach(var p in src.Parameters)dst.Parameters.Add(new ParameterDefinition(p.Name,PI.None,Primitive(m,p.ParameterType)));
    dst.Body.InitLocals=src.Body.InitLocals;dst.Body.MaxStackSize=src.Body.MaxStackSize;
    foreach(var v in src.Body.Variables)dst.Body.Variables.Add(new VariableDefinition(Primitive(m,v.VariableType)));
    var map=new Dictionary<Instruction,Instruction>();
    foreach(var srcI in src.Body.Instructions){var d=Instruction.Create(OpCodes.Nop);d.OpCode=srcI.OpCode;map.Add(srcI,d);dst.Body.Instructions.Add(d);}
    foreach(var srcI in src.Body.Instructions){var d=map[srcI];object x=srcI.Operand;
     if(x is Instruction)d.Operand=map[(Instruction)x];else if(x is ParameterDefinition)d.Operand=dst.Parameters[((ParameterDefinition)x).Index];
     else if(x is VariableDefinition)d.Operand=dst.Body.Variables[((VariableDefinition)x).Index];
     else if(x==null||x is int||x is long||x is sbyte||x is byte||x is float||x is double)d.Operand=x;
     else throw new InvalidOperationException("Unexpected donor operand "+x.GetType().FullName);
    }
    return dst;
   }
  }
 }
 static MethodDefinition Getter(TypeDefinition t,string name){return t.Methods.Single(x=>x.Name=="get_"+name&&x.Parameters.Count==0);}
 public static void Patch(AssemblyDefinition a){
  if(a==null||a.Name.FullName!=Identity||a.MainModule.Mvid.ToString()!=Mvid)throw new InvalidOperationException("Unknown ZIP library identity; unchanged");
  ModuleDefinition m=a.MainModule;var z=m.GetType("ICSharpCode.SharpZipLib.Zip.ZipFile");var e=m.GetType("ICSharpCode.SharpZipLib.Zip.ZipEntry");
  var t=z.Methods.Single(x=>x.Name=="TestLocalHeader");var body=t.Body;
  if(z.Methods.Any(x=>x.Name==GuardMethodName))throw new InvalidOperationException("ZIP compatibility already present");
  if(Sha(string.Join("\n",body.Instructions.Select(x=>x.ToString()).ToArray()))!=Fingerprint)throw new InvalidOperationException("Unknown TestLocalHeader body; unchanged");
  Instruction at=body.Instructions.Single(x=>x.Offset==0x00ff),after=body.Instructions.Single(x=>x.Offset==0x0168);
  var v=body.Variables;
  var guard=CloneGuard(m,z);
  // All operands are checked before modifying the target. This branch enters
  // the original continuation normally used by a non-descriptor ZIP64 entry.
  var insert=new[]{Instruction.Create(OpCodes.Ldloc,v[2]),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Callvirt,Getter(e,"Version")),
   Instruction.Create(OpCodes.Ldloc,v[3]),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Callvirt,Getter(e,"Flags")),
   Instruction.Create(OpCodes.Ldloc,v[4]),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Callvirt,Getter(e,"CompressionMethod")),
   Instruction.Create(OpCodes.Ldloc,v[7]),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Callvirt,Getter(e,"Crc")),
   Instruction.Create(OpCodes.Ldloc,v[8]),Instruction.Create(OpCodes.Ldloc,v[9]),
   Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Callvirt,Getter(e,"CompressedSize")),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Callvirt,Getter(e,"Size")),
   Instruction.Create(OpCodes.Ldloc,v[13]),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Callvirt,Getter(e,"ExtraData")),
   Instruction.Create(OpCodes.Call,guard),Instruction.Create(OpCodes.Brtrue,after)};
  var previous=at.Previous;if(previous.OpCode!=OpCodes.Brfalse_S || !ReferenceEquals(previous.Operand,body.Instructions.Single(x=>x.Offset==0x014c)))throw new InvalidOperationException("Unknown ZIP64 branch");
  // Existing short branch crossing inserted block grows past a signed byte.
  // Expand only this one instruction; all others, including original throw/CRC
  // paths and exception handler structure, are left unchanged.
  previous.OpCode=OpCodes.Brfalse;
  var il=body.GetILProcessor();z.Methods.Add(guard);foreach(var ins in insert)il.InsertBefore(at,ins);
  body.MaxStackSize=Math.Max(body.MaxStackSize,14);
 }
}
