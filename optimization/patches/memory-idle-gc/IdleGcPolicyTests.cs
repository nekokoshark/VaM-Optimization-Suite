using System;
public class SuperController {public static SuperController singleton=new SuperController();public bool MainHUDVisible;}
namespace VaM.Memory{internal static class UiBridge{internal static bool VrActivity{get;set;}}}
namespace Quest3TriggerUI{
internal static partial class PresetSweepGate{
 private static bool Room=true,Exhausted=false;private static long Free=100,Cap=1000;
 private static float _idleInteractiveDeferAt;
 private static bool MemoryHeadroom(){return Room;}
 private static bool HeapNearExhaustion(out long free,out long cap){free=Free;cap=Cap;return Exhausted;}
 private static void Log(string text){}
 private static void Assert(bool c,string s){if(!c)throw new Exception(s);}
 public static void Main(){
  SuperController.singleton.MainHUDVisible=true;
  Assert(ShouldDeferInteractiveIdleGc(100f),"visible HUD defer");
  Assert(ShouldDeferInteractiveIdleGc(107f),"defer before limit");
  Assert(!ShouldDeferInteractiveIdleGc(108f),"8s max");
  Assert(ShouldDeferInteractiveIdleGc(110f),"new collection can defer");
  Room=false;Assert(!ShouldDeferInteractiveIdleGc(111f),"urgent physical pressure acts now");Room=true;
  Exhausted=true;Assert(!ShouldDeferInteractiveIdleGc(112f),"near heap exhaustion acts now");Exhausted=false;
  Free=-1;Cap=-1;Assert(!ShouldDeferInteractiveIdleGc(113f),"unknown headroom acts now");Free=100;Cap=1000;
  SuperController.singleton.MainHUDVisible=false;Assert(!ShouldDeferInteractiveIdleGc(114f),"quiet acts now");
  VaM.Memory.UiBridge.VrActivity=true;Assert(ShouldDeferInteractiveIdleGc(115f),"VR input defer");
  VaM.Memory.UiBridge.VrActivity=false;Assert(!ShouldDeferInteractiveIdleGc(116f),"release ends deferral");
  Console.WriteLine("PASS maximum 8s deferral, HUD and VR, release, headroom, heap pressure, unknown telemetry");
 }
}}
