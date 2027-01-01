using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx;
using HarmonyLib;
using UnityEngine;
namespace Aery.VaM03.Bc7 {
 [BepInPlugin("aery.vam03.bc7load", "VaM 03 BC7 native cache compatibility", "0.1.0")]
 public sealed class Plugin : BaseUnityPlugin {
  const string Id="aery.vam03.bc7load";
  static readonly string[] CoreSha={"6817470F0F82D668461FBA2E58CE2A954AB5AE68F0F9DA693330AB2CB50FE6BB","BFEC3721587603814F277BABCA2D49E2674A65A6940D44E58C711B318020D89D"};
  Harmony harmony;
  static string Hash(string path) {using(var sha=SHA256.Create())using(var file=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");}
  void Awake(){
   if(!Config.Bind("Compatibility","Enabled",true,"Preserve BC7 textures from native 03 cache; does not transcode new textures.").Value) return;
   try {
    var q=typeof(ImageLoaderThreaded.QueuedImage);
    if(Array.IndexOf(CoreSha,Hash(q.Assembly.Location))<0) throw new InvalidOperationException("Unknown VaM 03 core");
    var finish=q.GetMethod("Finish",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,Type.EmptyTypes,null);
    if(finish==null || finish.ReturnType!=typeof(void))throw new InvalidOperationException("Finish ABI missing");
    var info=Harmony.GetPatchInfo(finish);
    if(info!=null&&info.Transpilers.Count!=0)throw new InvalidOperationException("Another Finish transpiler is installed");
    harmony=new Harmony(Id);
    harmony.Patch(finish,transpiler:new HarmonyMethod(typeof(Plugin).GetMethod("Rewrite",BindingFlags.Static|BindingFlags.Public)));
    Logger.LogInfo("BC7LOAD03 ready: preserve BC7; native other formats unchanged");
   } catch(Exception e){if(harmony!=null)harmony.UnpatchAll(Id);harmony=null;Logger.LogError("BC7LOAD03 not enabled: "+e.Message);}
  }
  void OnDestroy(){if(harmony!=null)harmony.UnpatchAll(Id);}
  public static void CompressUnlessBc7(Texture2D tex,bool highQuality){if(tex.format!=TextureFormat.BC7)tex.Compress(highQuality);}
  public static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions){
   var code=new List<CodeInstruction>(instructions);
   var original=typeof(Texture2D).GetMethod("Compress",new[]{typeof(bool)});
   var replacement=typeof(Plugin).GetMethod("CompressUnlessBc7",BindingFlags.Static|BindingFlags.Public);
   int count=0;foreach(var i in code)if((i.opcode==OpCodes.Callvirt||i.opcode==OpCodes.Call)&&Equals(i.operand,original))count++;
   if(count!=3)throw new InvalidOperationException("Expected exactly three native 03 Compress anchors, got "+count);
   foreach(var i in code)if((i.opcode==OpCodes.Callvirt||i.opcode==OpCodes.Call)&&Equals(i.operand,original)){i.opcode=OpCodes.Call;i.operand=replacement;}
   return code;
  }
 }
}
