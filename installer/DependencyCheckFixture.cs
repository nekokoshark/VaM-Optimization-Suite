using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Windows.Forms;
class DependencyCheckFixture {
 static object Field(object x,string n){return x.GetType().GetField(n,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(x);}
 static void Assert(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
 static Dictionary<string,string> Snapshot(string root){var d=new Dictionary<string,string>();foreach(string p in Directory.GetFiles(root,"*",SearchOption.AllDirectories))using(var s=File.OpenRead(p))using(var h=SHA256.Create())d[p]=BitConverter.ToString(h.ComputeHash(s));return d;}
 static bool Same(Dictionary<string,string>a,Dictionary<string,string>b){return a.Count==b.Count&&a.All(x=>b.ContainsKey(x.Key)&&b[x.Key]==x.Value);}
 static Color Dot(ListViewItem row){return row.ForeColor;}
 [STAThread]static int Main(string[] args){
 try{
  var a=Assembly.LoadFrom(args[0]);
  Assert((string)a.GetType("VaMSuiteInstaller.Program").GetField("Version",BindingFlags.Public|BindingFlags.Static).GetValue(null)=="0.5.4","version constant");
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var type=a.GetType("VaMSuiteInstaller.InstallerForm",true);
  using(var f=(Form)Activator.CreateInstance(type,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{true},null)){
   f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-15000,-15000);f.Show();Application.DoEvents();
   var button=(Button)Field(f,"dependencyCheck");var install=(Button)Field(f,"install");var version=(ComboBox)Field(f,"gameVersion");var profile=(ComboBox)Field(f,"profile");var vrs=(ComboBox)Field(f,"vrs");var root=(TextBox)Field(f,"root");
   Assert(button.Text=="依赖检查"&&button.Top>install.Bottom&&button.Right<=install.Right&&button.Enabled,"visible bottom-right dependency button layout");
   foreach(string versionName in new[]{"13","03","invalid"}){
    version.SelectedIndex=versionName=="03"?1:0;profile.SelectedIndex=versionName=="03"?2:3;
    if(versionName=="13")vrs.SelectedIndex=1;
    string dir=Path.Combine(args[1],versionName);root.Text=dir;Application.DoEvents();
    var before=Directory.Exists(dir)?Snapshot(dir):new Dictionary<string,string>();
    Exception failure=null;bool seen=false;DateTime start=DateTime.UtcNow;
    using(var timer=new Timer{Interval=100}){
     timer.Tick+=(s,e)=>{
      try{
       var dlg=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x.GetType().Name=="DependencyDialog");
       if(dlg==null)return;
       dlg.ShowInTaskbar=false;dlg.Location=new Point(-15000,-15000);
       var list=(ListView)Field(dlg,"list");
       if(list.Items.Count==0){if((DateTime.UtcNow-start).TotalSeconds>20)throw new Exception("timeout waiting dependency rows");return;}
       var rows=list.Items.Cast<ListViewItem>().ToArray();Func<string,ListViewItem> find=key=>rows.First(x=>x.SubItems[1].Text.Contains(key));
       if(versionName=="invalid"){Assert(rows.Length==1&&rows[0].SubItems[2].Text.Contains("错误目录"),"invalid root actionable row");}
       else{
        Assert(find("游戏版本").SubItems[2].Text.Contains("文件指纹一致"),versionName+" correct version");
        Assert(find("插件加载").SubItems[2].Text.Contains("缺失")&&Dot(find("插件加载")).G>Dot(find("插件加载")).B,versionName+" missing bundled yellow");
        var ui=find("UI Assist ACE");
        if(versionName=="13"){
         Assert(ui.SubItems[2].Text.Contains("已找到")&&Dot(ui).G>Dot(ui).R&&ui.SubItems[3].Text.Contains("需在 VaM"),"13 compatible ACE file green + runtime note");
         Assert(find("UI Assist 依赖").SubItems[2].Text.Contains("手动获取")&&Dot(find("UI Assist 依赖")).R>Dot(find("UI Assist 依赖")).G,"13 missing manual red");
         Assert(find("VRS · DXGI").SubItems[2].Text.Contains("版本/哈希不符"),"13 wrong proxy red");
         Assert(find("浏览器联动").SubItems[2].Text.Contains("版本需确认"),"unknown optional version not green");
         Assert(find("头发 · OnePassHair").SubItems[2].Text.Contains("内置")||find("头发 · OnePassHair").SubItems[2].Text.Contains("自动安装"),"13 OPH included");
        }else{
         Assert(ui.SubItems[2].Text.Contains("Free 81")&&Dot(ui).R>Dot(ui).G,"03 Free81 ACE incompatible red");
         Assert(find("UI Assist 依赖").SubItems[2].Text.Contains("已找到"),"03 AtomCatalogue found");
         Assert(find("完整 A9").SubItems[2].Text.Contains("03 不提供"),"03 hair modes explicitly absent");
        }
       }
       using(var bitmap=new Bitmap(dlg.Width,dlg.Height)){dlg.DrawToBitmap(bitmap,new Rectangle(0,0,dlg.Width,dlg.Height));bitmap.Save(Path.Combine(args[2],"dialog-"+versionName+".png"),ImageFormat.Png);}
       seen=true;timer.Stop();dlg.Close();
      }catch(Exception ex){failure=ex;timer.Stop();foreach(Form dlg in Application.OpenForms.Cast<Form>().ToArray())if(dlg.GetType().Name=="DependencyDialog")dlg.Close();}
     };
     Console.WriteLine("PRE button enabled="+button.Enabled+" visible="+button.Visible+" busy="+Field(f,"busy")+" forms="+Application.OpenForms.Count);timer.Start();button.PerformClick();while(!seen&&failure==null&&(DateTime.UtcNow-start).TotalSeconds<25){Application.DoEvents();System.Threading.Thread.Sleep(20);}timer.Stop();
    }
    if(failure!=null)throw failure;Assert(seen,versionName+" actual modal click");
    if(Directory.Exists(dir))Assert(Same(before,Snapshot(dir)),versionName+" game fixture unchanged");
   }
   using(var bitmap=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bitmap,new Rectangle(0,0,f.Width,f.Height));bitmap.Save(Path.Combine(args[2],"button-layout.png"),ImageFormat.Png);}
   f.Close();
  }
  Console.WriteLine("DEPENDENCY_CHECK_UI_FIXTURE_PASS");return 0;
 }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}