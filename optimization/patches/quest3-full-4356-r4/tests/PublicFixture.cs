using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
namespace JayJayWon {
 public static class UIAGlobals { public static bool isActivePlugin=true;public static object mvrScript=new object();public static bool hideGameControlUI=true; }
 public static class PatreonFeatures { public static bool patreonContentEnabled=true; }
 public static class GameControlDisplayModes { public const int ace=77; }
 public static class ACEMode { public const int enhanced=47; }
 public sealed class Choice { public string val;public List<string> choices=new List<string>{"PersonA","PersonB"}; }
 public sealed class Editor { public int aceMode=1;public bool aceRealClothingFilterActive=false;public bool isGazeSelectedMode=true;public string _currentACEAtomName="";public object aceScrollListGO;public Choice personAtomNamesJSSC=new Choice();public string Refreshed;public void RefreshPersonAtomNames(){}public void RefreshClothing(string n){Refreshed=n;} }
 public sealed class GridsDisplay { public static Editor _uiActiveClothingEditor=new Editor();public int Destroyed,Built;public void DestroyUIButtons(){Destroyed++;}public void CreateUIButtons(){Built++;_uiActiveClothingEditor.aceScrollListGO=new object();_uiActiveClothingEditor._currentACEAtomName=_uiActiveClothingEditor.personAtomNamesJSSC.val;} }
 public static class GameControlUI {public static GridsDisplay gridsDisplay=new GridsDisplay(); public static int gameControlDisplayMode=1; public static bool gridsActivated=false;public static int Enabled;public static void OnEnable(){Enabled++;}}
}
public static class Fixture {
 static readonly BindingFlags Flags=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static void Need(bool x,string what){if(!x)throw new Exception(what);}
 static object Call(object target,Type t,string name,params object[] args){return t.GetMethod(name,Flags).Invoke(target,args);}
 static object Find(Type t){return Call(null,t,"Find",new Assembly[]{typeof(Fixture).Assembly},new Func<object,bool>(o=>o!=null),null);}
 public static int Main(){
  var assembly=Assembly.Load(File.ReadAllBytes(Environment.GetEnvironmentVariable("Q3_TEST_PAYLOAD")));
  try{
   Type[] types=assembly.GetTypes();Console.WriteLine("TARGET_MONO_GETTYPES_PASS "+types.Length+" runtime="+typeof(object).Assembly.FullName);
   Type binding=assembly.GetType("Quest3TriggerUI.v1224EmbodyOwner.UiAssistAceBinding",true);
   object x=Find(binding);Need(x!=null,"active capability");Need((bool)Call(x,binding,"Configure","PersonB"),"target");
   Call(x,binding,"Activate");Call(x,binding,"BuildAndShow","PersonB");
   var e=JayJayWon.GridsDisplay._uiActiveClothingEditor;
   Need(e.aceMode==47&&!e.isGazeSelectedMode&&e.aceRealClothingFilterActive&&e.personAtomNamesJSSC.val=="PersonB","dynamic mode/target");
   Need(JayJayWon.GameControlUI.gameControlDisplayMode==77&&JayJayWon.GameControlUI.gridsActivated&&JayJayWon.GameControlUI.Enabled==1,"dynamic display");
   Need(JayJayWon.GameControlUI.gridsDisplay.Built==1&&e.Refreshed=="PersonB","built");
   x=Find(binding);Need((bool)Call(x,binding,"Configure","PersonB"),"reuse");Call(x,binding,"Activate");Call(x,binding,"BuildAndShow","PersonB");
   Need(JayJayWon.GameControlUI.gridsDisplay.Built==1,"reused");e.Refreshed=null;Call(x,binding,"RefreshIfReused","PersonB");Need(e.Refreshed=="PersonB","refresh");
   Need(!(bool)Call(x,binding,"Configure","Missing"),"missing target rejected");
   JayJayWon.PatreonFeatures.patreonContentEnabled=false;Need(Find(binding)==null,"disabled edition rejected");
   JayJayWon.PatreonFeatures.patreonContentEnabled=true;JayJayWon.UIAGlobals.isActivePlugin=false;Need(Find(binding)==null,"inactive rejected");
   Console.WriteLine("ACTUAL_PUBLIC_ACE_TARGET_MONO_PASS");
   Type policy=assembly.GetType("Quest3TriggerUI.v1224EmbodyOwner.Q3UiPolicy",true);
   Need((bool)Call(null,policy,"Matches","Preset_Alice","alice",null),"literal search");
   Need((bool)Call(null,policy,"Matches","Preset_小黄","xh",new[]{"小黄"}),"pinyin alternative");
   Need(!(bool)Call(null,policy,"Matches","Preset_Alice","missing",new string[0]),"search excludes");
   Console.WriteLine("ACTUAL_PUBLIC_UI_POLICY_MATCH_PASS");
   return 0;
  }catch(ReflectionTypeLoadException ex){foreach(var q in ex.LoaderExceptions)Console.WriteLine(q);throw;}
 }
}