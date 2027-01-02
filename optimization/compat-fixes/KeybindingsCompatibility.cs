using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx;
using HarmonyLib;

namespace Aery.VaM {
 [BepInPlugin("aery.vam.keybindings.lifecycle", "VaM Keybindings lifecycle compatibility", "1.0.0")]
 public sealed class KeybindingsCompatibility : BaseUnityPlugin {
  void Awake(){RemoteCleanup.Install(message=>Logger.LogInfo(message));}
  void OnDestroy(){RemoteCleanup.Stop();}
 }
 internal static class RemoteCleanup {
  private const string Id="aery.vam.keybindings.lifecycle";
  private const string AssemblyPrefix="MVRPlugin_AcidBubbles_Keybindings_22__Custom_Scripts_AcidBubbles_Keybindings_Keybindings_cslist_";
  private const string RemoveHash="8D98892729E4C1B810AC7C554CE98F8CC59A82304910E66865064B51F1303E4E";
  private const string NamesHash="331C0058739A35B44BAA268739EFBB8404D8261EC06DF33242106E0F4354B571";
  private const string RegistrationHash="DF971F8B6A824672977EBE52634183FF5C07F35486F8A89903E98A37B4897184";
  private const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
  private static readonly object Gate=new object();
  private static readonly Dictionary<MethodBase,Schema> Patched=new Dictionary<MethodBase,Schema>();
  private static bool installed;
  private static MethodBase wrapper;
  private static Action<string> log;
  private sealed class Schema {
   internal FieldInfo Actions,Analogs,History,Names;
   internal MethodInfo Storable,ClearSelection;
  }
  private sealed class Edit {
   internal IDictionary Map;
   internal object Key;
   internal IList List;
   internal List<int> Indices=new List<int>();
  }
  internal static void Install(Action<string> logger){
   lock(Gate){
    if(installed)return;
    log=logger;installed=true;
    try{
     wrapper=typeof(DynamicCSharp.ScriptAssembly).GetConstructor(All,null,new[]{typeof(DynamicCSharp.ScriptDomain),typeof(Assembly)},null);
     if(wrapper==null)throw new MissingMethodException("ScriptAssembly wrapper");
     new Harmony(Id).Patch(wrapper,postfix:new HarmonyMethod(typeof(RemoteCleanup),"Wrapped"));
     foreach(Assembly asm in AppDomain.CurrentDomain.GetAssemblies())Register(asm);
    }catch(Exception e){Log("Keybindings22 lifecycle install refused: "+e.Message);Stop();}
   }
  }
  private static void Wrapped(Assembly __1){lock(Gate){if(installed)Register(__1);}}
  private static void Log(string message){try{if(log!=null)log(message);}catch{}}
  private static void UnpatchOwn(MethodBase target,string name){
   if(target==null)return;
   try{new Harmony(Id).Unpatch(target,typeof(RemoteCleanup).GetMethod(name,All));}
   catch(Exception e){Log("Keybindings22 lifecycle rollback failed: "+e.Message);}
  }
  private static string Hash(MethodInfo m){
   if(m==null||m.GetMethodBody()==null)return "";
   using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(m.GetMethodBody().GetILAsByteArray())).Replace("-","");
  }
  private static void Register(Assembly asm){
   if(asm==null||asm is System.Reflection.Emit.AssemblyBuilder)return;
   MethodInfo target=null;
   try{
    if(!asm.GetName().Name.StartsWith(AssemblyPrefix,StringComparison.Ordinal))return;
    Type t=asm.GetType("RemoteCommandsManager",false), invoker=asm.GetType("ICommandInvoker",false);
    if(t==null||invoker==null)return;
    target=t.GetMethod("Remove",All,null,new[]{typeof(JSONStorable)},null);
    var names=t.GetMethod("get_names",All);
    var registration=t.GetMethod("TryRegister",All,null,new[]{typeof(JSONStorable),typeof(ICollection)},null);
    if(target==null||target.ReturnType!=typeof(void)||Hash(target)!=RemoveHash||Hash(names)!=NamesHash||Hash(registration)!=RegistrationHash){
     Log("Keybindings22 lifecycle patch skipped: method contract differs");return;
    }
    if(Patched.ContainsKey(target))return;
    var s=new Schema{Actions=t.GetField("_actionCommandsByName",All),Analogs=t.GetField("_analogCommandsByName",All),History=t.GetField("_selectionHistoryManager",All),Names=t.GetField("<names>k__BackingField",All),Storable=invoker.GetMethod("get_storable")};
    if(s.Actions==null||s.Analogs==null||s.History==null||s.Names==null||s.Storable==null||
        !typeof(IDictionary).IsAssignableFrom(s.Actions.FieldType)||!typeof(IDictionary).IsAssignableFrom(s.Analogs.FieldType)||
        s.Names.FieldType!=typeof(List<string>)||s.Storable.ReturnType!=typeof(JSONStorable))throw new MissingFieldException("Keybindings22 field schema differs");
    s.ClearSelection=s.History.FieldType.GetMethod("Clear",All,null,new[]{typeof(JSONStorable)},null);
    if(s.ClearSelection==null)throw new MissingMethodException("Keybindings22 selection clear");
    Patched.Add(target,s);
    new Harmony(Id).Patch(target,prefix:new HarmonyMethod(typeof(RemoteCleanup),"BeforeRemove"));
    Log("Keybindings22 lifecycle compatibility installed");
   }catch(Exception e){
    if(target!=null && Patched.ContainsKey(target)){
      UnpatchOwn(target,"BeforeRemove");Patched.Remove(target);
    }
    Log("Keybindings22 lifecycle patch refused: "+e.Message);
   }
  }
  private static void Plan(IDictionary map,Schema s,JSONStorable owner,List<Edit> edits){
   foreach(DictionaryEntry item in map){
    IList list=(IList)item.Value;
    var edit=new Edit{Map=map,Key=item.Key,List=list};
    for(int i=0;i<list.Count;i++){
     object entry=list[i];
     if(entry!=null && Object.ReferenceEquals(s.Storable.Invoke(entry,null),owner))edit.Indices.Add(i);
    }
    if(edit.Indices.Count!=0 || list.Count==0)edits.Add(edit);
   }
  }
  private static bool BeforeRemove(object __instance,JSONStorable __0,MethodBase __originalMethod){
   Schema s;lock(Gate)if(!Patched.TryGetValue(__originalMethod,out s))return true;
   // Broadcast delivers the same managed provider object. Never use Unity's destroyed-object null semantics to identify ownership.
   if(Object.ReferenceEquals(__0,null))return false;
   var action=(IDictionary)s.Actions.GetValue(__instance);
   var analog=(IDictionary)s.Analogs.GetValue(__instance);
   var names=(List<string>)s.Names.GetValue(__instance);
   var edits=new List<Edit>();
   Plan(action,s,__0,edits);Plan(analog,s,__0,edits);
   foreach(Edit edit in edits){
    for(int i=edit.Indices.Count-1;i>=0;i--)edit.List.RemoveAt(edit.Indices[i]);
    if(edit.List.Count==0)edit.Map.Remove(edit.Key);
   }
   // Original full registration already rebuilds names from action keys, sorted. Preserve still-valid names even when an analog key shares one.
   names.Clear();foreach(string key in action.Keys)names.Add(key);names.Sort();
   s.ClearSelection.Invoke(s.History.GetValue(__instance),new object[]{__0});
   return false;
  }
  internal static void Stop(){
   lock(Gate){
    if(!installed)return;
    installed=false;
    foreach(var target in Patched.Keys)UnpatchOwn(target,"BeforeRemove");
    if(wrapper!=null){UnpatchOwn(wrapper,"Wrapped");wrapper=null;}
    Patched.Clear();log=null;
   }
  }
 }
}
