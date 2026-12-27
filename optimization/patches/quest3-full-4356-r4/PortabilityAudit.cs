using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;
public static class PortabilityAudit
{
    static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) { foreach(var t in ts) { yield return t; foreach(var n in All(t.NestedTypes)) yield return n; } }
    public static int Main(string[] args)
    {
        try {
            var resolver=new DefaultAssemblyResolver();resolver.AddSearchDirectory(args[2]);resolver.AddSearchDirectory(args[3]);
            using(var a=AssemblyDefinition.ReadAssembly(args[0],new ReaderParameters{AssemblyResolver=resolver}))
            {
                var m=a.MainModule;
                var rootGetter=All(m.Types).SelectMany(x=>x.Methods).Where(x=>x.HasBody).SelectMany(x=>x.Body.Instructions)
                    .Select(x=>x.Operand as MethodReference).FirstOrDefault(x=>x!=null && x.FullName.Contains("BepInEx.Paths::get_GameRootPath()"));
                if(rootGetter==null) throw new Exception("Expected BepInEx game-root getter not found");
                MethodReference combine;
                using(var targetCore=AssemblyDefinition.ReadAssembly(Path.Combine(args[2],"mscorlib.dll"))) {
                    var method=targetCore.MainModule.GetType("System.IO.Path").Methods.Single(x=>x.Name=="Combine"&&x.IsStatic&&x.Parameters.Count==2&&x.Parameters.All(y=>y.ParameterType.FullName=="System.String"));
                    combine=m.ImportReference(method);
                }
                string oldRoot=args[4].TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
                int replaced=0;
                foreach(var type in All(m.Types)) foreach(var method in type.Methods.Where(x=>x.HasBody)) {
                    bool changed=false; foreach(var ins in method.Body.Instructions.ToArray()) {
                        var value=ins.Operand as string;
                        if(ins.OpCode!=OpCodes.Ldstr || value==null || !value.StartsWith(oldRoot,StringComparison.OrdinalIgnoreCase))continue;
                        var relative=value.Substring(oldRoot.Length);
                        if(relative.StartsWith(@"工作区\"))relative=@"BepInEx\plugins\Quest3TriggerUI\Diagnostics\"+relative.Substring(@"工作区\".Length);
                        var il=method.Body.GetILProcessor();
                        ins.OpCode=OpCodes.Call;ins.Operand=rootGetter;
                        var name=il.Create(OpCodes.Ldstr,relative);il.InsertAfter(ins,name);
                        il.InsertAfter(name,il.Create(OpCodes.Call,combine));replaced++;changed=true;
                    }
                    if(changed) foreach(var ins in method.Body.Instructions) {
                        switch(ins.OpCode.Code) {
                            case Code.Br_S: ins.OpCode=OpCodes.Br; break; case Code.Brfalse_S: ins.OpCode=OpCodes.Brfalse; break; case Code.Brtrue_S: ins.OpCode=OpCodes.Brtrue; break;
                            case Code.Beq_S: ins.OpCode=OpCodes.Beq; break; case Code.Bge_S: ins.OpCode=OpCodes.Bge; break; case Code.Bge_Un_S: ins.OpCode=OpCodes.Bge_Un; break;
                            case Code.Bgt_S: ins.OpCode=OpCodes.Bgt; break; case Code.Bgt_Un_S: ins.OpCode=OpCodes.Bgt_Un; break; case Code.Ble_S: ins.OpCode=OpCodes.Ble; break;
                            case Code.Ble_Un_S: ins.OpCode=OpCodes.Ble_Un; break; case Code.Blt_S: ins.OpCode=OpCodes.Blt; break; case Code.Blt_Un_S: ins.OpCode=OpCodes.Blt_Un; break;
                            case Code.Bne_Un_S: ins.OpCode=OpCodes.Bne_Un; break; case Code.Leave_S: ins.OpCode=OpCodes.Leave; break;
                        }
                    }
                }
                if(replaced!=17)throw new Exception("Unexpected absolute path count: "+replaced);
                var oldRefs=m.AssemblyReferences.Where(x=>x.Name.StartsWith("Quest3TriggerUI_payload_",StringComparison.Ordinal)).ToArray();
                foreach(var reference in oldRefs) {
                    if(m.GetTypeReferences().Any(x=>x.Scope!=null&&x.Scope.Name==reference.Name))throw new Exception("Actual old assembly dependency: "+reference.Name);
                    m.AssemblyReferences.Remove(reference);
                }
                if(oldRefs.Length<3 || oldRefs.Length>4)throw new Exception("Unexpected stale ref count: "+oldRefs.Length); foreach(var r in oldRefs)Console.WriteLine("Removed unused former payload reference: "+r.FullName);
                var suspicious=All(m.Types).SelectMany(t=>t.Methods).Where(x=>x.HasBody).SelectMany(x=>x.Body.Instructions)
                    .Where(x=>x.OpCode==OpCodes.Ldstr).Select(x=>x.Operand as string).Where(x=>x!=null&&System.Text.RegularExpressions.Regex.IsMatch(x,@"(?i)^[A-Z]:[\\/]|Lee\.UiMenu|Tencent Files|Users\\Administrator|@gmail\.com"));
                if(suspicious.Any())throw new Exception("Unresolved private or absolute string");
                Console.WriteLine("PORTABLE_PATHS_PASS rewrites="+replaced+" unused-old-refs="+oldRefs.Length+" embedded-resources="+m.Resources.Count);
                a.Write(args[1]);
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
