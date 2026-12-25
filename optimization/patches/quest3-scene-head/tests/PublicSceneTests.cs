using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading; using SimpleJSON;
namespace UnityEngine { public class WaitForSecondsRealtime { public WaitForSecondsRealtime(float x){} } public static class Time {public static float realtimeSinceStartup;} public static class Debug {public static void Log(object s){Console.WriteLine(s);} } }
namespace BepInEx { public static class Paths {public static string GameRootPath;} public class BaseUnityPlugin { public Configuration.ConfigFile Config=new Configuration.ConfigFile(); public virtual void StartCoroutine(IEnumerator e){} } }
namespace BepInEx.Configuration {
 public class ConfigEntry<T>{public T Value;}
 public class ConfigFile {public ConfigEntry<T> Bind<T>(string a,string b,T v,string c){return new ConfigEntry<T>{Value=v};}}
}
namespace HarmonyLib { public static class AccessTools {public static object Method(Type t,string n,Type[] a){return null;}} public class Harmony {public void Patch(object m,HarmonyMethod prefix){} } public class HarmonyMethod {public int priority;public HarmonyMethod(Type t,string n){}} public static class Priority {public const int First=0;} } namespace MVR.FileManagement {public static class CacheManager {public static string Root; public static string GetCacheDir(){return Root;}}}
public class JSONStorable {public T GetComponentInChildren<T>(bool x) where T:new(){return new T();}public T[] GetComponentsInChildren<T>(bool x) where T:new(){return new[]{new T()};}}
public class DAZSkinWrap {}
public class DAZDynamicItem:JSONStorable {public string uid;public bool active;}
public class DAZClothingItem:DAZDynamicItem{}
public class DAZHairGroup:DAZDynamicItem{}
public class DAZCharacterSelector:JSONStorable {public object selectedCharacter=new object();public DAZClothingItem[] clothingItems=new DAZClothingItem[0];public DAZHairGroup[] hairItems=new DAZHairGroup[0];}
public class Atom {public string uid="Person",type="Person";public DAZCharacterSelector selector=new DAZCharacterSelector();public Dictionary<string,string> State;public JSONStorable GetStorableByID(string id){return selector;} }
public class SuperController {public static SuperController singleton;public bool isLoading;public JSONClass loadJson;public string LoadedSceneName;public List<Atom> Atoms=new List<Atom>();public List<Atom> GetAtoms(){return Atoms;}public static void LogMessage(string x){} }
namespace Quest3TriggerUI {
 public class Quest3TriggerUIPlugin : BepInEx.BaseUnityPlugin {public static Quest3TriggerUIPlugin Instance=new Quest3TriggerUIPlugin();
 public override void StartCoroutine(IEnumerator e){try{int n=0;while(e.MoveNext()){if(e.Current is IEnumerator)StartCoroutine((IEnumerator)e.Current);UnityEngine.Time.realtimeSinceStartup+=.1f;Thread.Sleep(1);if(++n>10000)throw new Exception("runaway");}}finally{var d=e as IDisposable;if(d!=null)d.Dispose();}}}
 static class GenBridge {internal static object Claim(string k){return null;}internal static void Publish(string k,object v){}}
 static class VrHaptics {internal static void Confirm(){}}
 static class UiAssistHudLink {internal static bool UndoEffectsReady(Atom a,string t){return true;}internal static void RestoreUndoEffects(Atom a,string t){a.State["effects"]=t;}}
 static class SuiteSceneSnapshot { internal static JSONClass Geometry(JSONClass s){var rows=s==null?null:s["storables"] as JSONArray;if(rows!=null)foreach(JSONNode row in rows)if(row["id"].Value=="geometry")return row.AsObject;return null;} internal static int Captures,Restores;internal static bool HasPending(Atom a){return false;}internal static string Encode(JSONNode n){return n.ToString();}internal static Dictionary<string,string> AuditCombinedCapture(Atom a){Captures++;return new Dictionary<string,string>(a.State);}
 internal static void RestorePersistent(Atom a,Dictionary<string,string>d){Restores++;a.State=new Dictionary<string,string>(d);a.selector.clothingItems=Items(d["ClothingPresets"],"clothing").Select(x=>new DAZClothingItem{uid=x,active=true}).ToArray();a.selector.hairItems=Items(d["HairPresets"],"hair").Select(x=>new DAZHairGroup{uid=x,active=true}).ToArray();}
 static IEnumerable<string> Items(string json,string f){foreach(JSONNode x in JSON.Parse(json)["storables"][0][f].AsArray)if(x["enabled"].AsBool)yield return x["id"];}
 }
 class Tests {
 static void Check(bool b,string n){if(!b)throw new Exception(n);}
 static JSONClass Source(){return JSON.Parse("{\"atoms\":[{\"id\":\"Person\",\"type\":\"Person\",\"storables\":[{\"id\":\"geometry\",\"character\":\"original\"}]}]}").AsObject;}
 static Dictionary<string,string> State(string v){return new Dictionary<string,string>{{"AppearancePresets","{\"storables\":[{\"id\":\"geometry\",\"character\":\""+v+"\"}]}"},{"ClothingPresets","{\"storables\":[{\"id\":\"geometry\",\"clothing\":[{\"id\":\""+v+"_clothes\",\"enabled\":true}]}]}"},{"HairPresets","{\"storables\":[{\"id\":\"geometry\",\"hair\":[{\"id\":\""+v+"_hair\",\"enabled\":true}]}]}"},{"effects","[]"},{"tracking","{}"}};}
 static void Reload(SuperController sc,Atom a,string native){SuiteSceneMemory.BeforeSceneLoad();sc.isLoading=true;SuiteSceneMemory.Tick();sc.isLoading=false;sc.loadJson=Source();SuiteSceneSnapshot.RestorePersistent(a,State(native));UnityEngine.Time.realtimeSinceStartup+=2;SuiteSceneMemory.Tick();}
 static int Main(string[] args){AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{string f=Path.Combine(Path.Combine(Environment.GetEnvironmentVariable("VAM_ROOT"),"VaM_Data/Managed"),new System.Reflection.AssemblyName(e.Name).Name+".dll");return File.Exists(f)?System.Reflection.Assembly.LoadFrom(f):null;};return Run(args);} static int Run(string[] args){try{
 string root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);BepInEx.Paths.GameRootPath=root;MVR.FileManagement.CacheManager.Root=root;
 var sc=new SuperController{LoadedSceneName="Saves/scene/a.json",isLoading=true};SuperController.singleton=sc;var atom=new Atom();sc.Atoms.Add(atom);
 string key=SuiteSceneMemory.SceneKey(sc.LoadedSceneName),latest=SuiteSceneStore.FilePath(Path.Combine(root,"Quest3TriggerUI/SceneAppearance"),key,atom.uid);
 string original=SuiteSceneStore.FilePath(Path.Combine(root,"Saves/PluginData/Quest3TriggerUI/SceneOriginals-v2"),key,atom.uid);
 // seed an old cache before the first load with this version
 var record=new JSONClass();record["schema"].AsInt=1;record["scene"]=key;record["person"]=atom.uid;record["type"]="Person";var parts=new JSONClass();record["sections"]=parts;foreach(var pair in State("oldSaved"))parts[pair.Key]=pair.Value;
 SuiteSceneStore.WriteLatest(latest,record.ToString());
 SuiteSceneMemory.Attach(Quest3TriggerUIPlugin.Instance,new HarmonyLib.Harmony());SuiteSceneMemory.Tick();sc.isLoading=false;sc.loadJson=Source();SuiteSceneSnapshot.RestorePersistent(atom,State("original"));UnityEngine.Time.realtimeSinceStartup+=2;SuiteSceneMemory.Tick();
 Check(File.ReadAllText(original).Contains("original_clothes"),"original captured before saved replay");Check(atom.State["HairPresets"].Contains("oldSaved_hair"),"legacy cache replay");
 string pristine=File.ReadAllText(original),saved=File.ReadAllText(latest);
 for(int i=0;i<3;i++){SuiteSceneMemory.ResetCurrent();Check(atom.selector.clothingItems[0].uid=="original_clothes"&&atom.selector.hairItems[0].uid=="original_hair","repeat reset retains original items");Check(File.ReadAllText(original)==pristine&&File.ReadAllText(latest)==saved,"separate immutable baseline");}
 SuiteSceneSnapshot.RestorePersistent(atom,State("edited"));SuiteSceneMemory.SaveCurrent();Check(File.ReadAllText(latest).Contains("edited_clothes"),"save edit");Reload(sc,atom,"differentNative");Check(File.ReadAllText(original)==pristine,"reload preserves first baseline");Check(atom.State["HairPresets"].Contains("edited_hair"),"replay latest");SuiteSceneMemory.ResetCurrent();Check(atom.State["HairPresets"].Contains("original_hair"),"reset first never latest");
 SuiteSceneMemory.ToggleSaving();Check(!SuiteSceneMemory.SavingEnabled,"toggle off");saved=File.ReadAllText(latest);SuiteSceneSnapshot.RestorePersistent(atom,State("offEdit"));SuiteSceneMemory.SaveCurrent();SuiteSceneMemory.SaveBoundary();Check(File.ReadAllText(latest)==saved,"off blocks manual and auto save");Reload(sc,atom,"nativeOff");Check(atom.State["HairPresets"].Contains("nativeOff_hair"),"off blocks saved replay");SuiteSceneMemory.ResetCurrent();Check(atom.State["HairPresets"].Contains("original_hair"),"reset independent of saving");SuiteSceneMemory.ToggleSaving();Check(SuiteSceneMemory.SavingEnabled,"toggle on");Check(!SuiteSceneStore.WriteOriginal(original,"bad"),"write once");Check(File.ReadAllText(original)==pristine,"unchanged original");
 Console.WriteLine("SCENE_ORIGINAL_PASS legacy migration, 3 resets, clothing+hair, repeated scene load, immutable initial snapshot, disabled save/replay, reset independent");return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
 }
}