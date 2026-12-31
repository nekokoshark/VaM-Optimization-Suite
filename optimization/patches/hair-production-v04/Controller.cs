using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using MVR.FileManagement;
using UnityEngine;
using GPUTools.Hair.Scripts.Runtime.Render;
using HarmonyLib;
using Aery.HairMagic.Host;

namespace Aery.OnePassHairControl {
 [BepInPlugin("aery.onepasshair.control","Aery OnePassHair Control","1.0.0")]
 public sealed class Controller : BaseUnityPlugin {
  const string Url="Sally.OnePassHair.4:/Custom/Scripts/Sally/OnePassHair/OnePassHair.cs";
  const string Package="Sally.OnePassHair.4.var";
  const string PackageSha="0A6C29F37B17716FD9B4232B9E69E5DEE7362CE28B92CE2F5A88E4A2C87BE604";
  const string Label="Aery VR Hair Optimization (managed)";
  const string ScriptType="Sally.OnePassHair";
  static Controller instance;
  ConfigEntry<string> mode,samples; ConfigEntry<bool> realistic,smooth,hmRealistic,hmNear,hmFar,hmPrecise; ConfigEntry<int> hmSteady; HairMagicHostService hm; SuperController watched; bool hmDirty=true;
  MVRPluginManager manager;
  MVRPlugin slot;
  MVRScript script;
  bool busy,shutdown,booted;
  float next;
  string failure;
  static readonly FieldInfo Plugins=typeof(MVRPluginManager).GetField("plugins",BindingFlags.Instance|BindingFlags.NonPublic);
  void Awake(){
   instance=this;
   mode=Config.Bind("Hair","Mode","A9","A9, OnePassHair or HairMagic (mutually exclusive)"); samples=Config.Bind("OnePassHair","ShadowSamples","9"); hmRealistic=Config.Bind("HairMagic","RealisticLighting",true);hmSteady=Config.Bind("HairMagic","SteadyShadows",3);hmNear=Config.Bind("HairMagic","SmoothNear",false);hmFar=Config.Bind("HairMagic","SmoothFar",false);hmPrecise=Config.Bind("HairMagic","PreciseTranslucence",false); hm=new HairMagicHostService(delegate(string text){Logger.LogInfo(text);});
   realistic=Config.Bind("Hair","Realistic",false);
   smooth=Config.Bind("Hair","SmoothStrands",false);
   StartCoroutine(Boot());
  }
  static bool Alive(Controller c){return !ReferenceEquals(c,null)&&!c.shutdown;}
  static bool IsOPH(MVRScript s){return s!=null&&s.GetType().FullName==ScriptType;}
  MVRPluginManager FindManager(){
   var sc=SuperController.singleton;if(sc==null||sc.isLoading)return null;
   var preset=sc.sessionPresetManagerControl;
   if(preset!=null&&preset.containingAtom!=null){
    var manager=preset.containingAtom.GetStorableByID("PluginManager") as MVRPluginManager;
    if(manager!=null)return manager;
   }
   foreach(var atom in sc.GetAtoms())if(atom!=null&&atom.type=="SessionPluginManager"){
    var m=atom.GetStorableByID("PluginManager") as MVRPluginManager;if(m!=null)return m;
   }
   MVRPluginManager candidate=null;
   foreach(var m in Resources.FindObjectsOfTypeAll<MVRPluginManager>())
    if(m!=null&&m.containingAtom!=null&&m.containingAtom.type=="SessionPluginManager"&&m.gameObject.scene.IsValid()){
     if(candidate!=null&&candidate!=m)return null;candidate=m;
    }
   return candidate;
  }  static MVRScript FindScript(MVRPlugin p){
   if(p==null||p.scriptControllers==null)return null;
   foreach(var c in p.scriptControllers)if(c!=null&&IsOPH(c.script))return c.script;
   return null;
  }
  bool Conflict(MVRScript except){
   foreach(var s in Resources.FindObjectsOfTypeAll<MVRScript>())if(s!=null&&s!=except&&(IsOPH(s)||s.GetType().FullName=="HairMagic.HairMagicPlugin"||s.GetType().FullName.IndexOf("LiveHair",StringComparison.OrdinalIgnoreCase)>=0))return true;
   return false;
  }
  bool FindOwned(MVRPluginManager m){
   if(Plugins==null)throw new InvalidOperationException("Session manager API unavailable");
   var items=Plugins.GetValue(m) as IEnumerable;if(items==null)return false;
   foreach(var item in items){var p=item as MVRPlugin;var s=FindScript(p);if(s!=null&&s.pluginLabelJSON!=null&&s.pluginLabelJSON.val==Label&&p.pluginURLJSON!=null&&p.pluginURLJSON.val==Url){manager=m;slot=p;script=s;return true;}}
   return false;
  }
  bool ExistingPendingSlot(MVRPluginManager m){
   var items=Plugins.GetValue(m) as IEnumerable;
   if(items!=null)foreach(object v in items){var p=v as MVRPlugin;if(p!=null&&!ReferenceEquals(p,slot)&&p.pluginURLJSON!=null&&p.pluginURLJSON.val==Url)return true;}
   return false;
  }  static void ValidatePackage(){
   string path=Path.Combine(Path.Combine(Paths.GameRootPath,"AddonPackages"),Package);
   if(!File.Exists(path))throw new FileNotFoundException("Official OnePassHair 4 package is missing",path);
   using(var file=File.OpenRead(path))using(var sha=SHA256.Create()){
    string hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
    if(hash!=PackageSha)throw new InvalidOperationException("OnePassHair 4 package hash does not match audited author release");
   }
   if(!FileManager.FileExists(Url,false,false))throw new FileNotFoundException("Official OnePassHair 4 is not indexed by VaM");
  }
  static bool Ready(MVRScript s){
   return s!=null&&s.enabledJSON!=null&&s.GetBoolJSONParam("realistic")!=null&&s.GetFloatJSONParam("curveSmoothness")!=null&&s.GetBoolJSONParam("replaceFast")!=null&&s.GetBoolJSONParam("shadows")!=null&&s.GetStringChooserJSONParam("shadowSamples")!=null&&s.GetBoolJSONParam("matchQualityLights")!=null&&s.GetBoolJSONParam("skipBehindHead")!=null&&s.GetBoolJSONParam("useSceneLook")!=null&&s.GetStringJSONParam("status")!=null;
  }
  void ApplyOptions(){
   if(!Ready(script))throw new InvalidOperationException("Official JSON contract mismatch");
   script.GetBoolJSONParam("useSceneLook").val=false;
   script.GetBoolJSONParam("skipBehindHead").val=false;
   script.GetBoolJSONParam("replaceFast").val=true;
   script.GetBoolJSONParam("shadows").val=true;
   script.GetStringChooserJSONParam("shadowSamples").val=samples.Value;
   script.GetBoolJSONParam("matchQualityLights").val=true;
   script.GetBoolJSONParam("realistic").val=realistic.Value;
   script.GetFloatJSONParam("curveSmoothness").val=smooth.Value?1f:0f;
   script.GetFloatJSONParam("shine").val=1f;
   script.GetStringJSONParam("ignoreHair").val="";
  }
  string StatusText(){var s=script;if(s==null)return "";var p=s.GetStringJSONParam("status");return p==null?"":(p.val??"");}
  bool Running {
   get {
    if(!Ready(script)||!script.enabledJSON.val||!script.enabled||!script.gameObject.activeInHierarchy)return false;
    string status=StatusText()??"";
    return (status.StartsWith("Working on ",StringComparison.Ordinal)||status.StartsWith("Ready.",StringComparison.Ordinal))&&Shader.GetGlobalFloat("_OPH_Owner")!=0f;
   }
  }
  void Fail(Exception ex){
   failure=ex.Message;Logger.LogError("OnePassHair control: "+ex);SuperController.LogError("Hair optimization: "+failure);mode.Value="A9";RemoveOwned();if(hm!=null)hm.Disable();
  }
  const string ObserveId="aery.onepasshair.shaderlease";
  Harmony observer;
  bool leaseUnsafe,cleanupFailed;
  sealed class PriorHair {
   internal HairSimControl hair;internal HairRender render;internal MeshRenderer mesh;internal Shader canonical,original;
   internal string type;internal int hairId,renderId,meshId;internal bool enabled,renderSuspend,changed;
  }
  readonly Dictionary<HairRender,PriorHair> leases=new Dictionary<HairRender,PriorHair>();readonly HashSet<Shader> exactOfficialSeen=new HashSet<Shader>();
  static Shader Canonical(HairSimControl h,string type){return type=="Fast"?h.fastShader:h.qualityShader;}
  static bool NativeCompatible(Shader shader,Shader canonical){return shader!=null&&canonical!=null&&(shader==canonical||shader.name.StartsWith("Custom/CodexHair_NATIVE_EARLY_SHADOW_",StringComparison.Ordinal));}
  bool AddLease(HairSimControl h,HairRender r,Shader original){
   if(h==null||r==null||original==null)return false;
   var type=h.GetStringChooserJSONParam("shaderType");if(type==null||type.val!="Quality"&&type.val!="Fast")return false;
   var m=r.GetComponent<MeshRenderer>();if(m==null)return false;Shader canonical=Canonical(h,type.val);
   leases.Add(r,new PriorHair{hair=h,render=r,mesh=m,canonical=canonical,original=original,type=type.val,hairId=h.GetInstanceID(),renderId=r.GetInstanceID(),meshId=m.GetInstanceID(),enabled=m.enabled,renderSuspend=h.renderSuspend});
   return NativeCompatible(original,canonical);
  }
  static Shader SharedShader(HairRender r){
   var m=r==null?null:r.GetComponent<MeshRenderer>();return m==null||m.sharedMaterial==null?null:m.sharedMaterial.shader;
  }
  // The resident optimization leases a camera-only shared material; never let a
  // foreign hair owner inspect/clone it during that transient window.
  MonoBehaviour interiorDriver;
  Camera.CameraCallback interiorBefore;
  void SuspendInterior(){
   if(interiorBefore!=null)return;
   Type t=null;foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){t=a.GetType("VaMHairInterior.Driver",false);if(t!=null)break;}
   if(t==null)return;
   const BindingFlags stat=BindingFlags.Static|BindingFlags.NonPublic;
   const BindingFlags inst=BindingFlags.Instance|BindingFlags.NonPublic;
   var f=t.GetField("current",stat);var before=t.GetMethod("Before",inst,null,new[]{typeof(Camera)},null);var hs=t.GetField("hairs",inst);
   if(f==null||before==null||hs==null)throw new InvalidOperationException("HairInterior lease ABI mismatch");
   var d=f.GetValue(null) as MonoBehaviour;if(d==null)return;
   var dict=hs.GetValue(d) as IDictionary;if(dict==null)throw new InvalidOperationException("HairInterior lease collection mismatch");
   var restore=t.GetMethod("Restore",inst);if(restore==null||restore.GetParameters().Length!=1)throw new InvalidOperationException("HairInterior restore ABI mismatch");
   var cb=(Camera.CameraCallback)Delegate.CreateDelegate(typeof(Camera.CameraCallback),d,before);
   Camera.onPreCull-=cb;interiorDriver=d;interiorBefore=cb;
   try{foreach(var item in dict.Values)restore.Invoke(d,new[]{item});}
   catch{ResumeInterior();throw;}
   Logger.LogInfo("HairInterior camera material lease suspended for alternate hair mode");
  }
  void ResumeInterior(){
   if(interiorBefore==null)return;
   if(interiorDriver!=null)Camera.onPreCull+=interiorBefore;
   interiorDriver=null;interiorBefore=null;
   Logger.LogInfo("HairInterior camera material lease resumed");
  }
  void CheckStockForOPH(){
   leases.Clear();exactOfficialSeen.Clear();leaseUnsafe=cleanupFailed=false;
   foreach(var h in Resources.FindObjectsOfTypeAll<HairSimControl>()){
    if(h==null||!h.isActiveAndEnabled||h.renderSuspend||!h.gameObject.scene.IsValid()||h.hairSettings==null||h.hairSettings.HairBuidCommand==null)continue;
    var type=h.GetStringChooserJSONParam("shaderType");if(type==null||type.val!="Quality"&&type.val!="Fast")continue;
    var r=h.hairSettings.HairBuidCommand.render;if(r==null||leases.ContainsKey(r))continue;
    if(!AddLease(h,r,SharedShader(r)))throw new InvalidOperationException("Unknown or unready original hair shader owner; preserving it: "+(SharedShader(r)==null?"<null>":SharedShader(r).name)+"");
   }
  }
  static bool OfficialShader(MVRScript s,Shader candidate){
   if(!IsOPH(s)||candidate==null)return false;
   foreach(string n in new[]{"shader","roundShader","realisticShader"}){var f=s.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic);if(f!=null&&(f.GetValue(s) as Shader)==candidate)return true;}
   return false;
  }
  static void ObserveShader(HairRender __instance,Shader __0){
   var c=instance;if(!Alive(c)||c.observer==null||c.slot==null||__instance==null)return;
   try{
    var owner=c.script!=null?c.script:FindScript(c.slot);
    if(!OfficialShader(owner,__0))return; var ownField=owner.GetType().GetField("isOwner",BindingFlags.Instance|BindingFlags.NonPublic);if(ownField==null||!(bool)ownField.GetValue(owner))return; c.exactOfficialSeen.Add(__0);
    Shader old=SharedShader(__instance);if(old==null||old==__0||OfficialShader(owner,old))return;
    PriorHair prior;if(c.leases.TryGetValue(__instance,out prior)){
     if(old!=prior.original&&old!=prior.canonical)prior.changed=true;
     if(!NativeCompatible(old,prior.canonical)){c.leaseUnsafe=true;}
     return;
    }
    HairSimControl found=null;
    foreach(var h in Resources.FindObjectsOfTypeAll<HairSimControl>())
     if(h!=null&&h.hairSettings!=null&&h.hairSettings.HairBuidCommand!=null&&h.hairSettings.HairBuidCommand.render==__instance){found=h;break;}
    if(!c.AddLease(found,__instance,old))c.leaseUnsafe=true;
   }catch(Exception ex){c.leaseUnsafe=true;c.Logger.LogError("Hair shader lease observation: "+ex);}
  }
  void InstallObserver(){
   if(observer!=null)return;
   var method=typeof(HairRender).GetMethod("SetShader",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new Type[]{typeof(Shader)},null);
   if(method==null)throw new MissingMethodException("HairRender.SetShader(Shader)");
   observer=new Harmony(ObserveId);
   observer.Patch(method,new HarmonyMethod(typeof(Controller).GetMethod("ObserveShader",BindingFlags.Static|BindingFlags.NonPublic)));
  }
  void RemoveObserver(){if(observer!=null){observer.UnpatchAll(ObserveId);observer=null;}leases.Clear();exactOfficialSeen.Clear();leaseUnsafe=false;}
  bool RestoreLeases(MVRScript owner){
   bool ok=true;
   foreach(var x in leases.Values){
    if(x.hair==null||x.render==null||x.mesh==null||x.hair.GetInstanceID()!=x.hairId||x.render.GetInstanceID()!=x.renderId||x.mesh.GetInstanceID()!=x.meshId)continue;
    var type=x.hair.GetStringChooserJSONParam("shaderType");
    if(type==null||type.val!=x.type||x.hair.hairSettings==null||x.hair.hairSettings.HairBuidCommand==null||x.hair.hairSettings.HairBuidCommand.render!=x.render)continue;
    Shader current=SharedShader(x.render);
    // Only restore our exact leased previous shader if no later user shader change and current state is author-restored or author-owned.
    if(!x.changed&&x.original!=null&&(current==x.canonical||OfficialShader(owner,current)||exactOfficialSeen.Contains(current))&&current!=x.original)x.render.SetShader(x.original);
    if(OfficialShader(owner,SharedShader(x.render))||exactOfficialSeen.Contains(SharedShader(x.render)))ok=false;
    // OPH never owns Renderer.enabled; visibility changes belong to scene/Embody, never force it.
   }
   return ok;
  }
  bool SlotPresent(MVRPluginManager m,MVRPlugin p){if(m==null||p==null)return false;var items=Plugins.GetValue(m) as IEnumerable;if(items==null)return false;foreach(object item in items)if(ReferenceEquals(item,p))return true;return false;}
  bool RemoveOwned(){
   var s=script;var m=manager;var p=slot;
   try{
    if(p!=null&&SlotPresent(m,p)){
     if(p.pluginURLJSON!=null&&p.pluginURLJSON.val!=Url)throw new InvalidOperationException("Managed OnePassHair slot path changed; not touching it");
     if(s==null)s=FindScript(p);
     if(s!=null&&s.enabledJSON!=null){s.enabledJSON.val=false;if(s!=null&&s.enabled)throw new InvalidOperationException("Owned OnePassHair did not disable");}
     if(!RestoreLeases(s))throw new InvalidOperationException("Author-owned shader remains after disable");
     m.RemovePluginWithUID(p.uid);
     if(SlotPresent(m,p))throw new InvalidOperationException("Owned OnePassHair slot did not unload");
    }else if(!RestoreLeases(s))throw new InvalidOperationException("Author-owned shader remains after slot removal");
    script=null;slot=null;manager=null;RemoveObserver();RequestNativeOff();cleanupFailed=false;return true;
   }catch(Exception ex){cleanupFailed=true;Logger.LogError("OnePassHair transactional release: "+ex);return false;}
  }  IEnumerator Boot(){
   while(!shutdown&&FindManager()==null)yield return new WaitForSecondsRealtime(.5f);
   if(shutdown)yield break;
   // Session restoration may still be instantiating scripts. Do not load a second copy.
   float settle=Time.unscaledTime+1f;
   while(!shutdown&&(Time.unscaledTime<settle||FindManager()==null))yield return new WaitForSecondsRealtime(.5f);
   if(shutdown)yield break;
   try{FindOwned(FindManager());}catch(Exception ex){Fail(ex);}
   booted=true;Logger.LogInfo("OnePassHair session manager ready: "+FindManager().containingAtom.type+" / "+FindManager().containingAtom.uid);
   watched=SuperController.singleton;if(watched!=null){watched.onAtomAddedHandlers+=AtomsChanged;watched.onAtomRemovedHandlers+=AtomsChanged;watched.onSceneLoadedHandlers+=SceneChanged;} if(mode.Value=="OnePassHair"||mode.Value=="HairMagic")StartCoroutine(SwitchTo(mode.Value));else {mode.Value="A9";if(slot!=null)RemoveOwned();if(hm!=null)hm.Disable();}
  }
  IEnumerator EnableRoutine(){
   if(busy||shutdown)yield break;
   busy=true;failure=null;
   try{
    var m=FindManager();if(m==null)throw new InvalidOperationException("Session manager not ready; retry after loading");
    ValidatePackage();
    if(Conflict(script)||ExistingPendingSlot(m))throw new InvalidOperationException("Another OnePassHair instance exists; not changing its ownership");
    if(slot==null){CheckStockForOPH();InstallObserver();manager=m;slot=m.CreatePlugin();if(slot==null)throw new InvalidOperationException("Session plugin slot could not be created");slot.pluginURLJSON.val=Url;}
   }catch(Exception ex){Fail(ex);busy=false;yield break;}
   float deadline=Time.unscaledTime+300f;
   while(!shutdown&&mode.Value=="OnePassHair"&&Time.unscaledTime<deadline){
    script=FindScript(slot);
    if(Ready(script))break;
    yield return null;
   }
   if(shutdown||mode.Value!="OnePassHair"){RemoveOwned();busy=false;yield break;}
   if(!Ready(script)){Fail(new TimeoutException("Official script did not initialize; approve its normal VaM package prompt if shown"));busy=false;yield break;}
   try{
    script.enabledJSON.val=false;
    if(script.pluginLabelJSON!=null)script.pluginLabelJSON.val=Label;
    ApplyOptions();
    script.enabledJSON.val=true;
   }catch(Exception ex){Fail(ex);busy=false;yield break;}
   deadline=Time.unscaledTime+75f;
   while(!shutdown&&mode.Value=="OnePassHair"&&Time.unscaledTime<deadline&&!Running){
    if(StatusText().StartsWith("Error:",StringComparison.OrdinalIgnoreCase))break;
    yield return null;
   }
   if(shutdown||mode.Value!="OnePassHair"){RemoveOwned();busy=false;yield break;}
   if(!Running||leaseUnsafe){Fail(new InvalidOperationException("Official shader not ready or unexpected prior owner: "+StatusText()));busy=false;yield break;}
   if(nativeOwned){ResetNativeCapture();while(!shutdown&&mode.Value=="OnePassHair"&&nativeAwaiting&&NativeHealth()&&!StatusText().StartsWith("Ready.",StringComparison.Ordinal))yield return null;if(!NativeHealth()){Fail(new InvalidOperationException("Exact native OnePassHair 4x capture was not established; restored A9"));busy=false;yield break;}}busy=false;Logger.LogInfo("OnePassHair enabled: "+StatusText());
  }
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NativeSet(int value);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint NativeStats([Out] long[] values,uint cap);
  [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr module,string name);
  bool nativeOwned,nativeTransitionOk,nativeAwaiting,waitingScene;long nativeUnknown,nativeUnsafe,nativeCaptured;float nativeDeadline;
  bool NativeFunctions(out NativeSet set,out NativeStats stats){
   set=null;stats=null;
   foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){
    var t=a.GetType("VaMResidentHairAA.Driver",false);if(t==null)continue;
    var current=t.GetField("current",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);var module=t.GetField("module",BindingFlags.Instance|BindingFlags.NonPublic);
    if(current==null||module==null)continue;var obj=current.GetValue(null) as UnityEngine.Object;if(obj==null)continue;
    IntPtr handle=(IntPtr)module.GetValue(obj);if(handle==IntPtr.Zero)continue;
    var p=GetProcAddress(handle,"SetOnePassHairAA");var q=GetProcAddress(handle,"GetOnePassHairAAStats");if(p==IntPtr.Zero||q==IntPtr.Zero)continue;
    set=(NativeSet)Marshal.GetDelegateForFunctionPointer(p,typeof(NativeSet));stats=(NativeStats)Marshal.GetDelegateForFunctionPointer(q,typeof(NativeStats));return true;
   }
   return false;
  }
  IEnumerator NativeMode(bool on){
   nativeTransitionOk=false;
   if(!IsVR()&&!nativeOwned){nativeTransitionOk=true;yield break;}
   if(!on&&!nativeOwned){nativeTransitionOk=true;yield break;}
   NativeSet set;NativeStats stats;
   if(!NativeFunctions(out set,out stats)){if(!on){nativeOwned=false;nativeTransitionOk=true;}yield break;}
   if(set(on?1:0)!=1)yield break;
   if(on)nativeOwned=true;
   float deadline=Time.unscaledTime+6f;
   long[] st=new long[32];
   while(Time.unscaledTime<deadline){
    // Never call a stale pointer after device/resident recreation.
    if(!NativeFunctions(out set,out stats)){if(!on){nativeOwned=false;nativeTransitionOk=true;}yield break;}
    if(stats(st,32)==32&&st[16]==(on?1:0)&&st[17]==(on?1:0)){nativeTransitionOk=true;nativeOwned=on;if(on){nativeUnknown=st[7];nativeUnsafe=st[12];nativeCaptured=st[15];nativeAwaiting=true;nativeDeadline=Time.unscaledTime+8f;}else nativeAwaiting=false;yield break;}
    if(shutdown||on&&mode.Value!="OnePassHair")yield break;
    yield return null;
   }
  }
  void ResetNativeCapture(){
   if(!nativeOwned)return;NativeSet set;NativeStats stats;var st=new long[32];
   if(NativeFunctions(out set,out stats)&&stats(st,32)==32){nativeCaptured=st[15];nativeAwaiting=true;nativeDeadline=Time.unscaledTime+8f;}
  }
  bool NativeHealth(){
   if(!nativeOwned)return true;NativeSet set;NativeStats stats;var st=new long[32];
   if(!NativeFunctions(out set,out stats)||stats(st,32)!=32||st[16]!=1||st[17]!=1||st[7]>nativeUnknown||st[12]>nativeUnsafe)return false;
   if(nativeAwaiting){
    if(st[15]>nativeCaptured){nativeAwaiting=false;return true;}
    if(StatusText().StartsWith("Ready.",StringComparison.Ordinal)){nativeDeadline=Time.unscaledTime+8f;return true;}
    if(Time.unscaledTime>nativeDeadline)return false;
   }
   return true;
  }  void RequestNativeOff(){
   if(!nativeOwned)return;NativeSet set;NativeStats stats;if(NativeFunctions(out set,out stats))set(0);
  }  static bool IsVR(){return UnityEngine.XR.XRSettings.enabled||UnityEngine.XR.XRSettings.isDeviceActive;}
  bool KeepHM(){var sc=SuperController.singleton;return !shutdown&&mode.Value=="HairMagic"&&sc!=null&&!sc.isLoading;}
  IEnumerator SwitchTo(string target){
   if(busy||shutdown)yield break;
   // HairMagic service owns all native attribution, admission, renderer registrations and camera-window cleanup.
   busy=true;
   if(target=="OnePassHair"||target=="HairMagic"){try{SuspendInterior();}catch(Exception ex){Fail(ex);busy=false;yield break;}}
   if(target=="OnePassHair"){
    if(hm!=null)hm.Disable();float releaseDeadline=Time.unscaledTime+6f;while(hm!=null&&(hm.Active||hm.HasOwned)&&Time.unscaledTime<releaseDeadline)yield return null;
    if(hm!=null&&(hm.Active||hm.HasOwned)){Fail(new InvalidOperationException("HairMagic did not release its owned renderer or native mode"));busy=false;yield break;}
    if(mode.Value!="OnePassHair"){busy=false;yield break;}
    yield return StartCoroutine(NativeMode(true));if(!nativeTransitionOk){Fail(new InvalidOperationException("OnePassHair native 4x compatibility unavailable or not ready; preserving A9."));busy=false;yield break;}busy=false;
    if(mode.Value=="OnePassHair")yield return StartCoroutine(EnableRoutine());
   }else if(target=="HairMagic"){
    RemoveOwned();yield return null;yield return null;
    if(slot!=null||Conflict(null)){Fail(new InvalidOperationException("OnePassHair instance still exists; not changing external ownership"));busy=false;yield break;}yield return StartCoroutine(NativeMode(false));if(!nativeTransitionOk){Fail(new InvalidOperationException("OnePassHair native AA did not release"));busy=false;yield break;}
    hmDirty=false;if(KeepHM())yield return StartCoroutine(hm.Sync(KeepHM,true,Math.Max(0,Math.Min(4,hmSteady.Value)),false,false,false));
    if(!KeepHM()){hm.Disable();if(mode.Value=="HairMagic")hmDirty=true;}else if(!string.IsNullOrEmpty(hm.Error))Fail(new InvalidOperationException(hm.Error));
    busy=false;
   }else{if(RemoveOwned())yield return StartCoroutine(NativeMode(false));if(hm!=null)hm.Disable();busy=false;}
  }
  void AtomsChanged(Atom a){/* HairMagic service invalidates its own exact hair/light set per camera; do not schedule duplicate rebuild. */}
  void SceneChanged(){hmDirty=true;}
  void Update(){
   if(hm!=null&&!shutdown)hm.Tick();
   if(!booted||busy||shutdown||Time.unscaledTime<next)return;
   next=Time.unscaledTime+1f;
   if(mode.Value=="A9"){if(slot!=null||observer!=null)RemoveOwned();if(hm!=null&&hm.HasOwned)hm.Disable();if(nativeOwned&&slot==null)StartCoroutine(SwitchTo("A9"));else if(slot==null&&observer==null&&!cleanupFailed&&(hm==null||!hm.HasOwned))ResumeInterior();return;}
   var sc=SuperController.singleton;if(sc==null)return;if(sc.isLoading){if(mode.Value=="OnePassHair"&&slot!=null){waitingScene=RemoveOwned();}if(mode.Value=="HairMagic"){hmDirty=true;if(hm!=null)hm.Disable();}return;}if(waitingScene&&mode.Value=="OnePassHair"){waitingScene=false;StartCoroutine(SwitchTo("OnePassHair"));return;}
   if(mode.Value=="HairMagic"){if(hm==null){Fail(new InvalidOperationException("HairMagic service missing"));return;}if(!string.IsNullOrEmpty(hm.Error)){Fail(new InvalidOperationException(hm.Error));return;}if(hmDirty)StartCoroutine(SwitchTo("HairMagic"));return;}
   if(script==null||script.enabledJSON==null||!script.enabledJSON.val){mode.Value="A9";RemoveOwned();return;}
   if(scene!=sc.LoadedSceneName){scene=sc.LoadedSceneName;if(Conflict(script)){Fail(new InvalidOperationException("Scene has a separate OnePassHair instance"));return;}}
   if(leaseUnsafe||!NativeHealth()||StatusText().StartsWith("Error:",StringComparison.OrdinalIgnoreCase)){Fail(new InvalidOperationException("Hair shader ownership or status failure: "+StatusText()));}
  }
  string scene;
  void OnDestroy(){shutdown=true;StopAllCoroutines();if(watched!=null){watched.onAtomAddedHandlers-=AtomsChanged;watched.onAtomRemovedHandlers-=AtomsChanged;watched.onSceneLoadedHandlers-=SceneChanged;}RemoveOwned();if(hm!=null)hm.Dispose();if(slot==null&&(hm==null||!hm.HasOwned))ResumeInterior();if(ReferenceEquals(instance,this))instance=null;}
  public static bool MainActive(){var c=instance;return Alive(c)&&(c.Running||c.cleanupFailed);}
  public static bool RealisticActive(){var c=instance;return Alive(c)&&c.Running&&!c.cleanupFailed&&c.script.GetBoolJSONParam("realistic").val;}
  public static bool SmoothActive(){var c=instance;return Alive(c)&&c.Running&&!c.cleanupFailed&&c.script.GetFloatJSONParam("curveSmoothness").val>0f;}
  public static bool HMActive(){var c=instance;return Alive(c)&&c.hm!=null&&c.hm.Active;}
  static void Request(string target){
   var c=instance;if(!Alive(c))return;if(!c.booted){c.mode.Value=c.mode.Value==target?"A9":target;c.Logger.LogInfo("Hair mode request queued until Session manager ready: "+c.mode.Value);return;}
   if(c.mode.Value==target||(target=="OnePassHair"&&c.cleanupFailed)||(target=="HairMagic"&&c.hm!=null&&c.hm.HasOwned&&c.mode.Value!="HairMagic")){c.mode.Value="A9";if(!c.busy)c.StartCoroutine(c.SwitchTo("A9"));return;}
   if(c.busy)return;

   c.mode.Value=target;c.StartCoroutine(c.SwitchTo(target));
  }
  public static void ToggleMain(){Request("OnePassHair");}
  public static void ToggleHM(){Request("HairMagic");}
  public static void ToggleRealistic(){
   var c=instance;if(!Alive(c)||!c.Running||c.cleanupFailed||c.busy)return;
   try{var p=c.script.GetBoolJSONParam("realistic");p.val=!p.val;c.realistic.Value=p.val;c.ResetNativeCapture();}
   catch(Exception ex){c.Fail(ex);}
  }
  public static void ToggleSmooth(){
   var c=instance;if(!Alive(c)||!c.Running||c.cleanupFailed||c.busy)return;
   try{var p=c.script.GetFloatJSONParam("curveSmoothness");p.val=p.val>0f?0f:1f;c.smooth.Value=p.val>0f;c.ResetNativeCapture();}
   catch(Exception ex){c.Fail(ex);}
  }
  static readonly string[] Samples={"1","4","9","25","50","100"};
  public static void CycleSamples(){
   var c=instance;if(!Alive(c)||!c.Running||c.cleanupFailed||c.busy)return;
   try{var p=c.script.GetStringChooserJSONParam("shadowSamples");int i=Array.IndexOf(Samples,p.val);p.val=Samples[(i+1)%Samples.Length];c.samples.Value=p.val;}
   catch(Exception ex){c.Fail(ex);}
  }
  static string CurrentSample(){var c=instance;if(!Alive(c))return "9";return c.Running?c.script.GetStringChooserJSONParam("shadowSamples").val:c.samples.Value;}
  static int CurrentSteady(){var c=instance;if(!Alive(c))return 3;int n=HMActive()?c.hm.GetSteady():-1;return n>=0?n:c.hmSteady.Value;}
  static bool HMOption(int index){var c=instance;return HMActive()&&c.hm.GetOption(index);}
  static void ToggleHMOption(int index){
   var c=instance;if(!HMActive()||c.busy)return;
   if(index!=1){c.Logger.LogWarning("HairMagic currently requires Realistic lighting; smoothing and precise transmission are not locally 4x certified.");return;}
   int ss=c.hm.GetSteady();if(ss<0)ss=c.hmSteady.Value;ss=(ss+1)%5;
   if(c.hm.Apply(true,ss,false,false,false)){c.hmRealistic.Value=true;c.hmSteady.Value=ss;c.hmNear.Value=false;c.hmFar.Value=false;c.hmPrecise.Value=false;}
   else c.Fail(new InvalidOperationException(c.hm.Error??"HairMagic option application failed"));
  }  sealed class Catalog {
   internal readonly IList List;
   readonly PropertyInfo id,label,action,state,children;
   readonly ConstructorInfo ctor;
   internal Catalog(IList list){
    List=list;var t=list.GetType().GetGenericArguments()[0];var f=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    id=t.GetProperty("Id",f);label=t.GetProperty("Label",f);action=t.GetProperty("Action",f);state=t.GetProperty("ActiveState",f);children=t.GetProperty("Children",f);
    ctor=t.GetConstructor(f,null,new Type[]{typeof(string),typeof(string),typeof(Action),typeof(Func<bool>),typeof(IList<>).MakeGenericType(t)},null);
    if(id==null||label==null||action==null||state==null||children==null||ctor==null)throw new InvalidOperationException("Radial catalog API mismatch");
   }
   internal object Find(string key){foreach(object v in List)if((string)id.GetValue(v,null)==key)return v;return null;}
   IList NewList(){return (IList)Activator.CreateInstance(List.GetType());}
   object Node(string key,string text,Action a,Func<bool> active,IList ch){return ctor.Invoke(new object[]{key,text,a,active,ch});}
   object Rename(object source,string newLabel){return Node((string)id.GetValue(source,null),newLabel,(Action)action.GetValue(source,null),(Func<bool>)state.GetValue(source,null),children.GetValue(source,null) as IList);}
   internal void Group(string group,string title,string a,string b,string alias){
    var x=Find(a);var y=Find(b);if(x==null||y==null||Find(group)!=null)return;
    var sub=NewList();sub.Add(alias==null?x:Rename(x,alias));sub.Add(y);
    var index=Math.Min(List.IndexOf(x),List.IndexOf(y));
    List.Remove(x);List.Remove(y);
    // A grouping node has no command of its own; all original command IDs and actions stay on children.
    List.Insert(index,Node(group,title,null,null,sub));
   }
   internal void Hair(){if(Find("hair.optimization.group")!=null)return;
    var oph=NewList();

    oph.Add(Node("hair.optimization.realistic","Realistic",new Action(ToggleRealistic),new Func<bool>(RealisticActive),null));
    oph.Add(Node("hair.optimization.smooth","\u5706\u6ed1\u53d1\u4e1d",new Action(ToggleSmooth),new Func<bool>(SmoothActive),null));
    oph.Add(Node("hair.optimization.samples","\u9634\u5f71\u91c7\u6837 "+CurrentSample(),new Action(CycleSamples),null,null));
    var magic=NewList();

    magic.Add(Node("hair.magic.realistic","\u771f\u5b9e\u5149\u7167\u00b7\u56fa\u5b9a",delegate{ToggleHMOption(0);},delegate{return HMOption(0);},null));
    magic.Add(Node("hair.magic.steady","\u7a33\u5b9a\u9634\u5f71 "+CurrentSteady(),delegate{ToggleHMOption(1);},null,null));
    magic.Add(Node("hair.magic.near","\u8fd1\u5e73\u6ed1\u00b7\u5f854\u00d7",delegate{ToggleHMOption(2);},delegate{return HMOption(2);},null));


    var sub=NewList();
    sub.Add(Node("hair.optimization.onepass","OnePassHair",new Action(ToggleMain),new Func<bool>(MainActive),oph));
    sub.Add(Node("hair.optimization.magic","HairMagic",new Action(ToggleHM),new Func<bool>(HMActive),magic));
    List.Add(Node("hair.optimization.group","\u5934\u53d1",null,delegate{return MainActive()||HMActive();},sub));
   }
  }
  // Called only when opening the radial menu, not while rendering frames/hovering.
  public static void RefreshRadialLabels(object menu){
   if(menu==null)return;var t=menu.GetType();var f=BindingFlags.Instance|BindingFlags.NonPublic;
   var field=t.GetField("_actions",f);if(field==null)return;
   var roots=t.GetField("_sub2Roots",f).GetValue(menu) as IList;
   var pp=t.GetField("_sub2Parents",f).GetValue(menu) as IList;var cc=t.GetField("_sub2Children",f).GetValue(menu) as IList;var gg=t.GetField("_sub2Grands",f).GetValue(menu) as IList;
   var actions=field.GetValue(menu) as IList;if(actions==null)return;
   for(int a=0;a<actions.Count;a++){
    var ty=actions[a].GetType();var id=ty.GetProperty("Id",BindingFlags.Instance|BindingFlags.NonPublic);
    if((string)id.GetValue(actions[a],null)!="hair.optimization.group")continue;
    var children=ty.GetProperty("Children",BindingFlags.Instance|BindingFlags.NonPublic);var label=ty.GetProperty("Label",BindingFlags.Instance|BindingFlags.NonPublic);
    var c=children.GetValue(actions[a],null) as IList;if(c==null)return;
    for(int k=0;k<c.Count;k++){var grand=children.GetValue(c[k],null) as IList;if(grand==null)continue;for(int g=0;g<grand.Count;g++){
     var key=(string)id.GetValue(grand[g],null);string value=key=="hair.optimization.samples"?"\u9634\u5f71\u91c7\u6837 "+CurrentSample():key=="hair.magic.steady"?"\u7a33\u5b9a\u9634\u5f71 "+CurrentSteady():null;if(value==null)continue;
     label.GetSetMethod(true).Invoke(grand[g],new object[]{value});
     if(roots!=null&&pp!=null&&cc!=null&&gg!=null)for(int j=0;j<roots.Count;j++)if((int)pp[j]==a&&(int)cc[j]==k&&(int)gg[j]==g){var root=roots[j] as GameObject;var txt=root==null?null:root.GetComponentInChildren<UnityEngine.UI.Text>(true);if(txt!=null)txt.text=value;}
    }}
   }
  }  public static void AppendRadial(IList list){
   if(list==null)return;
   var c=new Catalog(list);
   c.Group("radial.group.physics","\u7269\u7406","physics","physics.budget","\u7269\u7406\u63d2\u4ef6");
   c.Group("radial.group.person","\u4eba\u7269","person","male","\u4eba\u7269\u63a7\u5236");
   c.Group("radial.group.quality","\u753b\u8d28","dlss","skin.sss",null);
   c.Group("radial.group.capture","\u62cd\u6444","record","shots",null);
   c.Hair();
  }
 }
}