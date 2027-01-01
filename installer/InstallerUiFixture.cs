using System;
using System.Reflection;
using System.Windows.Forms;
class InstallerUiFixture {
 static object Field(object x,string n){return x.GetType().GetField(n,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(x);}
 static void Assert(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
 static bool JobReplace(Form f){var j=f.GetType().GetMethod("BuildJob",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,new object[]{false,false});return (bool)Field(j,"Replace");}
 [STAThread] static int Main(string[] args){
 try{
  var a=Assembly.LoadFrom(args[0]);var t=a.GetType("VaMSuiteInstaller.InstallerForm",true);
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var f=(Form)Activator.CreateInstance(t,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{true},null)){
   var version=(ComboBox)Field(f,"gameVersion");var toggle=(CheckBox)Field(f,"replace");
   Assert(version.SelectedIndex==0&&toggle.Checked&&JobReplace(f),"13 initial backup and replace");
   toggle.Checked=false;Assert(!JobReplace(f),"13 opt-out preserved in job");
   version.SelectedIndex=1;Assert(toggle.Checked&&JobReplace(f),"03 initial backup and replace");
   toggle.Checked=false;Assert(!JobReplace(f),"03 opt-out preserved in job");
   version.SelectedIndex=0;Assert(!toggle.Checked&&!JobReplace(f),"13 opt-out preserved after switch");
   toggle.Checked=true;version.SelectedIndex=1;Assert(!toggle.Checked&&!JobReplace(f),"03 opt-out preserved after switch");
   version.SelectedIndex=0;Assert(toggle.Checked&&JobReplace(f),"13 enabling restored after switch");
  }
  Console.WriteLine("INSTALLER_UI_FIXTURE_PASS");return 0;
 }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}
