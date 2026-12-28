using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VaMSuiteUpdateWorker;

namespace VaMSuiteInstaller {
 public static class UpdateFixture {
  static int count;
  static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);count++;}
  static string Release(string tag,bool draft=false,bool pre=false,bool checksum=true,bool malicious=false){
   string f="VaM-Optimization-Suite-Installer-"+tag+".exe",p="https://github.com/nekokoshark/VaM-Optimization-Suite/releases/download/"+tag+"/";
   var assets=new System.Collections.Generic.List<object>{new{name=f,browser_download_url=malicious?"https://example.com/"+f:p+f,size=71000000}};
   if(checksum)assets.Add(new{name="SHA256-Installer.txt",browser_download_url=p+"SHA256-Installer.txt",size=120});
   return new JavaScriptSerializer().Serialize(new{tag_name=tag,draft=draft,prerelease=pre,assets=assets});
  }
  static void ExpectFailure(Action call,string label){bool failed=false;try{call();}catch(Exception e){failed=true;Console.WriteLine("EXPECTED "+e);}Check(failed,label);}
  static string H(string p){return Payload.HashFile(p);}
  static void WriteOld(string p,string exe){File.Copy(exe,p);using(var s=new FileStream(p,FileMode.Append))s.WriteByte(42);}
  public static int Main(string[] args){
   if(args.Length==0){if(Environment.GetEnvironmentVariable("VAM_UPDATER_FIXTURE_FAIL_START")=="1")return 3;string marker=Environment.GetEnvironmentVariable("VAM_UPDATER_FIXTURE_MARKER");if(!String.IsNullOrEmpty(marker))File.WriteAllText(marker,"RESTARTED");return 0;}
   if(args[0]=="--parent"){System.Threading.Thread.Sleep(1800);return 0;}
   if(args[0]=="--live-check"){
    try{
     var m=typeof(InstallerUpdater).GetMethod("TextAt",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
     string text=(string)m.Invoke(null,new object[]{"https://github.com/nekokoshark/VaM-Optimization-Suite/releases/download/v0.2.10-preview/SHA256-Installer.txt",16384L});
     string hash=InstallerUpdater.ParseChecksum(text,"VaM-Optimization-Suite-Installer-v0.2.10-preview.exe");
     Check(hash=="8e19c8744e6414d9a738a2a05eae6b7a153355402a12cf73ea4a198ddd2929f2","real GitHub asset redirect and checksum");
     return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}
   }

   try{
    var newer=InstallerUpdater.ParseRelease(Release("v0.4"),"0.3");Check(newer!=null&&newer.Tag=="v0.4","newer stable detected");
    Check(InstallerUpdater.ParseRelease(Release("v0.3.0"),"0.3")==null,"equivalent version ignored");
    Check(InstallerUpdater.ParseRelease(Release("v0.2.10"),"0.3")==null,"older version ignored numerically");
    Check(InstallerUpdater.ParseRelease(Release("v0.10"),"0.9")!=null,"numeric minor compare");
    Check(InstallerUpdater.ParseRelease(Release("v0.4-preview",pre:true),"0.3")==null,"preview ignored");
    Check(InstallerUpdater.ParseRelease(Release("v0.4",draft:true),"0.3")==null,"draft ignored");
    Check(InstallerUpdater.ParseRelease(Release("v0.4",checksum:false),"0.3")==null,"checksum absent ignored");
    Check(InstallerUpdater.ParseRelease(Release("v0.4",malicious:true),"0.3")==null,"external asset refused");
    string sha=new string('A',64),name="VaM-Optimization-Suite-Installer-v0.4.exe";
    Check(InstallerUpdater.ParseChecksum(sha+"  "+name+"\n",name)==sha.ToLowerInvariant(),"checksum exact file");
    ExpectFailure(()=>InstallerUpdater.ParseChecksum(sha+" wrong.exe",name),"wrong checksum asset rejected");
    ExpectFailure(()=>InstallerUpdater.ParseChecksum(sha+" "+name+"\n"+sha+" "+name,name),"duplicate checksum rows rejected");
    string root=Path.GetFullPath(args[1]),helper=Path.GetFullPath(args[2]);Directory.CreateDirectory(root);
    string me=System.Reflection.Assembly.GetExecutingAssembly().Location;
    string target=Path.Combine(root,"renamed 安装器.exe"),id=Guid.NewGuid().ToString("N"),stage=target+".update-"+id+".new.exe",marker=Path.Combine(root,"restarted.txt");
    WriteOld(target,me);File.Copy(me,stage);string old=H(target),next=H(stage);
    Environment.SetEnvironmentVariable("VAM_UPDATER_FIXTURE_MARKER",marker);
    using(var p=Process.Start(new ProcessStartInfo(target,"--parent"){UseShellExecute=false,CreateNoWindow=true})){
     var wargs=new[]{"--apply",p.Id.ToString(),target,stage,old,next,id};
     using(var worker=Process.Start(new ProcessStartInfo(helper,String.Join(" ",wargs.Select(Job.Quote))){UseShellExecute=false,CreateNoWindow=true})){
      Check(worker.WaitForExit(15000)&&worker.ExitCode==0,"embedded-style worker completes actual replace");
     }
    }
    Check(H(target)==next&&H(target+".update-"+id+".bak")==old,"target replaced and backup exact");
    Check(File.Exists(marker)&&File.ReadAllText(marker)=="RESTARTED","replacement restarted at original renamed path");
    string id2=Guid.NewGuid().ToString("N"),stage2=target+".update-"+id2+".new.exe";File.WriteAllText(stage2,"bad download");
    int deadPid;using(var p=Process.Start(new ProcessStartInfo(target,"--parent"){UseShellExecute=false,CreateNoWindow=true})){deadPid=p.Id;p.WaitForExit();}
    ExpectFailure(()=>Worker.Apply(deadPid,target,stage2,next,old,id2),"corrupted staged file refused");
    Check(H(target)==next,"failed hash leaves current installer untouched");
    ExpectFailure(()=>Worker.Apply(deadPid,target,stage2,next,H(stage2),id2),"invalid executable rejected before replacement");
    Check(H(target)==next,"invalid executable leaves current installer untouched");
    string id3=Guid.NewGuid().ToString("N"),stage3=target+".update-"+id3+".new.exe";
    WriteOld(stage3,me);
    Environment.SetEnvironmentVariable("VAM_UPDATER_FIXTURE_FAIL_START","1");
    ExpectFailure(()=>Worker.Apply(deadPid,target,stage3,next,H(stage3),id3),"valid executable reports startup failure");
    Environment.SetEnvironmentVariable("VAM_UPDATER_FIXTURE_FAIL_START",null);
    Check(H(target)==next,"failed restart restores original bytes");
    Console.WriteLine("UPDATE_FIXTURE_PASS "+count);return 0;
   }catch(Exception e){Console.Error.WriteLine(e);return 1;}
  }
 }
}
