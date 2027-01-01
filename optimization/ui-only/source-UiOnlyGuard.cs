using System;
using System.IO;
using System.Security.Cryptography;
using BepInEx;
namespace Quest3TriggerUI.v03InputCandidate {
 internal static class UiOnlyGuard {
  internal static bool HeadAllowed {get;private set;}
  static string Sha(string path){using(var r=File.OpenRead(path))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(r)).Replace("-","");}
  internal static bool Check(out string reason){
   try{
    string root=Paths.GameRootPath;
    string receipt=Path.Combine(Path.Combine(Paths.PluginPath,"Quest3TriggerUI"),"ui-compatibility.receipt");
    string[] lines=File.ReadAllLines(receipt);
    if(lines.Length!=4||lines[0]!="VaMSuiteUIOnly1")throw new InvalidDataException("UI compatibility receipt missing or invalid.");
    if(!String.Equals(Sha(Path.Combine(root,"VaM_Data/Managed/Assembly-CSharp.dll")),lines[1],StringComparison.OrdinalIgnoreCase)||!String.Equals(Sha(Path.Combine(root,"Mono/EmbedRuntime/mono.dll")),lines[2],StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Game core or Mono changed after compatibility check. Rerun the UI-only compatibility installer.");
    HeadAllowed=lines[3]=="head=allowed";
    reason=HeadAllowed?"UI and head contracts approved.":"UI approved; head disabled because game head contract differs.";
    return true;
   }catch(Exception e){reason=e.Message;HeadAllowed=false;return false;}
  }
 }
}
