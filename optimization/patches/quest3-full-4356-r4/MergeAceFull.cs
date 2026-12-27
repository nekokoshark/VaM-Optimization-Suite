using System;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

public sealed class MergeAce
{
    ModuleDefinition src,dst;
    string srcNs,dstNs;
    Dictionary<string,TypeDefinition> types=new Dictionary<string,TypeDefinition>();
    TypeDefinition helper;
    static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts)
    {
        foreach(var t in ts){yield return t;foreach(var n in All(t.NestedTypes))yield return n;}
    }
    string Normalize(string s){return s.Replace(srcNs,dstNs);}
    bool Local(TypeReference t){return t.FullName.StartsWith(srcNs+".",StringComparison.Ordinal);}
    TypeReference T(TypeReference t)
    {
        if(t==null)return null;
        var g=t as GenericInstanceType;
        if(g!=null){var n=new GenericInstanceType(T(g.ElementType));foreach(var x in g.GenericArguments)n.GenericArguments.Add(T(x));return n;}
        var a=t as ArrayType;if(a!=null)return new ArrayType(T(a.ElementType),a.Rank);
        var r=t as ByReferenceType;if(r!=null)return new ByReferenceType(T(r.ElementType));
        var p=t as PointerType;if(p!=null)return new PointerType(T(p.ElementType));
        if(Local(t)){TypeDefinition x;if(!types.TryGetValue(Normalize(t.FullName),out x))throw new Exception("Unmapped local type "+t.FullName);return x;}
        return dst.ImportReference(t);
    }
    MethodReference M(MethodReference m)
    {
        var g=m as GenericInstanceMethod;
        if(g!=null){var x=new GenericInstanceMethod(M(g.ElementMethod));foreach(var p in g.GenericArguments)x.GenericArguments.Add(T(p));return x;}
        if(Local(m.DeclaringType))
        {
            var t=(TypeDefinition)T(m.DeclaringType);
            var list=t.Methods.Where(x=>x.FullName==Normalize(m.FullName)).ToArray();
            if(list.Length!=1)throw new Exception("Unmapped method "+m.FullName+" count "+list.Length);
            if(list[0].HasThis!=m.HasThis)throw new Exception("Local method static/instance mismatch: "+m.FullName); return list[0];
        }
        return dst.ImportReference(m);
    }
    FieldReference F(FieldReference f)
    {
        if(Local(f.DeclaringType))
        {
            var t=(TypeDefinition)T(f.DeclaringType);
            return t.Fields.Single(x=>x.Name==f.Name && x.FieldType.FullName==Normalize(f.FieldType.FullName));
        }
        return dst.ImportReference(f);
    }
    void Body(MethodDefinition from,MethodDefinition to)
    {
        if(!from.HasBody)return;
        var b=new MethodBody(to){InitLocals=from.Body.InitLocals,MaxStackSize=from.Body.MaxStackSize};
        to.Body=b;
        var vm=new Dictionary<VariableDefinition,VariableDefinition>();
        var im=new Dictionary<Instruction,Instruction>();
        foreach(var v in from.Body.Variables){var n=new VariableDefinition(T(v.VariableType));b.Variables.Add(n);vm[v]=n;}
        foreach(var i in from.Body.Instructions){var n=Instruction.Create(OpCodes.Nop);n.OpCode=i.OpCode;b.Instructions.Add(n);im[i]=n;}
        foreach(var i in from.Body.Instructions)
        {
            var o=i.Operand;object value=o;
            if(o is Instruction)value=im[(Instruction)o];
            else if(o is Instruction[])value=((Instruction[])o).Select(x=>im[x]).ToArray();
            else if(o is VariableDefinition)value=vm[(VariableDefinition)o];
            else if(o is ParameterDefinition){int ix=((ParameterDefinition)o).Index;if(ix<0)throw new Exception("Unexpected instance parameter");value=to.Parameters[ix];}
            else if(o is TypeReference)value=T((TypeReference)o);
            else if(o is MethodReference)value=M((MethodReference)o);
            else if(o is FieldReference)value=F((FieldReference)o);
            else if(o is CallSite)throw new Exception("unexpected callsite");
            im[i].Operand=value;
        }
        Func<Instruction,Instruction> xmap=x=>x==null?null:im[x];
        foreach(var e in from.Body.ExceptionHandlers)
        {
            b.ExceptionHandlers.Add(new ExceptionHandler(e.HandlerType){TryStart=xmap(e.TryStart),TryEnd=xmap(e.TryEnd),HandlerStart=xmap(e.HandlerStart),HandlerEnd=xmap(e.HandlerEnd),FilterStart=xmap(e.FilterStart),CatchType=T(e.CatchType)});
        }
    }
    void Run(string old,string donor,string output,string managed,string bepin)
    {
        var resolver=new DefaultAssemblyResolver();resolver.AddSearchDirectory(managed);resolver.AddSearchDirectory(bepin);
        var rp=new ReaderParameters{AssemblyResolver=resolver};
        using(var oa=AssemblyDefinition.ReadAssembly(old,rp))
        using(var na=AssemblyDefinition.ReadAssembly(donor,rp))
        {
            dst=oa.MainModule;src=na.MainModule;
            var oldScene=dst.Types.Single(x=>x.Name=="SceneQuickActions");
            var newScene=src.Types.Single(x=>x.Name=="SceneQuickActions");
            dstNs=oldScene.Namespace;srcNs=newScene.Namespace;
            foreach(var t in All(dst.Types))types[t.FullName]=t;
            var donorType=src.Types.Single(x=>x.Name=="UiAssistAceBinding");
            helper=new TypeDefinition(dstNs,donorType.Name,donorType.Attributes,T(donorType.BaseType));
            dst.Types.Add(helper);types[helper.FullName]=helper;
            foreach(var field in donorType.Fields)helper.Fields.Add(new FieldDefinition(field.Name,field.Attributes,T(field.FieldType)));
            foreach(var method in donorType.Methods)
            {
                var m=new MethodDefinition(method.Name,method.Attributes,T(method.ReturnType)){ImplAttributes=method.ImplAttributes};
                foreach(var parameter in method.Parameters)m.Parameters.Add(new ParameterDefinition(parameter.Name,parameter.Attributes,T(parameter.ParameterType)));
                helper.Methods.Add(m);
            }
            foreach(var method in donorType.Methods)Body(method,helper.Methods.Single(x=>x.FullName==Normalize(method.FullName)));
            var before=oldScene.Methods.Single(x=>x.Name=="OpenUiAssistClothingEditor"&&x.Parameters.Count==1);
            var after=newScene.Methods.Single(x=>x.Name=="OpenUiAssistClothingEditor"&&x.Parameters.Count==1);
            Body(after,before);
            var undo=src.Types.Single(x=>x.Name=="PersonUndoHooks");
            var targetUndo=dst.Types.Single(x=>x.Name=="PersonUndoHooks");
            var changedUndo=new Dictionary<MethodDefinition,MethodDefinition>();
            foreach(var method in undo.Methods)
            {
                var target=targetUndo.Methods.SingleOrDefault(x=>x.FullName==Normalize(method.FullName));
                if(target==null){
                    target=new MethodDefinition(method.Name,method.Attributes,T(method.ReturnType)){ImplAttributes=method.ImplAttributes};
                    foreach(var parameter in method.Parameters)target.Parameters.Add(new ParameterDefinition(parameter.Name,parameter.Attributes,T(parameter.ParameterType)));
                    targetUndo.Methods.Add(target);
                }
                if(target.HasThis!=method.HasThis)throw new Exception("Undo method signature mismatch: "+method.FullName);
                changedUndo.Add(method,target);
            }
            foreach(var pair in changedUndo)Body(pair.Key,pair.Value);
            oa.Write(output);
            Console.WriteLine("PASS merged "+helper.FullName+" and only replaced "+before.FullName);
        }
    }
    static int Main(string[] a){try{new MergeAce().Run(a[0],a[1],a[2],a[3],a[4]);return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
