using System;
using System.IO;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Configuration;
using VaM.Performance;
using UnityEngine;
namespace Aery.Cloth03 {
 [BepInPlugin("aery.vam03.clothculling","Aery VaM03 ClothCollisionCulling candidate","0.1.0")]
 public sealed class ClothPlugin:BaseUnityPlugin {
  private ConfigEntry<bool> configured;
  private bool desired,pending;
  private ClothCollisionCulling module;
  private static string Sha(string path){using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
  private static void Guard(){
   string root=Paths.GameRootPath;
   if(Sha(Path.Combine(root,"UnityPlayer.dll"))!="29a6b8bc7f71da08556d4f8a35d257f90d09d0d83b9f28b7df5bef3b5efb534b")throw new InvalidOperationException("Cloth03 Unity version differs");
   string core=Sha(Path.Combine(root,"VaM_Data/Managed/Assembly-CSharp.dll"));
   if(core!="6817470f0f82d668461fba2e58ce2a954ab5ae68f0f9da693330ab2cb50fe6bb"&&core!="bfec3721587603814f277babca2d49e2674a65a6940d44e58c711b318020d89d")throw new InvalidOperationException("Cloth03 core version differs");
   if(Sha(Path.Combine(root,"VaM_Data/resources.assets"))!="ccc19915d1a55e43ed70af1e08ba01e4ec2eff49e821fb3303f9dfac1f973333")throw new InvalidOperationException("Cloth03 stock compute resources differ");
  }
  private void Awake(){configured=Config.Bind("Candidate","Enabled",false,"Stock 03 cloth culling candidate, independent GPU exact-output checks passed; scene acceptance pending.");desired=configured.Value;pending=desired;Logger.LogInfo("CLOTH03_LOADED defaultOff="+(!desired));}
  private void Update(){
   bool next=configured.Value;
   if(next!=desired){
    desired=next;pending=next;
    if(!desired&&module!=null)try{module.Dispose();module=null;}catch(Exception e){Logger.LogError(e);}
   }
   if(pending&&desired&&SuperController.singleton!=null&&!SuperController.singleton.isLoading&&SuperController.singleton.centerCameraTarget!=null){
    pending=false;
    try{Guard();module=new ClothCollisionCulling(Logger);module.SetEnabled(true);}
    catch(Exception e){Logger.LogError("CLOTH03_REJECTED "+e);}
   }
   if(module!=null&&desired)module.Tick();
  }
  private void OnDestroy(){if(module!=null)try{module.Dispose();}catch(Exception e){Logger.LogError(e);}}
 }
}
