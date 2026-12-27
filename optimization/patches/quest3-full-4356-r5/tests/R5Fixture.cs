using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
public static class R5Fixture
{
 const BindingFlags All=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
 static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
 static Type TypeOf(Assembly a,string type){return a.GetType("Quest3TriggerUI.v1224EmbodyOwner."+type,true);}
 static object Invoke(Type t,object owner,string method,params object[] args){return t.GetMethod(method,All).Invoke(owner,args);}
 static int Count(string text,string mark){int n=0,pos=0;while((pos=text.IndexOf(mark,pos,StringComparison.Ordinal))>=0){n++;pos+=mark.Length;}return n;}
 static void StateFixture(Assembly a)
 {
   var t=TypeOf(a,"FreezeWatchState");var state=Activator.CreateInstance(t,true);
   var rows=new List<string>();Action<string> emit=rows.Add;
   Action<long,long,bool> observe=delegate(long gap,long cpu,bool known){Invoke(t,state,"Observe",gap,cpu,known,"test bracket","7:ace",emit);};
   observe(900,0,true);observe(5000,10,true);observe(6000,10,true);observe(15000,10,true);observe(30000,10,true);observe(35000,10,true);
   Need(rows.Count==3,"one 5/15/30 marker");
   Need(rows[0].Contains("elapsed=5s")&&rows[1].Contains("elapsed=15s")&&rows[2].Contains("elapsed=30s"),"thresholds");
   Need(rows[2].Contains("classification=low_cpu_wait")&&rows[2].Contains("panel=7:ace"),"low cpu + correlation");
   observe(100,0,true);Need(rows.Count==4&&rows[3].Contains("[watchdog-recovered]"),"recovery");
   observe(5000,5000,true);Need(rows[4].Contains("classification=busy"),"busy");
   Invoke(t,state,"Reset");observe(50,0,true);Need(rows.Count==5,"reset suppresses recovered");
   observe(5000,0,false);Need(rows[5].Contains("classification=unknown"),"unknown");
   var q=TypeOf(a,"Q3Diagnostics");
   Need((int)Invoke(q,null,"ParseMode","off")==0&&(int)Invoke(q,null,"ParseMode","Normal")==1&&
        (int)Invoke(q,null,"ParseMode","verbose")==2&&(int)Invoke(q,null,"ParseMode","nonsense")==1,"diagnostic level");
   Console.WriteLine("R5_TARGET_STATE_PASS low/busy/unknown, exact thresholds, reset, panel, level");
 }
 static void WorkerFixture(Assembly a)
 {
   // Set only this isolated Mono process's BepInEx config path.
   string dir=Path.Combine(Path.GetTempPath(),"q3-watchdog-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
   var flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
   var prop=typeof(BepInEx.Paths).GetProperty("ConfigPath",flags);
   var setter=prop.GetSetMethod(true);Need(setter!=null,"BepInEx.ConfigPath setter unavailable");
   setter.Invoke(null,new object[]{dir});
   string file=Path.Combine(dir,"Quest3TriggerUI.longframe-watch.log");
   var t=TypeOf(a,"Q3Watchdog");
   Invoke(t,null,"Start");Invoke(t,null,"PublishPanel","9:browser");Invoke(t,null,"PublishBracket","fixture-work");
   Thread.Sleep(5600);
   Need(File.Exists(file),"independent log absent");
   string text=File.ReadAllText(file);
   Need(Count(text,"[watchdog-live]")==1&&text.Contains("elapsed=5s")&&text.Contains("panel=9:browser"),"live marker");
   Invoke(t,null,"Tick");Thread.Sleep(300);
   text=File.ReadAllText(file);Need(Count(text,"[watchdog-recovered]")==1,"recovery marker");
   Invoke(t,null,"Standby",true);Thread.Sleep(5600);
   text=File.ReadAllText(file);Need(Count(text,"[watchdog-live]")==1,"explicit standby suppression");
   Invoke(t,null,"Standby",false);Invoke(t,null,"Tick");Thread.Sleep(100);Invoke(t,null,"Stop");Thread.Sleep(300);
   Console.WriteLine("R5_ACTUAL_WORKER_PASS live/recovered + explicit standby; "+file);
 }
 public static int Main(){
   var a=Assembly.Load(File.ReadAllBytes(Environment.GetEnvironmentVariable("Q3_TEST_PAYLOAD")));
   var types=a.GetTypes();Console.WriteLine("R5_GETTYPES_PASS "+types.Length+" baseline runtime="+typeof(object).Assembly.FullName);
   StateFixture(a);
   if(Environment.GetEnvironmentVariable("Q3_TEST_WORKER")=="1")WorkerFixture(a);
   return 0;
 }
}