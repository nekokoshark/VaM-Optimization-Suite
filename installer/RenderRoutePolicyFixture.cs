using System;
using System.Reflection;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
class RenderRoutePolicyFixture {
 static void Check(bool c,string n){if(!c)throw new Exception("FAIL "+n);Console.WriteLine("PASS "+n);}
 static object Invoke(Type t,string n,params object[] a){return t.GetMethod(n).Invoke(null,a);}
 static string Hash(string p){using(var s=SHA256.Create())using(var f=File.OpenRead(p))return BitConverter.ToString(s.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
 static void Set(object x,string n,object v){x.GetType().GetField(n).SetValue(x,v);}
 static object Job(Assembly asm,string root,string version,string profile,string vrs,bool append,bool restore){
  var job=Activator.CreateInstance(asm.GetType("VaMSuiteInstaller.Job",true),true);
  Set(job,"Root",root);Set(job,"GameVersion",version);Set(job,"Profile",profile);Set(job,"Vrs",vrs);Set(job,"Render",true);Set(job,"Replace",true);Set(job,"Fg",false);Set(job,"Optimize",false);Set(job,"Performance",false);Set(job,"Prebuild",false);Set(job,"Bc7",false);Set(job,"AddCompatibleRoute",append);Set(job,"Restore",restore);return job;
 }
 static List<string> Run(object job){var lines=new List<string>();job.GetType().GetMethod("Execute").Invoke(job,new object[]{new Action<string>(x=>{lines.Add(x);if(x.StartsWith("RENDER_")||x.StartsWith("INSTALL PASS")||x.StartsWith("RESTORE PASS"))Console.WriteLine(x);})});return lines;}
 static void CheckAutoUi(Assembly asm,string root){
  var t=asm.GetType("VaMSuiteInstaller.InstallerForm",true);
  using(var form=(Form)Activator.CreateInstance(t,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance,null,new object[]{true},null)){
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new System.Drawing.Point(-15000,-15000);form.Show();Application.DoEvents();
   var box=(TextBox)t.GetField("root",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
   var label=(Label)t.GetField("routeHint",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
   box.Text=root;for(int i=0;i<15;i++){Application.DoEvents();System.Threading.Thread.Sleep(50);}
   Check(label.Visible&&label.Text.Contains("SteamVR/OpenXR")&&label.Text.Contains("SteamVR/OpenVR")&&label.Text.Contains("PICO XR"),"actual form automatically detects A/B/C");
   form.Close();
  }
 }
 static void Test(Assembly asm,Type policy,string root,string version){
  var j=Path.Combine(root,@"tools\VaMSuiteRender\transaction.json");string api=Path.Combine(root,@"VaM_Data\Plugins\openvr_api.dll"),oldApi=Hash(api);
  Check((string)Invoke(policy,"RecordedLabel",root)==null,version+" initially unrecorded");
  Run(Job(asm,root,version,"PSP-SteamVR","fixed",false,false));
  string a=Path.Combine(root,"VaM Suite (PSP-SteamVR - VRS).bat"),b=Path.Combine(root,"VaM Suite (SteamVR-OpenVR - VRS).bat"),c=Path.Combine(root,"VaM Suite (PICOXR - VRS).bat");
  string aHash=Hash(a);Check(((string)Invoke(policy,"Inventory",root)).Contains("SteamVR/OpenXR"),version+" detects A");
  Run(Job(asm,root,version,"SteamVR-OpenVR","fixed",true,false));string bHash=Hash(b);
  Check(File.Exists(a)&&Hash(a)==aHash&&((string)Invoke(policy,"RecordedLabel",root)).Contains("SteamVR/OpenVR"),version+" B appends and A remains");
  string jHash=Hash(j),dxgi=Hash(Path.Combine(root,"dxgi.dll"));
  bool rejected=false;
  try{Run(Job(asm,root,version,"PICOXR","auto",true,false));}
  catch(TargetInvocationException ex){rejected=ex.InnerException.Message.Contains("RENDER_APPEND_CONFLICT");}
  Check(rejected&&!File.Exists(c)&&Hash(j)==jHash&&Hash(a)==aHash&&Hash(b)==bHash&&Hash(Path.Combine(root,"dxgi.dll"))==dxgi,version+" C conflict preserves A/B and journal");
  Run(Job(asm,root,version,"PICOXR","fixed",true,false));Check(File.Exists(c)&&Hash(a)==aHash&&Hash(b)==bHash&&((string)Invoke(policy,"RecordedLabel",root)).Contains("PICO XR"),version+" compatible C adds only its launcher");
  CheckAutoUi(asm,root);
  var config=Path.Combine(root,"vrperfkit_RSF.yml");byte[] original=File.ReadAllBytes(config);File.AppendAllText(config,"\n# fixture altered configuration");Check(((string)Invoke(policy,"Inventory",root)).Contains("共用文件已变"),version+" actual changed file detected");File.WriteAllBytes(config,original);
  Run(Job(asm,root,version,"SteamVR-OpenVR","fixed",false,true));Check(!File.Exists(a)&&!File.Exists(b)&&!File.Exists(c)&&!File.Exists(j)&&Hash(api)==oldApi,version+" merged restore preserves baseline");
 }
 [STAThread] static int Main(string[] a){try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);var asm=Assembly.LoadFrom(a[0]);var t=asm.GetType("VaMSuiteInstaller.RenderRoutePolicy",true);Test(asm,t,a[1],"1.22.0.3");Test(asm,t,a[2],"1.22.0.13");Console.WriteLine("REAL_DUAL_ROUTE_APPEND_PASS");return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
}
