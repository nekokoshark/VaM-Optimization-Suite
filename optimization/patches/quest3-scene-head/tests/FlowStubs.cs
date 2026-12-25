// Isolated engine boundary doubles. The production Apply/Split/Mask source is compiled unchanged.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using SimpleJSON;
public enum DAZMorphFormulaTargetType { MorphValue, BoneCenterX, BoneCenterY, BoneCenterZ, OrientationX, OrientationY, OrientationZ, GeneralScale, ScaleX, ScaleY, ScaleZ, MCM, MCMMult, RotationX, RotationY, RotationZ }
public class DAZMorphFormula { public string target; public DAZMorphFormulaTargetType targetType; public float multiplier; }
public class DAZMorphVertex { public int vertex; public Vector3 delta; }
public class DAZMorph
{
    public DAZMorphBank morphBank;
    public DAZMorphSubBank morphSubBank;
    public string uid, morphName, displayName, metaLoadPath, deltasLoadPath, region, group;
    public string resolvedDisplayName { get { return displayName; } }
    public bool disable, isPoseControl, isDriven, deltasLoaded, visible, isRuntime;
    public bool hasMCMFormulas { get { foreach(var f in formulas)if(f.targetType==DAZMorphFormulaTargetType.MCM||f.targetType==DAZMorphFormulaTargetType.MCMMult)return true;return false; } }
    public int numDeltas;
    public DAZMorphVertex[] deltas;
    public DAZMorphFormula[] formulas = new DAZMorphFormula[0];
    public float morphValue, min=-1f, max=1f;
    public float morphValueAdjustLimits { get { return morphValue; } set { morphValue=value;min=Math.Min(min,value);max=Math.Max(max,value); } }
    public void LoadDeltas() { if(deltas==null&&numDeltas>0)throw new IOException("Missing delta fixture");deltasLoaded=true; }
    public JSONClass GetMetaJSON()
    {
        JSONClass n=new JSONClass();n["id"]=morphName;n["displayName"]=displayName;n["region"]=region;n["group"]=group;
        n["numDeltas"].AsInt=numDeltas;n["min"].AsFloat=min;n["max"].AsFloat=max;n["isPoseControl"].AsBool=isPoseControl;
        JSONArray fs=new JSONArray();foreach(var f in formulas){JSONClass x=new JSONClass();x["target"]=f.target;x["targetType"]=f.targetType.ToString();x["multiplier"].AsFloat=f.multiplier;fs.Add(x);}n["formulas"]=fs;return n;
    }
}
public class DAZMesh { public int numBaseVertices=21556; }
public class DAZMorphSubBank
{
    public readonly List<DAZMorph> runtimeMorphs = new List<DAZMorph>();
    public readonly List<DAZMorph> combinedMorphs = new List<DAZMorph>();
    public bool failCompletion;
    public void CompleteRuntimeMorphAdd() { RebuildMorphsByNameAndUid(); }
    public void RebuildMorphsByNameAndUid()
    {
        if(failCompletion)return;
        combinedMorphs.Clear();var seen=new HashSet<string>();
        foreach(var m in runtimeMorphs)if(seen.Add(m.uid))combinedMorphs.Add(m);
    }
}
public class DAZMorphBank
{
    public string autoImportFolder, geometryId="female";
    public DAZMesh connectedMesh=new DAZMesh();
    public List<DAZMorph> morphs=new List<DAZMorph>();
    public readonly DAZMorphSubBank subBank = new DAZMorphSubBank();
    public DAZMorph GetMorphByUid(string uid) { foreach(var m in morphs)if(m.uid==uid)return m;return null; }
    public DAZMorph GetMorph(string id) { foreach(var m in morphs)if(m.morphName==id)return m;return null; }
    public bool AddMorphUsingSubBanks(DAZMorph m) { m.morphBank=this;m.morphSubBank=subBank;if(m.isRuntime)subBank.runtimeMorphs.Add(m);else morphs.Add(m);return true; }
    public bool LoadTransientMorphs(string path) { return false; }
    public void RebuildAllLookups() { morphs.RemoveAll(delegate(DAZMorph m){return m.isRuntime;});morphs.AddRange(subBank.combinedMorphs); }
    public T[] GetComponentsInChildren<T>(bool ignored) { return (T[])(object)new[]{subBank}; }
}
public class GenerateDAZMorphsControlUI { public void ResyncMorphs(){} public void ForceCategoryRefresh(){} }
public class JSONStorable {}
public class DAZCharacterSelector : JSONStorable
{
    public DAZMorphBank morphBank1,morphBank2,morphBank3;
    public GenerateDAZMorphsControlUI morphsControlUI=new GenerateDAZMorphsControlUI(),morphsControlUIAlt;
    public bool failRefresh;
    private void ResyncMorphRegistry(){if(failRefresh)throw new Exception("Injected refresh failure");}
}
public class Atom
{
    public string uid="Woman",gender="Female";public DAZCharacterSelector selector;
    public object skin=new object(),hair=new object(),clothes=new object(),pose=new object();
    public JSONStorable GetStorableByID(string id) { if(id!="geometry")throw new Exception("Unexpected storable write: "+id);return selector; }
}
public class SuperController
{
    public static SuperController singleton=new SuperController(); public bool isLoading;public Atom atom;
    public Atom GetAtomByUid(string uid){return atom!=null&&atom.uid==uid?atom:null;}
}
namespace MVR.FileManagement
{
    public static class FileManager
    {
        public static string ReadAllText(string path,bool ignored){return File.ReadAllText(path);}
        public static string NormalizeID(string uid){return uid.Replace('\\','/');}
    }
}
namespace Quest3TriggerUI { internal static class SceneQuickActions { internal static bool IsGender(Atom a,string gender){return a.gender==gender;} } }

namespace Quest3TriggerUI {
 internal static class Quest3TriggerUIPlugin { internal static TestLogger Log = new TestLogger(); }
 internal class TestLogger { internal string Last; internal void LogWarning(string text){Last=text;} }
}
