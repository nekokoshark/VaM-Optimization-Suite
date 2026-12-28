using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VaMSuiteUpdateWorker {
 public static class Worker {
  static string Hash(string path){using(var s=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(s.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
  static bool Digest(string s){return s!=null&&Regex.IsMatch(s,@"^[0-9a-f]{64}$");}
  static string Normal(string p){return Path.GetFullPath(p);}
  static void WaitForParent(int pid,string target){
   Process p;try{p=Process.GetProcessById(pid);}catch(ArgumentException){return;}
   using(p){
    if(p.HasExited)return;
    try{if(!String.Equals(Normal(p.MainModule.FileName),target,StringComparison.OrdinalIgnoreCase))throw new IOException("更新等待的进程不匹配。");}
    catch(InvalidOperationException){if(p.HasExited)return;throw;}
    if(!p.WaitForExit(60000))throw new IOException("原安装器尚未退出，未覆盖。");
   }
  }
  public static void Apply(int parent,string target,string stage,string oldHash,string newHash,string id) {
   target=Normal(target);stage=Normal(stage);
   if(parent<=0||!Digest(oldHash)||!Digest(newHash)||!Regex.IsMatch(id,@"^[0-9a-f]{32}$")||
    !String.Equals(Path.GetExtension(target),".exe",StringComparison.OrdinalIgnoreCase)||
    !String.Equals(stage,target+".update-"+id+".new.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("更新参数无效。");
   string backup=target+".update-"+id+".bak",failed=target+".update-"+id+".failed";
   WaitForParent(parent,target);
   if(!File.Exists(target)||!File.Exists(stage)||File.Exists(backup)||File.Exists(failed)||
    Hash(target)!=oldHash||Hash(stage)!=newHash)throw new IOException("文件在更新前发生变化，已取消覆盖。");
   // Check the managed executable format before replacing the working installer.
   System.Reflection.AssemblyName.GetAssemblyName(stage);
   bool replaced=false;
   try {
    File.Replace(stage,target,backup);replaced=true;
    if(Hash(target)!=newHash||Hash(backup)!=oldHash)throw new IOException("覆盖后校验失败。");
    var psi=new ProcessStartInfo(target){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(target)};
    using(var p=Process.Start(psi)){if(p==null)throw new IOException("新安装器未启动。");if(p.WaitForExit(1500)&&p.ExitCode!=0)throw new IOException("新安装器启动失败。");}
   }catch(Exception problem) {
    if(replaced&&File.Exists(backup)&&Hash(backup)==oldHash){
     Exception last=null;bool restored=false;
     // A just-failed Windows process launch can briefly retain an executable handle.
     for(int attempt=0;attempt<20;attempt++){
      try{
       if(Hash(target)==oldHash){restored=true;break;}
       if(Hash(target)!=newHash)throw new InvalidDataException("安装器文件被其他程序修改，保留备份。");
       File.Replace(backup,target,failed);
       restored=Hash(target)==oldHash;
       if(restored)break;
      }catch(InvalidDataException){break;}
      catch(IOException e){last=e;}
      catch(UnauthorizedAccessException e){last=e;}
      System.Threading.Thread.Sleep(250);
     }
     if(!restored)throw new IOException("自动恢复未完成，可用原文件备份："+backup,last??problem);
    }
    throw;
   }
  }
  [STAThread] static int Main(string[] args) {
   try{
    int pid;if(args.Length!=7||args[0]!="--apply"||!Int32.TryParse(args[1],out pid))return 2;
    Apply(pid,args[2],args[3],args[4],args[5],args[6]);return 0;
   }catch(Exception e){MessageBox.Show("安装器更新未完成。\n"+e.Message,"VaM Optimization Suite 更新",MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
  }
 }
}
