using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed class TargetResolver : IAssemblyResolver {
    private readonly string[] roots;
    private readonly Dictionary<string,AssemblyDefinition> loaded=new Dictionary<string,AssemblyDefinition>(StringComparer.OrdinalIgnoreCase);
    public TargetResolver(params string[] roots){this.roots=roots;}
    public AssemblyDefinition Resolve(AssemblyNameReference name){return Resolve(name,new ReaderParameters());}
    public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters rp){
        AssemblyDefinition a;
        if(loaded.TryGetValue(name.FullName,out a))return a;
        foreach(string root in roots){
            string path=Path.Combine(root,name.Name+".dll");if(!File.Exists(path))continue;
            a=AssemblyDefinition.ReadAssembly(path,new ReaderParameters{AssemblyResolver=this});
            if(a.Name.Name!=name.Name||a.Name.Version!=name.Version){a.Dispose();continue;}
            loaded.Add(name.FullName,a);return a;
        }
        throw new AssemblyResolutionException(name);
    }
    public void Dispose(){foreach(var a in loaded.Values)a.Dispose();}
}
internal static class CompatibilityGate {
    static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts){foreach(var t in ts){yield return t;foreach(var n in All(t.NestedTypes))yield return n;}}
    static string BodySig(MethodDefinition m){
        if(!m.HasBody)return "";
        var b=m.Body;var il=b.Instructions;
        return string.Join("|",il.Select(i=>i.OpCode.Code+":"+(i.Operand is Instruction?il.IndexOf((Instruction)i.Operand).ToString():i.Operand is Instruction[]?string.Join(",",((Instruction[])i.Operand).Select(x=>il.IndexOf(x).ToString())):Convert.ToString(i.Operand))))+
          ";"+string.Join("|",b.Variables.Select(x=>x.VariableType.FullName))+
          ";"+string.Join("|",b.ExceptionHandlers.Select(h=>h.HandlerType+":"+il.IndexOf(h.TryStart)+":"+il.IndexOf(h.TryEnd)+":"+il.IndexOf(h.HandlerStart)+":"+il.IndexOf(h.HandlerEnd)+":"+il.IndexOf(h.FilterStart)+":"+h.CatchType));
    }
    static void Enqueue(Dictionary<Instruction,int> states,Queue<Instruction> queue,Instruction i,int depth){
        if(i==null)throw new Exception("flow past method");
        int known;if(states.TryGetValue(i,out known)){if(known!=depth)throw new Exception("stack merge conflict at "+i+" depths "+known+"/"+depth);return;}
        states[i]=depth;queue.Enqueue(i);
    }
    static int Pop(Instruction i,MethodDefinition owner,int depth){
        var code=i.OpCode.Code;
        if(code==Code.Call||code==Code.Callvirt||code==Code.Newobj||code==Code.Jmp){
            var mr=(MethodReference)i.Operand;return mr.Parameters.Count+(code==Code.Newobj||!mr.HasThis?0:1);
        }
        if(code==Code.Ret)return owner.ReturnType.MetadataType==MetadataType.Void?0:1;
        string s=i.OpCode.StackBehaviourPop.ToString();
        if(s=="Pop0")return 0;if(s=="PopAll")return depth;if(s=="Varpop")throw new Exception("unknown variable pop "+code);
        return s.Split('_').Length;
    }
    static int Push(Instruction i){
        var code=i.OpCode.Code;
        if(code==Code.Call||code==Code.Callvirt){return ((MethodReference)i.Operand).ReturnType.MetadataType==MetadataType.Void?0:1;}
        if(code==Code.Newobj)return 1;
        string s=i.OpCode.StackBehaviourPush.ToString();
        if(s=="Push0")return 0;if(s=="Varpush")throw new Exception("unknown variable push "+code);
        return s.Split('_').Length;
    }
    static void CheckStack(MethodDefinition method){
        if(!method.HasBody||method.Body.Instructions.Count==0)return;
        var q=new Queue<Instruction>();var hs=new Dictionary<Instruction,int>();
        Enqueue(hs,q,method.Body.Instructions[0],0);
        foreach(var h in method.Body.ExceptionHandlers){
            var catchDepth=h.HandlerType==ExceptionHandlerType.Catch||h.HandlerType==ExceptionHandlerType.Filter?1:0;
            Enqueue(hs,q,h.HandlerStart,catchDepth);
            if(h.FilterStart!=null)Enqueue(hs,q,h.FilterStart,1);
        }
        while(q.Count!=0){
            var i=q.Dequeue();int depth=hs[i];int n=Pop(i,method,depth);
            if(depth<n)throw new Exception("underflow at "+i+" depth "+depth+" pops "+n);
            int after=depth-n+Push(i);
            var code=i.OpCode.Code;
            if(code==Code.Leave||code==Code.Leave_S)after=0;
            if(code==Code.Ret||code==Code.Endfinally||code==Code.Endfilter||code==Code.Throw||code==Code.Rethrow){
                if(after!=0)throw new Exception("terminal stack not empty at "+i+" depth "+after);
                continue;
            }
            if(code==Code.Jmp)continue;
            var branch=i.Operand as Instruction;
            var cases=i.Operand as Instruction[];
            if(i.OpCode.FlowControl==FlowControl.Branch){Enqueue(hs,q,branch,after);continue;}
            if(i.OpCode.FlowControl==FlowControl.Cond_Branch){
                if(cases!=null)foreach(var x in cases)Enqueue(hs,q,x,after);
                else Enqueue(hs,q,branch,after);
            }
            Enqueue(hs,q,i.Next,after);
        }
    }
    // CLR supplies these special accessors for multidimensional array types;
    // they are not defined as ordinary methods in mscorlib metadata.
    static bool IsClrArrayAccessor(MethodReference mr) {
        var array=mr.DeclaringType as ArrayType;if(array==null||array.Rank<2||mr.HasThis==false)return false;
        var p=mr.Parameters.Select(x=>x.ParameterType.FullName).ToArray();
        if(p.Take(array.Rank).Count()!=array.Rank||p.Take(array.Rank).Any(x=>x!="System.Int32"))return false;
        if(mr.Name==".ctor")return p.Length==array.Rank&&mr.ReturnType.FullName=="System.Void";
        if(mr.Name=="Get")return p.Length==array.Rank&&mr.ReturnType.FullName==array.ElementType.FullName;
        if(mr.Name=="Set")return p.Length==array.Rank+1&&p[array.Rank]==array.ElementType.FullName&&mr.ReturnType.FullName=="System.Void";
        if(mr.Name=="Address")return p.Length==array.Rank&&mr.ReturnType.FullName==array.ElementType.FullName+"&";
        return false;
    }
    static int Main(string[] args){
        try{
            using(var resolver=new TargetResolver(args[2],args[3]))
            using(var a=AssemblyDefinition.ReadAssembly(args[0],new ReaderParameters{AssemblyResolver=resolver}))
            using(var b=AssemblyDefinition.ReadAssembly(args[1],new ReaderParameters{AssemblyResolver=resolver})){
                var m=b.MainModule;
                var errors=new List<string>();
                foreach(var reference in m.AssemblyReferences){
                    try{resolver.Resolve(reference);}
                    catch(Exception e){errors.Add("AssemblyRef "+reference.FullName+" "+e.GetBaseException().Message);}
                }
                foreach(var t in m.GetTypeReferences()){
                    try{if(t.Resolve()==null)errors.Add("TypeRef "+t.FullName+" scope "+t.Scope);}
                    catch(Exception e){errors.Add("TypeRef "+t.FullName+" scope "+t.Scope+" "+e.GetBaseException().Message);}
                }
                foreach(var member in m.GetMemberReferences()){
                    try{
                        MethodReference mr=member as MethodReference;FieldReference fr=member as FieldReference;
                        if(mr!=null&&!IsClrArrayAccessor(mr)&&mr.Resolve()==null)errors.Add("MethodRef "+mr.FullName+" scope "+mr.DeclaringType.Scope);
                        if(fr!=null&&fr.Resolve()==null)errors.Add("FieldRef "+fr.FullName+" scope "+fr.DeclaringType.Scope);
                    }catch(Exception e){errors.Add("MemberRef "+member.FullName+" "+e.GetBaseException().Message);}
                }
                var prior=All(a.MainModule.Types).SelectMany(t=>t.Methods).ToDictionary(x=>x.FullName);
                var current=All(m.Types).SelectMany(t=>t.Methods).ToDictionary(x=>x.FullName);
                foreach(var key in prior.Keys.Where(k=>!current.ContainsKey(k)))errors.Add("Missing baseline method "+key);
                var changed=current.Values.Where(x=>!prior.ContainsKey(x.FullName)||BodySig(prior[x.FullName])!=BodySig(x)).ToArray();
                foreach(var mm in changed){
                    try{CheckStack(mm);}
                    catch(Exception e){errors.Add("IL "+mm.FullName+" "+e.Message);}
                    Console.WriteLine((prior.ContainsKey(mm.FullName)?"CHANGED ":"ADDED ")+mm.FullName);
                }
                Console.WriteLine("base methods "+prior.Count+"; output methods "+current.Count+"; changed/new "+changed.Length);
                foreach(var error in errors.Distinct())Console.WriteLine("FAIL "+error);
                Console.WriteLine("COMPATIBILITY_GATE: "+(errors.Count==0?"PASS":"FAIL")+" errors="+errors.Count);
                return errors.Count==0?0:1;
            }
        }catch(Exception ex){Console.Error.WriteLine(ex);return 2;}
    }
}