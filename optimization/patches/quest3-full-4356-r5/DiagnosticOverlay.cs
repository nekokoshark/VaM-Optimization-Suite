using System;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed class DiagnosticOverlay {
    ModuleDefinition src,dst;
    string ns;
    readonly Dictionary<string,TypeDefinition> destTypes=new Dictionary<string,TypeDefinition>();
    readonly Dictionary<TypeDefinition,TypeDefinition> newTypes=new Dictionary<TypeDefinition,TypeDefinition>();
    readonly Dictionary<MethodDefinition,MethodDefinition> methods=new Dictionary<MethodDefinition,MethodDefinition>();
    readonly Dictionary<FieldDefinition,FieldDefinition> fields=new Dictionary<FieldDefinition,FieldDefinition>();
    readonly Queue<MethodDefinition> bodies=new Queue<MethodDefinition>();
    readonly HashSet<TypeDefinition> declaredMembers=new HashSet<TypeDefinition>();
    const string suffix="_q328diag";
    static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts){foreach(var t in ts){yield return t;foreach(var n in All(t.NestedTypes))yield return n;}}
    static bool Generated(string name){return name.StartsWith("<",StringComparison.Ordinal)||name.StartsWith("CS$",StringComparison.Ordinal);}
    bool Local(TypeReference t){return t.FullName.StartsWith(ns+".",StringComparison.Ordinal)||t.Scope==src;}
    bool IsGeneratedType(TypeReference t){for(var x=t;x!=null;x=x.DeclaringType)if(Generated(x.Name))return true;return false;}
    TypeReference T(TypeReference t){
        if(t==null)return null;
        var g=t as GenericInstanceType;
        if(g!=null){var n=new GenericInstanceType(T(g.ElementType));foreach(var x in g.GenericArguments)n.GenericArguments.Add(T(x));return n;}
        var a=t as ArrayType;if(a!=null)return new ArrayType(T(a.ElementType),a.Rank);
        var r=t as ByReferenceType;if(r!=null)return new ByReferenceType(T(r.ElementType));
        var p=t as PointerType;if(p!=null)return new PointerType(T(p.ElementType));
        if(t is GenericParameter)return t;
        if(Local(t)){
            var td=t.Resolve();if(td==null)throw new Exception("Cannot resolve local type "+t);
            TypeDefinition d;if(newTypes.TryGetValue(td,out d))return d;
            if(IsGeneratedType(t)){d=CloneType(td,true);return d;}
            if(!destTypes.TryGetValue(t.FullName,out d))throw new Exception("Unexpected local type "+t.FullName);
            return d;
        }
        return dst.ImportReference(t);
    }
    MethodReference M(MethodReference m){
        var g=m as GenericInstanceMethod;
        if(g!=null){var n=new GenericInstanceMethod(M(g.ElementMethod));foreach(var x in g.GenericArguments)n.GenericArguments.Add(T(x));return n;}
        if(Local(m.DeclaringType)){
            var sm=m.Resolve();if(sm==null)throw new Exception("No source method "+m);
            MethodDefinition target;
            if(methods.TryGetValue(sm,out target))return target;
            var dt=(TypeDefinition)T(m.DeclaringType);
            if(methods.TryGetValue(sm,out target))return target;
            if(Generated(m.Name)&&!newTypes.ContainsKey(sm.DeclaringType))return AddMethod(sm,dt,sm.Name+suffix);
            target=dt.Methods.SingleOrDefault(x=>x.FullName==m.FullName);
            if(target==null)throw new Exception("Unexpected unmapped local method "+m);
            if(target.HasThis!=m.HasThis)throw new Exception("Static mismatch "+m);
            return target;
        }
        var imported=dst.ImportReference(m);imported.DeclaringType=T(m.DeclaringType);return imported;
    }
    FieldReference F(FieldReference f){
        if(Local(f.DeclaringType)){
            var sf=f.Resolve();if(sf==null)throw new Exception("No source field "+f);
            FieldDefinition target;if(fields.TryGetValue(sf,out target))return target;
            var dt=(TypeDefinition)T(f.DeclaringType);
            if(fields.TryGetValue(sf,out target))return target;
            if(Generated(f.Name)&&!newTypes.ContainsKey(sf.DeclaringType))return AddField(sf,dt,sf.Name+suffix);
            target=dt.Fields.SingleOrDefault(x=>x.FullName==f.FullName);
            if(target==null)throw new Exception("Unexpected unmapped local field "+f);
            return target;
        }
        var imported=dst.ImportReference(f);imported.DeclaringType=T(f.DeclaringType);return imported;
    }
    FieldDefinition AddField(FieldDefinition sf,TypeDefinition dt,string name){
        FieldDefinition existing;if(fields.TryGetValue(sf,out existing))return existing;
        if(dt.Fields.Any(x=>x.Name==name))throw new Exception("Field name collision "+dt+" "+name);
        var target=new FieldDefinition(name,sf.Attributes,T(sf.FieldType));
        if(sf.HasConstant)target.Constant=sf.Constant;
        if(sf.InitialValue!=null&&sf.InitialValue.Length>0)target.InitialValue=sf.InitialValue;
        dt.Fields.Add(target);fields[sf]=target;
        Console.WriteLine("ADD FIELD "+target.FullName);return target;
    }
    MethodDefinition AddMethod(MethodDefinition sm,TypeDefinition dt,string name){
        MethodDefinition existing;if(methods.TryGetValue(sm,out existing))return existing;
        if(sm.HasGenericParameters)throw new Exception("Unexpected new generic method "+sm);
        var target=new MethodDefinition(name,sm.Attributes,T(sm.ReturnType)){ImplAttributes=sm.ImplAttributes};
        foreach(var p in sm.Parameters)target.Parameters.Add(new ParameterDefinition(p.Name,p.Attributes,T(p.ParameterType)));
        dt.Methods.Add(target);methods[sm]=target;bodies.Enqueue(sm);
        Console.WriteLine("ADD METHOD "+target.FullName);return target;
    }
    TypeDefinition CloneType(TypeDefinition st,bool renamed){
        TypeDefinition target;if(newTypes.TryGetValue(st,out target))return target;
        if(st.HasGenericParameters)throw new Exception("Unexpected cloned generic type "+st);
        var name=st.Name+(renamed?suffix:"");
        TypeDefinition parent=null;
        if(st.DeclaringType!=null)parent=(TypeDefinition)T(st.DeclaringType);
        var baseType=st.BaseType==null?null:T(st.BaseType);
        target=new TypeDefinition(st.Namespace,name,st.Attributes,baseType);
        target.ClassSize=st.ClassSize;target.PackingSize=st.PackingSize;
        if(parent!=null)parent.NestedTypes.Add(target);else dst.Types.Add(target);
        newTypes[st]=target;
        Console.WriteLine("ADD TYPE "+target.FullName);
        foreach(var iface in st.Interfaces)target.Interfaces.Add(new InterfaceImplementation(T(iface.InterfaceType)));
        foreach(var f in st.Fields)AddField(f,target,f.Name);
        foreach(var m in st.Methods)AddMethod(m,target,m.Name);
        foreach(var prop in st.Properties){
            var np=new PropertyDefinition(prop.Name,prop.Attributes,T(prop.PropertyType));
            if(prop.GetMethod!=null)np.GetMethod=methods[prop.GetMethod];
            if(prop.SetMethod!=null)np.SetMethod=methods[prop.SetMethod];
            target.Properties.Add(np);
        }
        return target;
    }
    object ConvertOperand(object o){
        if(o is MethodReference)return M((MethodReference)o);
        if(o is FieldReference)return F((FieldReference)o);
        if(o is TypeReference)return T((TypeReference)o);
        return o;
    }
    void Body(MethodDefinition sm,MethodDefinition tm){
        if(!sm.HasBody)return;
        var b=new MethodBody(tm){InitLocals=sm.Body.InitLocals,MaxStackSize=sm.Body.MaxStackSize};
        tm.Body=b;
        var vm=new Dictionary<VariableDefinition,VariableDefinition>();
        var im=new Dictionary<Instruction,Instruction>();
        foreach(var v in sm.Body.Variables){var n=new VariableDefinition(T(v.VariableType));b.Variables.Add(n);vm[v]=n;}
        foreach(var i in sm.Body.Instructions){var n=Instruction.Create(OpCodes.Nop);n.OpCode=i.OpCode;b.Instructions.Add(n);im[i]=n;}
        foreach(var i in sm.Body.Instructions){
            var o=i.Operand;object v;
            if(o is Instruction)v=im[(Instruction)o];
            else if(o is Instruction[])v=((Instruction[])o).Select(x=>im[x]).ToArray();
            else if(o is VariableDefinition)v=vm[(VariableDefinition)o];
            else if(o is ParameterDefinition){int ix=((ParameterDefinition)o).Index;if(ix<0)throw new Exception("Unexpected explicit this "+sm);v=tm.Parameters[ix];}
            else if(o is CallSite)throw new Exception("Unexpected callsite "+sm);
            else v=ConvertOperand(o);
            im[i].Operand=v;
        }
        Func<Instruction,Instruction> map=x=>x==null?null:im[x];
        foreach(var h in sm.Body.ExceptionHandlers)b.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType){TryStart=map(h.TryStart),TryEnd=map(h.TryEnd),HandlerStart=map(h.HandlerStart),HandlerEnd=map(h.HandlerEnd),FilterStart=map(h.FilterStart),CatchType=T(h.CatchType)});
        if(newTypes.ContainsKey(sm.DeclaringType))foreach(var over in sm.Overrides)tm.Overrides.Add(M(over));
    }
    TypeDefinition Source(string n){return src.Types.Single(x=>x.Name==n);}
    TypeDefinition Dest(string n){return dst.Types.Single(x=>x.Name==n&&x.Namespace==ns);}
    void SelectMethods(string owner,params string[] names){
        var s=Source(owner);var d=Dest(owner);
        foreach(string name in names){
            var matching=s.Methods.Where(x=>x.Name==name).ToArray();
            if(matching.Length==0)throw new Exception("Missing selected source method "+owner+"."+name);
            foreach(var sm in matching){
                var tm=d.Methods.SingleOrDefault(x=>x.FullName==sm.FullName);
                if(tm==null){AddMethod(sm,d,sm.Name);continue;}
                if(tm.HasThis!=sm.HasThis)throw new Exception("Static mismatch selected "+sm);
                methods[sm]=tm;bodies.Enqueue(sm);Console.WriteLine("REPLACE METHOD "+tm.FullName);
            }
        }
    }
    void SelectFields(string owner,params string[] names){
        var s=Source(owner);var d=Dest(owner);
        foreach(string name in names)AddField(s.Fields.Single(x=>x.Name==name),d,name);
    }
    void InjectInitializers(string owner,string ctor,params string[] names){
        var sm=Source(owner).Methods.Single(x=>x.Name==ctor&&x.Parameters.Count==0);
        var tm=Dest(owner).Methods.Single(x=>x.Name==ctor&&x.Parameters.Count==0);
        var il=tm.Body.GetILProcessor();var pos=tm.Body.Instructions[0];
        foreach(string name in names){
            var st=sm.Body.Instructions.Single(x=>x.Operand is FieldReference&&((FieldReference)x.Operand).Name==name&&(x.OpCode==OpCodes.Stfld||x.OpCode==OpCodes.Stsfld));
            List<Instruction> slice=new List<Instruction>{st};
            if(st.OpCode==OpCodes.Stfld){
                if(st.Previous.OpCode!=OpCodes.Ldstr||st.Previous.Previous.OpCode!=OpCodes.Ldarg_0)throw new Exception("Unexpected instance init "+name);
                slice.Insert(0,st.Previous);slice.Insert(0,st.Previous.Previous);
            }else if(st.Previous.OpCode==OpCodes.Ldstr){slice.Insert(0,st.Previous);}
            else if(st.Previous.OpCode==OpCodes.Newobj){
                var call=(MethodReference)st.Previous.Operand;
                slice.Insert(0,st.Previous);
                if(call.Parameters.Count==1&&st.Previous.Previous.OpCode==OpCodes.Call&&((MethodReference)st.Previous.Previous.Operand).FullName=="System.StringComparer System.StringComparer::get_OrdinalIgnoreCase()")slice.Insert(0,st.Previous.Previous);
                else if(call.Parameters.Count!=0)throw new Exception("Unexpected constructor init "+name);
            }else throw new Exception("Unrecognized initializer "+name);
            foreach(var i in slice){var ni=Instruction.Create(OpCodes.Nop);ni.OpCode=i.OpCode;ni.Operand=ConvertOperand(i.Operand);il.InsertBefore(pos,ni);}
            Console.WriteLine("INIT "+owner+"."+name);
        }
        tm.Body.MaxStackSize=Math.Max(tm.Body.MaxStackSize,4);
    }
    MethodDefinition D(string type,string name,int count)
    { return Dest(type).Methods.Single(x=>x.Name==name&&x.Parameters.Count==count); }
    InstrSpec[] CallSpec(string type,string name,int count){return new[]{new InstrSpec(OpCodes.Call,D(type,name,count))};}
    struct InstrSpec { public OpCode Code; public object Operand; public InstrSpec(OpCode code,object operand=null){Code=code;Operand=operand;} }
    Instruction Build(InstrSpec spec){var i=Instruction.Create(OpCodes.Nop);i.OpCode=spec.Code;i.Operand=spec.Operand;return i;}
    void Widen(MethodDefinition m){
        foreach(var i in m.Body.Instructions)switch(i.OpCode.Code){
            case Code.Br_S:i.OpCode=OpCodes.Br;break;case Code.Brfalse_S:i.OpCode=OpCodes.Brfalse;break;case Code.Brtrue_S:i.OpCode=OpCodes.Brtrue;break;
            case Code.Beq_S:i.OpCode=OpCodes.Beq;break;case Code.Bne_Un_S:i.OpCode=OpCodes.Bne_Un;break;case Code.Bge_S:i.OpCode=OpCodes.Bge;break;
            case Code.Bge_Un_S:i.OpCode=OpCodes.Bge_Un;break;case Code.Bgt_S:i.OpCode=OpCodes.Bgt;break;case Code.Bgt_Un_S:i.OpCode=OpCodes.Bgt_Un;break;
            case Code.Ble_S:i.OpCode=OpCodes.Ble;break;case Code.Ble_Un_S:i.OpCode=OpCodes.Ble_Un;break;case Code.Blt_S:i.OpCode=OpCodes.Blt;break;
            case Code.Blt_Un_S:i.OpCode=OpCodes.Blt_Un;break;case Code.Leave_S:i.OpCode=OpCodes.Leave;break;
        }
        m.Body.MaxStackSize=Math.Max(m.Body.MaxStackSize,8);
    }
    void Before(MethodDefinition m,Instruction target,bool redirect,params InstrSpec[] instructions){
        var il=m.Body.GetILProcessor();var list=instructions.Select(Build).ToArray();
        if(redirect){
            foreach(var i in m.Body.Instructions){
                if(i.Operand==target)i.Operand=list[0];
                var targets=i.Operand as Instruction[];if(targets!=null)for(int j=0;j<targets.Length;j++)if(targets[j]==target)targets[j]=list[0];
            }
            foreach(var h in m.Body.ExceptionHandlers){
                if(h.TryStart==target)h.TryStart=list[0];if(h.TryEnd==target)h.TryEnd=list[0];
                if(h.HandlerStart==target)h.HandlerStart=list[0];if(h.HandlerEnd==target)h.HandlerEnd=list[0];if(h.FilterStart==target)h.FilterStart=list[0];
            }
        }
        foreach(var i in list)il.InsertBefore(target,i);
        Widen(m);
    }
    void After(MethodDefinition m,Instruction target,params InstrSpec[] instructions){
        var il=m.Body.GetILProcessor();var prev=target;foreach(var spec in instructions){var x=Build(spec);il.InsertAfter(prev,x);prev=x;}Widen(m);
    }
    void Entry(MethodDefinition m,params InstrSpec[] instructions){Before(m,m.Body.Instructions[0],false,instructions);}
    void Forward(string name,string target){
        var m=D("LongFrameWatch",name,0);m.Body=new MethodBody(m){MaxStackSize=1};
        var il=m.Body.GetILProcessor();il.Append(Instruction.Create(OpCodes.Call,D("Q3Watchdog",target,0)));il.Append(Instruction.Create(OpCodes.Ret));
    }
    bool Calls(Instruction i,string type,string name){var mr=i.Operand as MethodReference;return mr!=null&&mr.DeclaringType.Name==type&&mr.Name==name;}
    void Guard(MethodDefinition m,string predicate,bool returnsBool,bool clearState=false){
        var old=m.Body.Instructions[0];
        var specs=new List<InstrSpec>{new InstrSpec(OpCodes.Call,D("Q3Diagnostics",predicate,0)),new InstrSpec(OpCodes.Brtrue,old)};
        if(returnsBool)specs.Add(new InstrSpec(OpCodes.Ldc_I4_0));
        if(clearState){specs.Add(new InstrSpec(OpCodes.Ldarg_0));specs.Add(new InstrSpec(OpCodes.Ldnull));specs.Add(new InstrSpec(OpCodes.Stind_Ref));}
        specs.Add(new InstrSpec(OpCodes.Ret));
        Entry(m,specs.ToArray());
    }
    void PatchDiagnostics(){
        // Preserve all old method bodies unless explicit injection/replacement
        // is needed. Never compile the entire older local source over r4.
        Entry(D("Quest3TriggerUIPlugin","Awake",0),new InstrSpec(OpCodes.Ldarg_0),new InstrSpec(OpCodes.Call,D("Q3Diagnostics","Initialize",1)));
        Entry(D("Quest3TriggerUIPlugin","Update",0),new InstrSpec(OpCodes.Ldarg_0),new InstrSpec(OpCodes.Call,D("Q3Diagnostics","Frame",1)));
        Forward("Install","Start");Forward("Tick","Tick");Forward("Shutdown","Stop");
        Entry(D("FastStandbyController","Enter",1),new InstrSpec(OpCodes.Ldc_I4_1),new InstrSpec(OpCodes.Call,D("Q3Watchdog","Standby",1)));
        Entry(D("FastStandbyController","Exit",1),new InstrSpec(OpCodes.Ldc_I4_0),new InstrSpec(OpCodes.Call,D("Q3Watchdog","Standby",1)));
        var bracket=Dest("SceneLoadAccelerator").Fields.Single(x=>x.Name=="_bracketNow");
        int bracketStores=0;
        foreach(var m in Dest("SceneLoadAccelerator").Methods.Where(x=>x.HasBody))
            foreach(var i in m.Body.Instructions.ToArray()){
                var f=i.Operand as FieldReference;
                if(i.OpCode==OpCodes.Stsfld&&f!=null&&f.FullName==bracket.FullName){
                    After(m,i,new InstrSpec(OpCodes.Ldsfld,bracket),new InstrSpec(OpCodes.Call,D("Q3Watchdog","PublishBracket",1)));++bracketStores;
                }
            }
        if(bracketStores<3)throw new Exception("missing bracket stores "+bracketStores);
        Guard(D("CharacterLoadTrace","Active",0),"get_Verbose",true);
        Guard(D("CharacterLoadTrace","Install",0),"get_Verbose",false);
        Guard(D("ItemBuildProbe","Before",1),"get_ItemTraceAllowed",false,true);
        var up=D("Quest3TriggerUIPlugin","UpdateInner",0);
        var snaps=up.Body.Instructions.Where(i=>Calls(i,"MemoryProbe","Snapshot")).ToArray();
        if(snaps.Length!=1)throw new Exception("periodic memory snapshot anchor count "+snaps.Length);
        snaps[0].OpCode=OpCodes.Call;snaps[0].Operand=D("Q3Diagnostics","PeriodicMemorySnapshot",1);
        Guard(D("UiAssistHudLink","LogPressMiss",2),"get_Verbose",false);
        var row=D("UiAssistHudLink","ResolveScrollListRow",1);
        var logs=row.Body.Instructions.Where(i=>Calls(i,"ManualLogSource","LogInfo")).ToArray();
        if(logs.Length!=2)throw new Exception("row diag log count "+logs.Length);
        foreach(var i in logs){i.OpCode=OpCodes.Call;i.Operand=D("Q3Diagnostics","FineLog",2);}
        // ACE entry: only the actual successful BuildAndShow is marked ready.
        // Capability fallback and LogError paths mark failed before opening
        // the native browser/clothing tab.
        var ace=D("SceneQuickActions","OpenUiAssistClothingEditor",1);
        Entry(ace,new InstrSpec(OpCodes.Ldstr,"ace"),new InstrSpec(OpCodes.Call,D("Q3Diagnostics","PanelEnter",1)));
        int ready=0,failed=0;
        foreach(var i in ace.Body.Instructions.ToArray()){
            if(Calls(i,"UiAssistAceBinding","BuildAndShow")){After(ace,i,new InstrSpec(OpCodes.Ldstr,"ace"),new InstrSpec(OpCodes.Call,D("Q3Diagnostics","PanelReady",1)));ready++;}
            if(Calls(i,"SceneQuickActions","LogError")||Calls(i,"SceneQuickActions","OpenPersonPanel")){
                Before(ace,i,true,new InstrSpec(OpCodes.Ldstr,"ace"),new InstrSpec(OpCodes.Call,D("Q3Diagnostics","PanelFailed",1)));failed++;
            }
        }
        if(ready!=1||failed<2)throw new Exception("ACE panel anchors "+ready+"/"+failed);
        var browser=Dest("VrPresetBrowser").Methods.Single(x=>x.Name=="OpenInternal");
        Entry(browser,new InstrSpec(OpCodes.Ldstr,"browser"),new InstrSpec(OpCodes.Call,D("Q3Diagnostics","PanelEnter",1)));
        foreach(var i in browser.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
            Before(browser,i,true,new InstrSpec(OpCodes.Ldstr,"browser"),new InstrSpec(OpCodes.Call,D("Q3Diagnostics","PanelReady",1)));
        // Native browser exceptions should remain visible; no new broad
        // exception handler is added. Missing ready marker is meaningful.
        Console.WriteLine("DIAGNOSTIC_INJECTION_PASS bracketStores="+bracketStores+" aceReady="+ready+" aceFallback="+failed);
    }
    void RemoveUnusedOldRefs(){
        foreach(var reference in dst.AssemblyReferences.Where(x=>x.Name.StartsWith("Quest3TriggerUI_payload_",StringComparison.Ordinal)).ToArray()){
            if(dst.GetTypeReferences().Any(x=>x.Scope!=null&&x.Scope.Name==reference.Name))throw new Exception("Live stale reference "+reference.FullName);
            dst.AssemblyReferences.Remove(reference);
        }
    }
    void Run(string baseDll,string donor,string output,string managed,string bepin){
        var resolver=new DefaultAssemblyResolver();resolver.AddSearchDirectory(managed);resolver.AddSearchDirectory(bepin);
        var rp=new ReaderParameters{AssemblyResolver=resolver};
        using(var a=AssemblyDefinition.ReadAssembly(baseDll,rp))using(var b=AssemblyDefinition.ReadAssembly(donor,rp)){
            src=b.MainModule;dst=a.MainModule;ns=Source("UiAssistHudLink").Namespace;
            foreach(var t in All(dst.Types))destTypes[t.FullName]=t;
            foreach(string type in new[]{"FreezeWatchState","Q3Watchdog","Q3Diagnostics"})
                CloneType(Source(type),false);
            while(bodies.Count>0){var sm=bodies.Dequeue();Body(sm,methods[sm]);}
            PatchDiagnostics();
            RemoveUnusedOldRefs();
            a.Write(output);Console.WriteLine("SELECTIVE_OVERLAY_PASS cloned methods="+methods.Count+" fields="+fields.Count+" types="+newTypes.Count);
        }
    }
    static int Main(string[] args){try{new DiagnosticOverlay().Run(args[0],args[1],args[2],args[3],args[4]);return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
}