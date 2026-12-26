using System;
using System.Collections.Generic;
namespace JayJayWon {
 public static class UIAGlobals { public static bool isActivePlugin=true;public static object mvrScript=new object();public static bool hideGameControlUI=true; }
 public static class PatreonFeatures { public static bool patreonContentEnabled=true; }
 public static class GameControlDisplayModes { public const int ace=77; }
 public static class ACEMode { public const int enhanced=47; }
 public sealed class Choice { public string val;public List<string> choices=new List<string>{"PersonA","PersonB"}; }
 public sealed class Editor { public int aceMode=1; public bool aceRealClothingFilterActive=false;public bool isGazeSelectedMode=true;public string _currentACEAtomName="";public object aceScrollListGO;public Choice personAtomNamesJSSC=new Choice();public string Refreshed; public void RefreshPersonAtomNames(){}public void RefreshClothing(string name){Refreshed=name;} }
 public sealed class GridsDisplay { public static Editor _uiActiveClothingEditor=new Editor();public int Destroyed,Built;public void DestroyUIButtons(){Destroyed++;}public void CreateUIButtons(){Built++;_uiActiveClothingEditor.aceScrollListGO=new object();_uiActiveClothingEditor._currentACEAtomName=_uiActiveClothingEditor.personAtomNamesJSSC.val;} }
 public static class GameControlUI { public static GridsDisplay gridsDisplay=new GridsDisplay();public static int gameControlDisplayMode=1;public static bool gridsActivated=false;public static int Enabled;public static void OnEnable(){Enabled++;} }
}
namespace Quest3TriggerUI {
 public static class AceCompatibilityTests {
  static void Need(bool condition,string name){if(!condition)throw new Exception(name);}
  public static string Run(){
   var assemblies=new[]{typeof(AceCompatibilityTests).Assembly};string why;
   var b=UiAssistAceBinding.Find(assemblies,o=>o!=null,out why); Need(b!=null,"supports without UIAStorables or preset");
   Need(b.Configure("PersonB"),"target configuration");b.Activate();b.BuildAndShow("PersonB");
   var e=JayJayWon.GridsDisplay._uiActiveClothingEditor;
   Need(e.aceMode==47&&!e.isGazeSelectedMode&&e.aceRealClothingFilterActive&&e.personAtomNamesJSSC.val=="PersonB","dynamic mode & target");
   Need(JayJayWon.GameControlUI.gameControlDisplayMode==77&&JayJayWon.GameControlUI.gridsActivated&&JayJayWon.GameControlUI.Enabled==1,"dynamic display mode");
   Need(JayJayWon.GameControlUI.gridsDisplay.Built==1&&e.Refreshed=="PersonB","build once");
   b=UiAssistAceBinding.Find(assemblies,o=>o!=null,out why); Need(b.Configure("PersonB"),"reuse");b.Activate();b.BuildAndShow("PersonB");
   Need(JayJayWon.GameControlUI.gridsDisplay.Built==1,"repeat does not rebuild"); e.Refreshed=null;b.RefreshIfReused("PersonB");Need(e.Refreshed=="PersonB","refresh reused clothing");
   Need(!b.Configure("Missing"),"reject missing target");
   JayJayWon.PatreonFeatures.patreonContentEnabled=false;
   Need(UiAssistAceBinding.Find(assemblies,o=>o!=null,out why)==null,"free/disallowed edition rejected");
   JayJayWon.PatreonFeatures.patreonContentEnabled=true;JayJayWon.UIAGlobals.isActivePlugin=false;
   Need(UiAssistAceBinding.Find(assemblies,o=>o!=null,out why)==null,"inactive assembly rejected");
   return "PASS: preset-free; named modes; explicit target; entry and reuse; missing target; edition/inactive fallback";
  }
 }
}
