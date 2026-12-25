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
    Dictionary<TypeDefinition,TypeDefinition> clones=new Dictionary<TypeDefinition,TypeDefinition>();
    Dictionary<MethodDefinition,MethodDefinition> selected=new Dictionary<MethodDefinition,MethodDefinition>();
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
            return list[0];
        }
        var imported=dst.ImportReference(m); imported.DeclaringType=T(m.DeclaringType); return imported;
    }
    FieldReference F(FieldReference f)
    {
        if(Local(f.DeclaringType))
        {
            var t=(TypeDefinition)T(f.DeclaringType);
            return t.Fields.Single(x=>x.Name==f.Name && x.FieldType.FullName==Normalize(f.FieldType.FullName));
        }
        var imported=dst.ImportReference(f); imported.DeclaringType=T(f.DeclaringType); return imported;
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

    void Declare(TypeDefinition t,TypeDefinition parent)
    {
        var n=new TypeDefinition(parent==null?dstNs:"",t.Name,t.Attributes,T(t.BaseType));
        if(parent==null)dst.Types.Add(n);else parent.NestedTypes.Add(n);
        types[n.FullName]=n;clones[t]=n;
        foreach(var nest in t.NestedTypes)Declare(nest,n);
    }
    void SelectMethods(TypeDefinition a,TypeDefinition b,Func<MethodDefinition,bool> filter,bool addFields)
    {
        if(addFields)foreach(var f in a.Fields)
        {
            var existing=b.Fields.FirstOrDefault(x=>x.Name==f.Name);
            if(existing==null){var nf=new FieldDefinition(f.Name,f.Attributes,T(f.FieldType));if(f.HasConstant)nf.Constant=f.Constant;b.Fields.Add(nf);}
            else if(existing.FieldType.FullName!=Normalize(f.FieldType.FullName))throw new Exception("Field mismatch "+f.FullName);
        }
        foreach(var m in a.Methods.Where(filter))
        {
            var n=b.Methods.SingleOrDefault(x=>x.FullName==Normalize(m.FullName));
            if(n==null)
            {
                n=new MethodDefinition(m.Name,m.Attributes,T(m.ReturnType)){ImplAttributes=m.ImplAttributes};
                foreach(var p in m.Parameters)n.Parameters.Add(new ParameterDefinition(p.Name,p.Attributes,T(p.ParameterType)));
                b.Methods.Add(n);
            }
            selected[m]=n;
        }
    }

    static void InsertAfter(MethodDefinition m,Instruction pos,params Instruction[] seq)
    {var il=m.Body.GetILProcessor();foreach(var ins in seq){il.InsertAfter(pos,ins);pos=ins;}}
    static void InsertBefore(MethodDefinition m,Instruction pos,params Instruction[] seq)
    {var il=m.Body.GetILProcessor();foreach(var ins in seq)il.InsertBefore(pos,ins);}
    static MethodDefinition Method(TypeDefinition t,string name){return t.Methods.Single(m=>m.Name==name);}
    void InjectPublic()
    {
        var plugin=dst.Types.Single(t=>t.Namespace==dstNs&&t.Name=="Quest3TriggerUIPlugin");
        var memory=dst.Types.Single(t=>t.Name=="SuiteSceneMemory");
        var caption=dst.Types.Single(t=>t.Name=="SuiteSceneToggleCaption");
        var awake=Method(plugin,"Awake");
        var patch=awake.Body.Instructions.Single(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).Name=="PatchAll"&&((MethodReference)i.Operand).DeclaringType.FullName=="HarmonyLib.Harmony");
        var harmony=plugin.Fields.Single(f=>f.Name=="_harmony");
        InsertAfter(awake,patch,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldfld,harmony),Instruction.Create(OpCodes.Call,Method(memory,"Attach")));
        foreach(var pair in new[]{new[]{"UpdateInner","Tick"},new[]{"OnApplicationQuit","SaveBoundary"},new[]{"OnDestroy","Shutdown"}})
        {
            var m=Method(plugin,pair[0]);InsertBefore(m,m.Body.Instructions[0],Instruction.Create(OpCodes.Call,Method(memory,pair[1])));
        }
        var ui=dst.Types.Single(t=>t.Name=="VrKeyboardOverlay");
        var header=Method(ui,"CreateHeader");
        var action=ui.Methods.Single(m=>m.Name=="CreateActionButton"&&m.Parameters.Count==7&&m.ReturnType.FullName=="UnityEngine.UI.Image");
        var ctor=(MethodReference)header.Body.Instructions.First(i=>i.OpCode==OpCodes.Newobj&&i.Operand is MethodReference&&((MethodReference)i.Operand).DeclaringType.FullName=="System.Action").Operand;
        var ret=header.Body.Instructions.Last();
        if(ret.OpCode!=OpCodes.Ret)throw new Exception("header exit unexpected");
        string[] names={"重置","保存","保存:开"}, methods={"ResetCurrent","SaveCurrent","ToggleSaving"};
        for(int i=0;i<3;i++)
        {
            InsertBefore(header,ret,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldarg_1),
                Instruction.Create(OpCodes.Ldstr,names[i]),Instruction.Create(OpCodes.Ldc_R4,1840f+134f*i),Instruction.Create(OpCodes.Ldc_R4,80f),
                Instruction.Create(OpCodes.Ldc_R4,128f),Instruction.Create(OpCodes.Ldc_R4,58f),Instruction.Create(OpCodes.Ldnull),
                Instruction.Create(OpCodes.Ldftn,Method(memory,methods[i])),Instruction.Create(OpCodes.Newobj,ctor),Instruction.Create(OpCodes.Call,action));
            if(i==2)InsertBefore(header,ret,Instruction.Create(OpCodes.Call,Method(caption,"Attach")));else InsertBefore(header,ret,Instruction.Create(OpCodes.Pop));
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
            dstNs=dst.Types.Single(t=>t.Name=="VrKeyboardOverlay").Namespace;srcNs="Quest3TriggerUI";
            foreach(var t in All(dst.Types))types[t.FullName]=t;
            foreach(var t in src.Types.Where(t=>t.Name.StartsWith("SuiteScene",StringComparison.Ordinal)))Declare(t,null);
            foreach(var e in clones)
            {
                foreach(var item in e.Key.Interfaces)e.Value.Interfaces.Add(new InterfaceImplementation(T(item.InterfaceType)));
                SelectMethods(e.Key,e.Value,m=>true,true);
            }
            foreach(var e in selected)
            {
                foreach(var o in e.Key.Overrides)if(!e.Value.Overrides.Any(x=>x.FullName==Normalize(o.FullName)))e.Value.Overrides.Add(M(o));
                Body(e.Key,e.Value);
            }
            InjectPublic();oa.Write(output);
            Console.WriteLine("PASS public scene overlay "+selected.Count+" methods "+clones.Count+" types");
        }
        using(var check=AssemblyDefinition.ReadAssembly(output,rp))
        {
            if(check.MainModule.GetTypeReferences().Any(t=>t.Scope.Name=="SuiteSceneDonor"))throw new Exception("donor type reference retained");
            foreach(var r in check.MainModule.AssemblyReferences.Where(r=>r.Name=="SuiteSceneDonor").ToArray())check.MainModule.AssemblyReferences.Remove(r);
            check.Write(output+".final");
        }
        System.IO.File.Copy(output+".final",output,true);
    }
    static int Main(string[] a){try{new MergeAce().Run(a[0],a[1],a[2],a[3],a[4]);return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
