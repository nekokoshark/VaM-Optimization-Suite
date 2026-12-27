using System;using System.Reflection;using System.Runtime.CompilerServices;using HarmonyLib;
public class Atom{public string Name;public Atom(string n){Name=n;}}
public class DAZClothingItem{public Atom containingAtom;}
public class SuperController{public static SuperController singleton=new SuperController();public Atom GetAtomByUid(string id){return id=="A"?Fixture.A:id=="B"?Fixture.B:null;}}
namespace UnityEngine{public static class Debug{public static void LogWarning(object m){Console.WriteLine("PATCH_WARNING "+m);}}}
namespace Quest3TriggerUI {
 internal static class AssemblyCatalog {internal static Assembly FindByType(string n){return typeof(Fixture).Assembly;}}
 internal static class PersonUndo {internal static int Captures,Disposed;internal static Atom Last;
 internal static Edit Begin(Atom target,string label){Last=target;return new Edit();}
 internal static void Capture(string n){Captures++;}
 internal sealed class Edit:IDisposable{public void Dispose(){Disposed++;}}}}
namespace JayJayWon{
 public sealed class ActiveClothingEditorDisplay{private string _currentACEAtomName="A";[MethodImpl(MethodImplOptions.NoInlining)]public void RemoveSelectedButtonActivated(){Console.WriteLine("ORIGINAL zero args");}}
 public sealed class ACEPlusDisplay{[MethodImpl(MethodImplOptions.NoInlining)]public void UndressSelectedButtonActivated(int dummy,string personUid){Console.WriteLine("ORIGINAL arg1 "+personUid);}}
 public sealed class ClothingItemPreset{[MethodImpl(MethodImplOptions.NoInlining)]public static void LoadPreset(DAZClothingItem item){Console.WriteLine("ORIGINAL static");}}}
namespace AUI.ClothingUI{public sealed class ClothingPanel{[MethodImpl(MethodImplOptions.NoInlining)]public void ToggleActive(DAZClothingItem item){Console.WriteLine("ORIGINAL AUI toggle");}}}
public static class Fixture {
 public static readonly Atom A=new Atom("A"),B=new Atom("B");
 static void Need(Atom expected,int count){if(Quest3TriggerUI.PersonUndo.Last!=expected||Quest3TriggerUI.PersonUndo.Captures!=count||Quest3TriggerUI.PersonUndo.Disposed!=count)throw new Exception("Expected "+expected.Name+" "+count+" got "+Quest3TriggerUI.PersonUndo.Captures+"/"+Quest3TriggerUI.PersonUndo.Disposed);}
 public static int Main(){Console.WriteLine("Mono framework "+typeof(object).Assembly.FullName+" Harmony "+typeof(Harmony).Assembly.FullName);
 Quest3TriggerUI.PersonUndoHooks.Install(typeof(Fixture).Assembly,new Harmony("q3.fixture.compat"));
 new JayJayWon.ActiveClothingEditorDisplay().RemoveSelectedButtonActivated();Need(A,1);
 new JayJayWon.ACEPlusDisplay().UndressSelectedButtonActivated(42,"B");Need(B,2);
 JayJayWon.ClothingItemPreset.LoadPreset(new DAZClothingItem{containingAtom=A});Need(A,3);
 new AUI.ClothingUI.ClothingPanel().ToggleActive(new DAZClothingItem{containingAtom=B});Need(B,4);
 Console.WriteLine("HARMONY_TARGET_UNDO_PASS 4 actual patched methods");return 0;}
}