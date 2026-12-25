using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using SimpleJSON;
using Quest3TriggerUI;

internal static class McmFlowTests
{
    static int checks;
    static void Check(bool value, string message) { checks++; if (!value) throw new Exception(message); }
    static void Equal(float a, float b, string message) { Check(Math.Abs(a-b)<0.000001f,message); }
    static DAZMorph Make(DAZMorphBank bank,string name,float face,float body,float value)
    {
        var ds=new List<DAZMorphVertex>();
        if(face!=0)ds.Add(new DAZMorphVertex{vertex=61,delta=new Vector3(face,0,0)});
        if(body!=0)ds.Add(new DAZMorphVertex{vertex=0,delta=new Vector3(body,0,0)});
        var m=new DAZMorph{uid=name,morphName=name,displayName=name,morphValue=value,deltas=ds.ToArray(),numDeltas=ds.Count,deltasLoaded=true};
        bank.AddMorphUsingSubBanks(m);return m;
    }
    static DAZMorphFormula F(DAZMorphFormulaTargetType type,string name)
    {return new DAZMorphFormula{targetType=type,target=name,multiplier=1f};}
    static void Save(string path,params object[] pairs)
    {
        var root=new JSONClass();var ss=new JSONArray();var g=new JSONClass();g["id"]="geometry";var rows=new JSONArray();
        for(int i=0;i<pairs.Length;i+=2){var r=new JSONClass();r["uid"]=(string)pairs[i];r["value"].AsFloat=(float)pairs[i+1];rows.Add(r);}
        g["morphs"]=rows;ss.Add(g);root["storables"]=ss;File.WriteAllText(path,root.ToString());
    }
    static float Sum(DAZMorphBank b,int vertex)
    {float n=0;foreach(var m in b.morphs)foreach(var d in m.deltas)if(d.vertex==vertex)n+=d.delta.x*m.morphValue;return n;}
    static void NativeMcmStep(DAZMorph m)
    {
        // Same ordered assignment/product as native ApplyMorphsInternal.
        foreach(var f in m.formulas)
        {
            var input=m.morphBank.GetMorph(f.target);
            if(f.targetType==DAZMorphFormulaTargetType.MCM)m.morphValue=input==null?0:input.morphValue*f.multiplier;
            if(f.targetType==DAZMorphFormulaTargetType.MCMMult&&input!=null)m.morphValue*=input.morphValue;
        }
    }
    static bool ApplyFails(Atom a,string path)
    {try{PresetMorphSections.Apply(a,path,true);return false;}catch(InvalidOperationException e){return e.Message.Contains("动态校正");}}
    static int Run(string[] args)
    {
        string mode=args[0],root=Path.GetFullPath(args[1]);Directory.CreateDirectory(root);
        var b=new DAZMorphBank{autoImportFolder=root+"/female"};var a=new Atom{selector=new DAZCharacterSelector{morphBank1=b}};SuperController.singleton.atom=a;
        var old=Make(b,"old",.1f,.2f,1);var face=Make(b,"face",.3f,0,0);var body=Make(b,"body",0,.4f,0);
        var pose=Make(b,"expression",0,0,.5f);pose.isPoseControl=true;
        var correct=Make(b,"correct",.02f,0,0);correct.formulas=new[]{F(DAZMorphFormulaTargetType.MCM,"face"),F(DAZMorphFormulaTargetType.MCMMult,"expression")};
        var unused=Make(b,"bodyCorrective",0,.03f,0);unused.formulas=new[]{F(DAZMorphFormulaTargetType.MCM,"body")};
        string path=root+"/source.vap";Save(path,"face",.8f,"body",.7f);
        if(mode=="baseline")
        {
            Check(ApplyFails(a,path),"baseline must reproduce false rejection");Equal(old.morphValue,1,"baseline retains appearance");
            correct.formulas=new DAZMorphFormula[0];
            Check(ApplyFails(a,path),"baseline also blocks on ignored body dependency");
            Console.WriteLine("BASELINE_PASS pureFaceBlocked=True ignoredBodyDependencyBlocked=True appearanceUnchanged=True");return 0;
        }
        PresetMorphSections.Apply(a,path,true);NativeMcmStep(correct);
        Equal(face.morphValue,.8f,"native identity retained");Equal(body.morphValue,0,"incoming body ignored");
        Equal(Sum(b,0),.2f,"current body retained");Equal(correct.morphValue,.4f,"native corrective remains linked");
        pose.morphValue=.25f;NativeMcmStep(correct);Equal(correct.morphValue,.2f,"expression remains dynamic");
        for(int i=0;i<3;i++)PresetMorphSections.Apply(a,path,true);
        Equal(face.morphValue,.8f,"idempotent native value");Equal(Sum(b,0),.2f,"idempotent body");
        Save(path);PresetMorphSections.Apply(a,path,true);NativeMcmStep(correct);Equal(correct.morphValue,0,"old correction removed natively");
        var merged=Make(b,"merged",.5f,.6f,0);var gate=Make(b,"otherCharacter",0,0,0);
        var dormant=Make(b,"dormant",.01f,0,0);dormant.formulas=new[]{F(DAZMorphFormulaTargetType.MCM,"merged"),F(DAZMorphFormulaTargetType.MCMMult,"otherCharacter")};
        Save(path,"merged",1f);PresetMorphSections.Apply(a,path,true);Equal(Sum(b,61),.5f,"inactive unrelated character does not block merged split");
        dormant.formulas=new[]{F(DAZMorphFormulaTargetType.MCM,"otherCharacter"),F(DAZMorphFormulaTargetType.MCMMult,"merged")};
        PresetMorphSections.Apply(a,path,true);Equal(Sum(b,61),.5f,"zero base assignment also disables correction");
        dormant.formulas=new[]{F(DAZMorphFormulaTargetType.MCM,"otherCharacter"),F(DAZMorphFormulaTargetType.MCM,"merged")};
        Check(ApplyFails(a,path),"later MCM assignment overrides earlier zero");
        dormant.formulas=new[]{F(DAZMorphFormulaTargetType.MCM,"otherCharacter"),F(DAZMorphFormulaTargetType.MCMMult,"merged")};
        float beforeFace=Sum(b,61),beforeBody=Sum(b,0);gate.morphValue=1;
        Check(ApplyFails(a,path),"real merged dynamic correction must remain atomic");Equal(Sum(b,61),beforeFace,"failure face atomic");Equal(Sum(b,0),beforeBody,"failure body atomic");
        gate.morphValue=0;gate.isPoseControl=true;Check(ApplyFails(a,path),"zero expression is not a permanently dormant gate");
        Console.WriteLine("MODIFIED_PASS checks="+checks+" nativeIdentity=True dynamicExpression=True ignoredBody=True dormantGate=True mergedGuardAtomic=True");return 0;
    }
    static int Main(string[] args)
    {
        string game=Environment.GetEnvironmentVariable("VAM_ROOT");
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object o,ResolveEventArgs e){string p=Path.Combine(game,"VaM_Data/Managed",new System.Reflection.AssemblyName(e.Name).Name+".dll");return File.Exists(p)?System.Reflection.Assembly.LoadFrom(p):null;};
        try{return Run(args);}catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
