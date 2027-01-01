using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Collections.Generic;
class InstallerProgressFixture {
 static void Check(bool x,string n){if(!x)throw new Exception("FAIL "+n);Console.WriteLine("PASS "+n);}
 static object Field(object x,string n){return x.GetType().GetField(n,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(x);}
 static object Get(object x,string n){return x.GetType().GetProperty(n).GetValue(x,null);}
 static void Apply(object s,string line){s.GetType().GetMethod("Apply").Invoke(s,new object[]{line});}
 [STAThread] static int Main(string[] a){try{
 var asm=Assembly.LoadFrom(a[0]);var t=asm.GetType("VaMSuiteInstaller.InstallerProgressState",true);var s=Activator.CreateInstance(t,true);
 Check(Get(s,"Percent")==null,"initial indeterminate");
 Apply(s,"SUITE_STAGE verify");Check(Get(s,"Percent")==null,"verify indeterminate");
 Apply(s,"BC7_PROGRESS processed=0 total=10 converted=0 elapsedSeconds=0");Check((int)Get(s,"Percent")==0,"BC7 0");
 Apply(s,"BC7_PROGRESS processed=5 total=10 converted=3 elapsedSeconds=10");Check((int)Get(s,"Percent")==50&&((string)Get(s,"Detail")).Contains("10秒"),"BC7 count and estimate");
 Apply(s,"BC7_PROGRESS processed=11 total=10 converted=3 elapsedSeconds=10");Check((int)Get(s,"Percent")==50,"malformed count ignored");
 Apply(s,"BC7_PROGRESS processed=3 total=10 converted=2 elapsedSeconds=9");Check((int)Get(s,"Percent")==50,"out-of-order count ignored");
 Apply(s,"HEARTBEAT: scripts still running");Check((int)Get(s,"Percent")==50,"heartbeat preserves value");
 Apply(s,"BC7_PROGRESS processed=10 total=10 converted=6 elapsedSeconds=30");Check((int)Get(s,"Percent")==100&&((string)Get(s,"Detail")).Contains("仍需等待"),"BC7 100 is not overall success");
 Apply(s,"SUITE_STAGE performance");Check(Get(s,"Percent")==null,"new stage indeterminate");
 Apply(s,"BC7_PROGRESS processed=0 total=0 converted=0 elapsedSeconds=0");Check((int)Get(s,"Percent")==100,"no candidates");
 Apply(s,"RESTORE_USER_CONFIG_SAVED F:\\fixture\\saved.cfg");
 t.GetMethod("Finish").Invoke(s,new object[]{true,"恢复"});Check((int)Get(s,"Percent")==100&&((string)Get(s,"Detail")).Contains("备份位置"),"complete and saved-config notice");
 t.GetMethod("Finish").Invoke(s,new object[]{false,"恢复"});Check((int)Get(s,"Percent")==0&&((string)Get(s,"Stage")).Contains("未完成"),"failure avoids success");
 var job=asm.GetType("VaMSuiteInstaller.Job",true);var log=new List<string>();bool failed=false;
 try{job.GetMethod("RunPS").Invoke(null,new object[]{a[1],new string[0],new Action<string>(x=>log.Add(x))});}
 catch(TargetInvocationException e){failed=e.InnerException.Message.Contains("INSTALLER_ERROR RESTORE_CONFLICT")&&e.InnerException.Message.Contains("Performance Restore failed");var desc=(string)asm.GetType("VaMSuiteInstaller.InstallerErrorText").GetMethod("Describe").Invoke(null,new object[]{e.InnerException});Check(desc.Contains("自动恢复无法确认"),"specific Chinese conflict hint");}
 Check(failed&&log.Exists(x=>x.Contains("INSTALLER_ERROR")),"actual child stdout reason in exception and log");
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 var ftype=asm.GetType("VaMSuiteInstaller.InstallerForm",true);
 using(var f=(Form)Activator.CreateInstance(ftype,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{true},null)){
  f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-15000,-15000);f.Show();Application.DoEvents();
  var state=Field(f,"progressState");Apply(state,"BC7_PROGRESS processed=32 total=100 converted=20 elapsedSeconds=120");
  ((Stopwatch)Field(f,"workClock")).Start();ftype.GetMethod("RenderProgress",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,null);
  ftype.GetMethod("ShowPage",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,new object[]{Field(f,"logHost"),Field(f,"nLog")});Application.DoEvents();
  var bar=(ProgressBar)Field(f,"operationProgress");var detail=(Label)Field(f,"progressDetail");Check(bar.Visible&&bar.Value==32&&detail.Text.Contains("32 / 100")&&detail.Text.Contains("预计剩余"),"actual Qt-style WinForms progress panel");
  using(var bitmap=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bitmap,new Rectangle(0,0,f.Width,f.Height));bitmap.Save(a[2],ImageFormat.Png);}f.Close();
 }
 Console.WriteLine("INSTALLER_PROGRESS_FIXTURE_PASS");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
