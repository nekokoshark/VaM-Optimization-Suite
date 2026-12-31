using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VaMSuiteInstaller {
 static class Program {
  public const string Version = "0.4";
  [STAThread] static int Main(string[] args) {
   if(args.Length==2 && args[0]=="--self-test") {
    try { using(var w=Assembly.GetExecutingAssembly().GetManifestResourceStream("VaMSuite.UpdateWorker.exe")){if(w==null||w.Length==0)throw new InvalidDataException("Embedded update worker missing");} using(var p=new Payload()){p.Verify();foreach(string n in new[]{"radial-overview.png","radial-functions-1.png","radial-functions-2.png","radial-hair.png","keyboard.png","bindings.png","performance-loading.png","performance-cpu.png","performance-hair-lighting.png","performance-hair.png","performance-vr.png"})using(var img=p.ReadGuideImage(n)){if(img.Width<1000||img.Height<700)throw new InvalidDataException("Guide size");}File.WriteAllText(args[1],"PAYLOAD_SELF_TEST_PASS "+p.Count+" entries, all embedded hashes verified; GUIDE_IMAGES_PASS 11",Encoding.UTF8);} return 0; }
    catch(Exception e){File.WriteAllText(args[1],e.ToString());return 1;}
   }
   if(args.Length==3 && args[0]=="--check-only") {
    var lines=new List<string>(); try {
     var job=new Job {Root=args[1],Profile="VDXR",Vrs="auto",Fg=true,Optimize=false,Check=true};
     job.Execute(x=>lines.Add(x));File.WriteAllLines(args[2],lines.ToArray(),Encoding.UTF8);return 0;
    } catch(Exception ex){lines.Add(ex.ToString());File.WriteAllLines(args[2],lines.ToArray(),Encoding.UTF8);return 1;}
   }
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   if(args.Length==2 && (args[0]=="--preview" || args[0]=="--preview-help" || args[0]=="--preview-guide")){InstallerForm.SavePreview(args[1],args[0]=="--preview-help",args[0]=="--preview-guide");return 0;}
   Application.Run(new InstallerForm());return 0;
  }
 }
 sealed class Payload : IDisposable {
  Stream stream; ZipArchive zip; Dictionary<string,string> hashes=new Dictionary<string,string>(StringComparer.Ordinal);
  public int Count {get{return hashes.Count;}}
  public Payload(){
   stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("VaMSuite.Payload.zip");
   if(stream==null)throw new InvalidOperationException("Embedded payload missing");
   zip=new ZipArchive(stream,ZipArchiveMode.Read,false);
   ZipArchiveEntry idx=zip.GetEntry("payload.sha256");
   if(idx==null)throw new InvalidDataException("Payload checksum index missing");
   using(var reader=new StreamReader(idx.Open(),Encoding.UTF8)) {
    string line;while((line=reader.ReadLine())!=null) { if(line.Length<67||line[64]!=' '||line[65]!=' ')throw new InvalidDataException("Checksum index");hashes.Add(line.Substring(66),line.Substring(0,64));}
   }
  }
  static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
  public static string HashFile(string p){using(var sha=SHA256.Create())using(var f=File.OpenRead(p))return Hex(sha.ComputeHash(f));}
  public void Verify(){
   if(zip.Entries.Count!=hashes.Count+1)throw new InvalidDataException("Unexpected payload entries");
   foreach(var kv in hashes){var entry=zip.GetEntry(kv.Key);if(entry==null)throw new InvalidDataException("Missing "+kv.Key);
    using(var s=entry.Open())using(var sha=SHA256.Create())if(Hex(sha.ComputeHash(s))!=kv.Value)throw new InvalidDataException("Checksum mismatch "+kv.Key);}
  }
  public Bitmap ReadGuideImage(string name){
   if(Path.GetFileName(name)!=name || !name.EndsWith(".png",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid guide name");
   string path="guide/"+name,expected;
   if(!hashes.TryGetValue(path,out expected))throw new InvalidDataException("Guide not included: "+name);
   var entry=zip.GetEntry(path);if(entry==null)throw new InvalidDataException("Guide missing: "+name);
   using(var b=new MemoryStream()){
    using(var s=entry.Open())s.CopyTo(b);
    b.Position=0;using(var sha=SHA256.Create())if(Hex(sha.ComputeHash(b))!=expected)throw new InvalidDataException("Guide checksum: "+name);
    b.Position=0;using(var image=Image.FromStream(b))return new Bitmap(image);
   }
  }
  public static string SafePath(string root,string rel){
   if(Path.IsPathRooted(rel)||rel.Split('/','\\').Contains(".."))throw new InvalidDataException("Unsafe path");
   string basePath=Path.GetFullPath(root).TrimEnd('\\')+"\\";
   string p=Path.GetFullPath(Path.Combine(basePath,rel.Replace('/','\\')));
   if(!p.StartsWith(basePath,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unsafe output");
   return p;
  }
  public void Extract(string dest,string prefix,Func<string,bool> include,Action<string> log){
   foreach(var kv in hashes.Where(k=>k.Key.StartsWith(prefix,StringComparison.Ordinal))){
    string rel=kv.Key.Substring(prefix.Length); if(!include(rel))continue;
    string p=SafePath(dest,rel);Directory.CreateDirectory(Path.GetDirectoryName(p));
    if(File.Exists(p)){if(HashFile(p)==kv.Value)continue;throw new IOException("Existing dependency differs: "+p);}
    string tmp=p+"."+Guid.NewGuid().ToString("N")+".part";
    var entry=zip.GetEntry(kv.Key);
    using(var i=entry.Open())using(var o=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))i.CopyTo(o);
    if(HashFile(tmp)!=kv.Value)throw new InvalidDataException("Extracted file checksum mismatch");
    File.Move(tmp,p);if(log!=null)log("Verified "+rel);
   }
  }
  public void Dispose(){zip.Dispose();stream.Dispose();}
 }
 sealed class Job {
  public string Root,Profile,Vrs;public bool Optimize,Performance,Fg,Bc7,Replace,Restore,Check,Prebuild=true;
  public bool OpenVR {get{return Profile=="SteamVR-OpenVR";}}
  public static string Quote(string s) { // Windows command-line quoting
   var b=new StringBuilder("\"");int slash=0;
   foreach(char c in s){if(c=='\\'){slash++;continue;}if(c=='"'){b.Append('\\',slash*2+1).Append('"');slash=0;}else{b.Append('\\',slash).Append(c);slash=0;}}
   b.Append('\\',slash*2).Append('"');return b.ToString();
  }
  public static void RunPS(string script,IEnumerable<string> args,Action<string> log){
   var psi=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell\\v1.0\\powershell.exe"));
   var all=new List<string>{"-NoProfile","-NonInteractive","-ExecutionPolicy","RemoteSigned","-File",script};all.AddRange(args);
   psi.Arguments=String.Join(" ",all.Select(Quote));psi.UseShellExecute=false;psi.CreateNoWindow=true;psi.RedirectStandardOutput=true;psi.RedirectStandardError=true;psi.RedirectStandardInput=true;
   psi.EnvironmentVariables["PSModulePath"]=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\Modules")+";"+Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"WindowsPowerShell\Modules");
   psi.WorkingDirectory=Path.GetDirectoryName(script);var errors=new Queue<string>();var recent=new Queue<string>();var sync=new object();Action<Queue<string>,string> capture=(q,line)=>{if(line==null)return;lock(sync){if(q.Count>=12)q.Dequeue();q.Enqueue(line);log(line);}};using(var p=new Process()){p.StartInfo=psi;p.OutputDataReceived+=(s,e)=>capture(recent,e.Data);p.ErrorDataReceived+=(s,e)=>capture(errors,e.Data);
    p.Start();p.StandardInput.Close();p.BeginOutputReadLine();p.BeginErrorReadLine();while(!p.WaitForExit(15000)){lock(sync){log("HEARTBEAT: "+Path.GetFileName(script)+" still running; transaction in progress.");}}p.WaitForExit();if(p.ExitCode!=0){string detail=String.Join(Environment.NewLine,(errors.Count>0?errors:recent).ToArray());if(detail.Length>1400)detail=detail.Substring(0,1400)+"...";throw new InvalidOperationException(Path.GetFileName(script)+" failed with exit code "+p.ExitCode+Environment.NewLine+Environment.NewLine+detail+Environment.NewLine+"See Run Log for full output.");}}
  }
  public void Execute(Action<string> log){
   Root=Path.GetFullPath(Root);if(!File.Exists(Path.Combine(Root,"VaM.exe")) || !Directory.Exists(Path.Combine(Root,"VaM_Data")))throw new InvalidOperationException("Please select the folder containing VaM.exe and VaM_Data.");
   if(OpenVR&&Fg)throw new InvalidOperationException("OFXR requires OpenXR");
   string baseDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VaM-Optimization-Suite","Installer",Program.Version);
   string optCache=Path.Combine(baseDir,"optimization-cache"),renderCache=Path.Combine(baseDir,"render-cache"),work=Path.Combine(baseDir,"work-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(work);
   using(var payload=new Payload()){
    log("Verifying embedded payload SHA-256...");payload.Verify();
    payload.Extract(work,"scripts/",x=>true,log);
    if(Optimize||Restore)payload.Extract(optCache,"optimization-cache/",x=>!Restore||x.StartsWith("VaM_Load_Acceleration_")||x.StartsWith("VaM.Performance-"),log);
    if(!Restore)payload.Extract(renderCache,"render-cache/",x=> ((Vrs=="auto"&&(x.StartsWith("EyeVRS-")||x.StartsWith("openvr_api-")))||(Vrs=="fixed"&&x.StartsWith("VRPerfKit-"))||(Fg&&x=="OFXR-VRS-V068.zip")),log);
   }
   string opt=Path.Combine(work,"optimization","Install-Optimization.ps1"),render=Path.Combine(work,"render","Install-Render.ps1");
   string optProf=OpenVR?"PSP-SteamVR":Profile;
   if(Restore){
    string txn=Path.Combine(Root,"tools","VaMSuiteRender","transaction.json");
    if(File.Exists(txn))RunPS(Path.Combine(work,"render","Restore-Render.ps1"),new[]{"-VaMRoot",Root},log);
    string state=Path.Combine(Root,"VaMSuiteOptimization","state.json");
    if(File.Exists(state))RunPS(opt,new[]{"-Action","Restore","-GameRoot",Root,"-Profile",optProf,"-PackageDir",optCache},log);
    log("Restore complete for the recorded suite transactions. Unrelated files retained.");return;
   }
   var b=new List<string>{"-VaMRoot",Root,"-CacheRoot",renderCache,"-OnlyProfile",Profile,"-RequireExplicitReplace"};
   if(Check)b.Add("-Check");if(Vrs=="none")b.Add("-NoVRS");if(Vrs=="fixed")b.Add("-FixedOnly");if(!Fg)b.Add("-NoFG");if(Replace&&!Check)b.Add("-ReplaceExisting");
   // Before modifying the core, surface render collisions that need consent.
   if(!Check&&!Replace){var plan=new List<string>(b);plan.Add("-PlanOnly");RunPS(render,plan,log);}
   if(!Check)RunPS(Path.Combine(work,"Ensure-Prerequisites.ps1"),new[]{"-CacheRoot",renderCache},log);
   if(Optimize){
    var a=new List<string>{"-Action",Check?"Check":"Install","-GameRoot",Root,"-Profile",optProf,"-PackageDir",optCache};
    if(Bc7&&!Check)a.Add("-BC7");if(!Prebuild&&!Check)a.Add("-SkipPrebuild");if(!Performance)a.Add("-SkipPerformance");RunPS(opt,a,log);
   }
   RunPS(render,b,log);
   log(Check?"Static check finished. No game started.":"Installation finished. Use the new selected runtime launcher in the game root. No game launched.");
  }
 }
}
