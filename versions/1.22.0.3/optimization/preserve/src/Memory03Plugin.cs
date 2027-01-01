using System;
using System.IO;
using System.Security.Cryptography;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using Quest3TriggerUI;
using UnityEngine;
using System.Reflection;
using HarmonyLib;
namespace Quest3TriggerUI { internal static class AeryMemory03Log { public static ManualLogSource Log; } }
namespace VaM.Memory {
 [BepInPlugin("aery.vam03.memorycandidate","VaM 03 memory candidate","0.0.2")]
 public sealed class Memory03Plugin : BaseUnityPlugin {
  private readonly List<Action> stop=new List<Action>();
  internal static bool BridgeCore; private Dictionary<string,string> observed; private bool knownCore;
  private static string Sha(string path) {using(var s=File.OpenRead(path))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");}
  private void Awake() {
   AeryMemory03Log.Log=Logger;
   if(!Config.Bind("Candidate","Enabled",false,"Enable the verified 03 memory optimization modules.").Value){Logger.LogInfo("03 memory candidate disabled");return;}
   try {
    string managed=Path.Combine(Paths.GameRootPath,"VaM_Data/Managed");
    string core=Sha(Path.Combine(managed,"Assembly-CSharp.dll"));
    BridgeCore=core=="BFEC3721587603814F277BABCA2D49E2674A65A6940D44E58C711B318020D89D";
    knownCore=core=="6817470F0F82D668461FBA2E58CE2A954AB5AE68F0F9DA693330AB2CB50FE6BB" || BridgeCore;
    if(Sha(Path.Combine(Paths.GameRootPath,"UnityPlayer.dll"))!="29A6B8BC7F71DA08556D4F8A35D257F90D09D0D83B9F28B7DF5BEF3B5EFB534B")throw new InvalidOperationException("Unverified UnityPlayer");
    if(Sha(Path.Combine(managed,"ICSharpCode.SharpZipLib.dll"))!="40B3D590F95191F3E33E5D00E534FA40F823D9B1BB2A9AFE05F139C4E0A3AF8D")throw new InvalidOperationException("Unverified SharpZipLib");
    string mono=Sha(Path.Combine(Paths.GameRootPath,"Mono/EmbedRuntime/mono.dll")); if(mono!="3C4BDFDEE7F942D4F04F02F919E7E57D4D3A1BF966E317CD821742F35B775EDA" && mono!="4829439127752424C4EE6D42C3E379337E125A470DF51492AE2493455A336201")throw new InvalidOperationException("Unverified Mono runtime");
    if(!knownCore)observed=PreserveTypeContract.Read(Path.Combine(managed,"Assembly-CSharp.dll"));
    if(Directory.GetFiles(Paths.PluginPath,"VaM.Memory.dll",SearchOption.AllDirectories).Length!=0)throw new InvalidOperationException("Original VaM.Memory plugin conflicts with candidate");
    Module("AllocatedObjectRetirement",typeof(AllocatedObjectRetirement),AllocatedObjectRetirement.Install,AllocatedObjectRetirement.Shutdown,true);
    Module("FailedAssetOperationRetirement",typeof(FailedAssetOperationRetirement),FailedAssetOperationRetirement.Install,FailedAssetOperationRetirement.Shutdown,true);
    ZipEntryLookup.Log=message=>Logger.LogInfo(message);
    Module("ZipEntryLookup",typeof(ZipEntryLookup),ZipEntryLookup.Install,ZipEntryLookup.Stop,true);
    Module("MorphTargetStringReuse",typeof(MorphTargetStringReuse),MorphTargetStringReuse.Install,MorphTargetStringReuse.Shutdown,true);
    Module("DependencyErrorPropagation",typeof(DependencyErrorPropagation),DependencyErrorPropagation.Install,DependencyErrorPropagation.Shutdown,true);
    Module("AudioEncodedStream",typeof(AudioEncodedStream),AudioEncodedStream.Install,AudioEncodedStream.Shutdown,true);
    Module("TextureScratchLifetime",typeof(TextureScratchLifetime),TextureScratchLifetime.Install,TextureScratchLifetime.Shutdown,true);
    Module("BumpNormalRowConverter",typeof(BumpNormalRowConverter),BumpNormalRowConverter.Install,BumpNormalRowConverter.Shutdown,true);
    Logger.LogInfo("03 memory candidate active modules="+stop.Count+"; verified scope only; no compiler/security modifications");
   }catch(Exception e){Logger.LogError("03 memory candidate refused: "+e); Shutdown();}
  }
  private static int HookCount(Type type){int count=0;foreach(var target in Harmony.GetAllPatchedMethods()){var info=Harmony.GetPatchInfo(target);if(info==null)continue;foreach(var list in new[]{info.Prefixes,info.Postfixes,info.Transpilers,info.Finalizers})foreach(var h in list)if(h.PatchMethod.DeclaringType==type)count++;}return count;}
  private void Module(string name,Type type,Action start,Action finish,bool baseline){
   if(!Config.Bind("Modules",name,baseline,"Verified 03 module; independently gated.").Value)return;
   if(!knownCore && !PreserveTypeContract.Match(name,observed,PreserveExpected.Digests)){Logger.LogWarning("PRESERVE03_MODULE_SKIPPED "+name+": game type contract differs");return;}
   if(!knownCore && HasForeignPatch(name)){Logger.LogWarning("PRESERVE03_MODULE_SKIPPED "+name+": existing third-party patch");return;}
   if(HookCount(type)!=0){Logger.LogWarning("03 module skipped "+name+": existing candidate hook");return;}
   try{start();int n=HookCount(type);if(n==0)throw new InvalidOperationException("No actual hooks installed");stop.Add(finish);Logger.LogInfo("03 module loaded: "+name+" hooks="+n);}
   catch(Exception e){try{finish();}catch(Exception rollback){Logger.LogError("03 module rollback failed "+name+": "+rollback);throw;}Logger.LogError("03 module skipped "+name+": "+e);}
  }
  private static bool HasForeignPatch(string name){
   var types=new HashSet<string>(PreserveTypeContract.Groups[name]);
   if(name=="ZipEntryLookup")types.Add("ICSharpCode.SharpZipLib.Zip.ZipFile");
   foreach(var target in Harmony.GetAllPatchedMethods()){
    if(target.DeclaringType==null||!types.Contains(target.DeclaringType.FullName.Replace('+','/')))continue;
    var info=Harmony.GetPatchInfo(target);if(info==null)continue;
    foreach(var list in new[]{info.Prefixes,info.Postfixes,info.Transpilers,info.Finalizers})
     foreach(var p in list)if(p.PatchMethod.DeclaringType==null||p.PatchMethod.DeclaringType.Assembly!=typeof(Memory03Plugin).Assembly)return true;
   }
   return false;
  }
  private void Shutdown(){for(int i=stop.Count-1;i>=0;i--){try{stop[i]();}catch(Exception e){Logger.LogError(e);}}stop.Clear();}
  private void OnApplicationQuit(){Shutdown();}
 }
}
