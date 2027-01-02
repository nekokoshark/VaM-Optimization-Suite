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
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VaMSuiteInstaller {
 static class Program {
  public const string Version = "0.5.6";
  [STAThread] static int Main(string[] args) {
   if(args.Length==2 && args[0]=="--self-test") {
    try { using(var w=Assembly.GetExecutingAssembly().GetManifestResourceStream("VaMSuite.UpdateWorker.exe")){if(w==null||w.Length==0)throw new InvalidDataException("Embedded update worker missing");} using(var p=new Payload()){p.Verify();foreach(string n in new[]{"radial-overview.png","radial-functions-1.png","radial-functions-2.png","radial-hair.png","keyboard.png","bindings.png","performance-loading.png","performance-cpu.png","performance-hair-lighting.png","performance-hair.png","performance-vr.png"})using(var img=p.ReadGuideImage(n)){if(img.Width<1000||img.Height<700)throw new InvalidDataException("Guide size");}File.WriteAllText(args[1],"PAYLOAD_SELF_TEST_PASS "+p.Count+" entries, all embedded hashes verified; GUIDE_IMAGES_PASS 11",Encoding.UTF8);} return 0; }
    catch(Exception e){File.WriteAllText(args[1],e.ToString());return 1;}
   }
   if((args.Length==3 || args.Length==4) && args[0]=="--check-only") {
    var lines=new List<string>();
    string version=args.Length==4?args[1]:VersionProfile.V13;
    int rootIndex=args.Length==4?2:1, logIndex=rootIndex+1;
    try {
     var selected=VersionProfile.For(version);
     var job=new Job {Root=args[rootIndex],GameVersion=version,Profile="VDXR",Vrs=selected.DynamicVrsCertified?"auto":selected.FixedVrsCertified?"fixed":"none",Fg=selected.FgCertified,Optimize=selected.IsLegacy&&selected.OptimizationCertified,Prebuild=selected.PrebuildCertified,Render=selected.RenderCertified||!selected.Certified,Check=true};
     job.Execute(x=>lines.Add(x));File.WriteAllLines(args[logIndex],lines.ToArray(),Encoding.UTF8);return 0;
    } catch(Exception ex){lines.Add(ex.ToString());File.WriteAllLines(args[logIndex],lines.ToArray(),Encoding.UTF8);return 1;}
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
  public string ReadVerifiedText(string path){
   string expected;
   if(!hashes.TryGetValue(path,out expected))throw new InvalidDataException("Dependency manifest missing: "+path);
   var entry=zip.GetEntry(path);
   if(entry==null||entry.Length<0||entry.Length>4*1024*1024)throw new InvalidDataException("Invalid dependency manifest: "+path);
   using(var b=new MemoryStream()){
    using(var input=entry.Open())input.CopyTo(b);
    var bytes=b.ToArray();using(var sha=SHA256.Create())if(Hex(sha.ComputeHash(bytes))!=expected)throw new InvalidDataException("Dependency manifest checksum mismatch: "+path);
    return Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
   }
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
 sealed class VersionProfile {
  public const string V13="1.22.0.13", V03="1.22.0.3";
  public readonly string GameVersion,CacheSubdirectory;
  public readonly bool OptimizationCertified,RenderCertified,FixedVrsCertified,DynamicVrsCertified,FgCertified;
  public readonly bool PerformanceCertified,Bc7Certified,PrebuildCertified;
  public bool Certified {get{return OptimizationCertified||RenderCertified;}}
  public bool IsLegacy {get{return GameVersion==V03;}}
  // 03 optimization admission is restricted to its independent compatibility package.
  public bool FullOptimizationCertified {get{return OptimizationCertified&&PerformanceCertified&&Bc7Certified&&PrebuildCertified;}}
  public const string LegacyCompatibilityLabel="03\u57fa\u7840\u517c\u5bb9\uff08\u975e\u5b8c\u6574\u7248\uff09";
  VersionProfile(string version,string cache,bool optimizationCertified,bool renderCertified,bool fixedVrsCertified,bool dynamicVrsCertified,bool fgCertified):this(version,cache,optimizationCertified,renderCertified,fixedVrsCertified,dynamicVrsCertified,fgCertified,version==V13&&optimizationCertified,version==V13&&optimizationCertified,version==V13&&optimizationCertified){}
  VersionProfile(string version,string cache,bool optimizationCertified,bool renderCertified,bool fixedVrsCertified,bool dynamicVrsCertified,bool fgCertified,bool performanceCertified,bool bc7Certified,bool prebuildCertified){
   if((performanceCertified||bc7Certified||prebuildCertified)&&!optimizationCertified)throw new ArgumentException("Optimization submodule requires its version-specific base package.");
   if((fixedVrsCertified||dynamicVrsCertified||fgCertified)&&!renderCertified)throw new ArgumentException("Render submodule requires certified route.");
   if(dynamicVrsCertified&&!fixedVrsCertified)throw new ArgumentException("Dynamic VRS requires a certified fixed fallback.");
   GameVersion=version;CacheSubdirectory=cache;OptimizationCertified=optimizationCertified;RenderCertified=renderCertified;FixedVrsCertified=fixedVrsCertified;DynamicVrsCertified=dynamicVrsCertified;FgCertified=fgCertified;PerformanceCertified=performanceCertified;Bc7Certified=bc7Certified;PrebuildCertified=prebuildCertified;
  }
  public static VersionProfile For(string version){
   if(version==V13)return new VersionProfile(V13,"",true,true,true,true,true);
   if(version==V03)return new VersionProfile(V03,V03,true,true,true,true,true,true,true,false);
   throw new InvalidOperationException("Unsupported VaM version selection: "+(version??"<null>"));
  }
  public string PayloadPath(string area){return area+"/"+(GameVersion==V13?"":"versions/"+GameVersion+"/");}
  public static bool IsDirectPayload(string relative){return !relative.StartsWith("versions/",StringComparison.Ordinal);}

  public string DisplayName {get{
   if(IsLegacy)return GameVersion+" / "+LegacyCompatibilityLabel+(Certified?"":" (\u4ec5\u68c0\u67e5\uff0c\u672a\u8ba4\u8bc1)");
   return GameVersion+(OptimizationCertified&&RenderCertified?"":Certified?" (\u90e8\u5206\u8ba4\u8bc1)":" (\u4ec5\u68c0\u67e5\uff0c\u672a\u8ba4\u8bc1)");
  }}
  public string StatusReason {get{
   if(IsLegacy){
    if(!Certified)return LegacyCompatibilityLabel+"\uff1a\u65e7\u7248\u5b89\u5168\u98ce\u9669\uff0c\u5c1a\u672a\u8ba4\u8bc1\uff0c\u4ec5\u53ef\u53ea\u8bfb\u68c0\u67e5\u3002";
    if(!OptimizationCertified)return LegacyCompatibilityLabel+"\uff1a\u4ec5\u5f00\u653e\u5df2\u8ba4\u8bc1\u6e32\u67d3\u5b50\u9879\uff0c\u57fa\u7840\u5305\u6682\u4e0d\u53ef\u7528\u3002";
    return LegacyCompatibilityLabel+"\uff1a\u4ec5\u652f\u6301\u5df2\u9a8c\u8bc1\u7684\u72ec\u7acb\u517c\u5bb9\u6a21\u5757\u53ca\u5b89\u88c5\u8def\u5f84\uff0c\u771f\u5b9e VR \u6027\u80fd\u5c1a\u672a\u5b8c\u6574\u9a8c\u6536\uff0c\u65e7\u7248\u672c\u7f3a\u5c11\u540e\u7eed\u5b98\u65b9\u5b89\u5168\u66f4\u65b0\u3002";
   }
   if(OptimizationCertified&&RenderCertified)return "\u5df2\u8ba4\u8bc1\u7248\u672c\uff0c\u4ecd\u4f1a\u6821\u9a8c\u5b9e\u9645\u6587\u4ef6\u7684 SHA-256\u3002";
   if(RenderCertified)return "\u6e32\u67d3\u6a21\u5757\u5df2\u8ba4\u8bc1\uff0c\u57fa\u7840\u4f18\u5316\u6a21\u5757\u6682\u4e0d\u53ef\u7528\u3002";
   if(OptimizationCertified)return "\u57fa\u7840\u4f18\u5316\u6a21\u5757\u5df2\u8ba4\u8bc1\uff0c\u6e32\u67d3\u6a21\u5757\u6682\u4e0d\u53ef\u7528\u3002";
   return "\u5c1a\u672a\u8ba4\u8bc1\uff0c\u4ec5\u53ef\u53ea\u8bfb\u68c0\u67e5\u3002";
  }}
  public bool AllowsVrs(string vrs){return vrs=="none"||(vrs=="fixed"&&FixedVrsCertified)||(vrs=="auto"&&DynamicVrsCertified);}
  public void RequireFeatures(bool optimization,bool performance,bool bc7,bool prebuild,bool render,string vrs,bool fg){
   if((performance&&!PerformanceCertified)||(bc7&&!Bc7Certified)||(optimization&&prebuild&&!PrebuildCertified))
    throw new InvalidOperationException(GameVersion+" does not support full Performance, BC7 or full cache prebuild. Use the version-specific basic compatibility package.");
   if(render&&(!AllowsVrs(vrs)||(fg&&!FgCertified)))
    throw new InvalidOperationException(GameVersion+" selected VRS/OFXR submodule is not certified.");
  }
  bool CheckRestoreRecord(string root,string relative){
   string path=Path.Combine(root,relative);
   if(!File.Exists(path))return false;
   Dictionary<string,object> record;
   try{record=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;}
   catch(Exception ex){throw new InvalidDataException("Cannot read restore transaction: "+relative,ex);}
   if(record==null)throw new InvalidDataException("Invalid restore transaction object: "+relative);
   object marker;
   // Only records created by the original 13 installer lack gameVersion.
   string recorded=record.TryGetValue("gameVersion",out marker)?marker as string:V13;
   if(recorded!=V13&&recorded!=V03)throw new InvalidDataException("Invalid gameVersion in restore transaction: "+relative);
   if(recorded!=GameVersion)throw new InvalidOperationException("Restore version conflict: "+relative+" belongs to VaM "+recorded+"; selected VaM "+GameVersion+". Select the recorded version before restoring.");
   return true;
  }
  public void RequireCertified(string root,bool checking,bool restoring,bool optimization,bool render,Action<string> log){
   if(restoring){
    bool hasOptimization=CheckRestoreRecord(root,@"VaMSuiteOptimization\state.json");
    bool hasRender=CheckRestoreRecord(root,@"tools\VaMSuiteRender\transaction.json");
    if(Certified&&(!hasOptimization||OptimizationCertified)&&(!hasRender||RenderCertified))return;
   }else if((optimization||render)&&(!optimization||OptimizationCertified)&&(!render||RenderCertified))return;
   if(checking&&!restoring){
    log("GAME_VERSION_CHECK "+GameVersion+": read-only fingerprints; no 1.22.0.13 scripts will run.");
    foreach(string relative in new[]{"VaM.exe","UnityPlayer.dll","VaM_Data/Managed/Assembly-CSharp.dll","Mono/EmbedRuntime/mono.dll","PerformancePatches/SkinMeshPartDLL.dll","VaM_Data/Managed/SteamVR.dll","VaM_Data/Managed/SteamVR_Actions.dll","VaM_Data/Plugins/openvr_api.dll"}){
     string path=Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar));
     log(relative+" SHA-256: "+(File.Exists(path)?Payload.HashFile(path):"(missing)"));
    }
    log("VERSION_NOT_CERTIFIED: a separate "+GameVersion+" candidate is staged, but the selected features have not yet passed release certification. SkinMeshPartDLL is not required by the 03 basic compatibility package.");
    log("No game, transaction, cache or component files were written.");
   }
   throw new InvalidOperationException("VaM "+GameVersion+" \u5df2\u6709\u72ec\u7acb\u9002\u914d\u5019\u9009\uff0c\u4f46\u6240\u9009\u529f\u80fd\u5c1a\u672a\u5b8c\u6210\u6b63\u5f0f\u8ba4\u8bc1\u3002\u672a\u4fee\u6539\u6e38\u620f\u6587\u4ef6\uff0c\u4e0d\u4f1a\u4f7f\u7528 1.22.0.13 \u7684\u5b89\u88c5\u811a\u672c\u3002");
  }
 }
 sealed class Job {
  public string Root,Profile,Vrs,GameVersion=VersionProfile.V13;public bool Optimize,Performance,Fg,Bc7,Replace,Restore,Check,Prebuild=true,Render=true,AddCompatibleRoute,NativeFg;
  public CoreRecovery Recovery;
  public bool PreserveCore,UiOnly,RenderPlanCheck,FixesOnly;
  public int FixesPending;
  public string UiHeadStatus="unknown";
  public bool UnknownMono {get{if(String.IsNullOrWhiteSpace(Root))return false;string file=Path.Combine(Root,@"Mono\EmbedRuntime\mono.dll");if(!File.Exists(file))return false;string h=Payload.HashFile(file);return !new[]{GameVersion==VersionProfile.V03?"3C4BDFDEE7F942D4F04F02F919E7E57D4D3A1BF966E317CD821742F35B775EDA":"D4B2D136E59822EE6EBCAA6ABDEB65D3ECB0D0A80E05EFA0F0790ED3E795FA24","4829439127752424C4EE6D42C3E379337E125A470DF51492AE2493455A336201"}.Any(x=>String.Equals(x,h,StringComparison.OrdinalIgnoreCase));}}
  static bool ActiveRecord(string path){if(!File.Exists(path))return false;var d=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;object status;return d==null||!d.TryGetValue("status",out status)||!String.Equals(status as string,"restored",StringComparison.Ordinal);}

  public bool UnknownPreserved03 {get{if(GameVersion!=VersionProfile.V03||String.IsNullOrWhiteSpace(Root))return false;string file=Path.Combine(Root,@"VaM_Data\Managed\Assembly-CSharp.dll");if(!File.Exists(file))return false;string h=Payload.HashFile(file);return !new[]{"6817470F0F82D668461FBA2E58CE2A954AB5AE68F0F9DA693330AB2CB50FE6BB","BFEC3721587603814F277BABCA2D49E2674A65A6940D44E58C711B318020D89D"}.Any(x=>String.Equals(x,h,StringComparison.OrdinalIgnoreCase));}}
  public bool UnknownPreserved13 {get{if(GameVersion!=VersionProfile.V13||String.IsNullOrWhiteSpace(Root))return false;string file=Path.Combine(Root,@"VaM_Data\Managed\Assembly-CSharp.dll");if(!File.Exists(file))return false;string h=Payload.HashFile(file);return !new[]{"B368D7A6BF3C2A51861741D26C13A0E92E687DB55C99C6285320717D7E4978DB","E48A6639A2D07A1BFCEDDF05164A66ADA9CEFAC837FEE0F1D65DF9CA4E2063BC","6F049438C4515CF0539D3044FFB04D5412D76AA9955D71BFAA17BD287E18F286","2440172DCD4FC5BF71B677FC464CC26D7EA0E8D5289209C37217F7870DF6875C"}.Any(x=>String.Equals(x,h,StringComparison.OrdinalIgnoreCase));}}
  static bool HasPreserve13Record(string root){string path=Path.Combine(root,@"VaMSuiteOptimization\state.json");if(!File.Exists(path))return false;var d=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;object mode;return d!=null&&d.TryGetValue("mode",out mode)&&String.Equals(mode as string,"preserve13",StringComparison.Ordinal);}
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
   psi.WorkingDirectory=Path.GetDirectoryName(script);var errors=new Queue<string>();var recent=new Queue<string>();var causes=new Queue<string>();var sync=new object();Action<Queue<string>,string> capture=(q,line)=>{if(line==null)return;lock(sync){if(q.Count>=12)q.Dequeue();q.Enqueue(line);if(line.StartsWith("INSTALLER_ERROR ",StringComparison.Ordinal)||line.StartsWith("FAILURE_ROLLBACK_ERROR ",StringComparison.Ordinal)){if(causes.Count>=4)causes.Dequeue();causes.Enqueue(line);}log(line);}};using(var p=new Process()){p.StartInfo=psi;p.OutputDataReceived+=(s,e)=>capture(recent,e.Data);p.ErrorDataReceived+=(s,e)=>capture(errors,e.Data);
    p.Start();p.StandardInput.Close();p.BeginOutputReadLine();p.BeginErrorReadLine();while(!p.WaitForExit(15000)){lock(sync){log("HEARTBEAT: "+Path.GetFileName(script)+" still running; transaction in progress.");}}p.WaitForExit();if(p.ExitCode!=0){string detail=String.Join(Environment.NewLine,(errors.Count>0?errors:recent).ToArray());if(detail.Length>1400)detail=detail.Substring(0,1400)+"...";if(causes.Count>0){string cause=String.Join(Environment.NewLine,causes.ToArray());if(cause.Length>1400)cause=cause.Substring(0,1400)+"...";detail=cause+Environment.NewLine+Environment.NewLine+detail;}throw new InvalidOperationException(Path.GetFileName(script)+" failed with exit code "+p.ExitCode+Environment.NewLine+Environment.NewLine+detail+Environment.NewLine+"See Run Log for full output.");}}
  }
  public void Execute(Action<string> log){
   var version=VersionProfile.For(GameVersion);
   Root=Path.GetFullPath(Root);if(!File.Exists(Path.Combine(Root,"VaM.exe")) || !Directory.Exists(Path.Combine(Root,"VaM_Data")))throw new InvalidOperationException("Please select the folder containing VaM.exe and VaM_Data.");
   string uiJournal=Path.Combine(Root,@"VaMSuiteUIOnly\state.json");
   bool uiRoute=UiOnly||Restore&&File.Exists(uiJournal);
   if(!Restore&&!UiOnly&&!FixesOnly&&ActiveRecord(uiJournal))throw new InvalidOperationException("UI-only package already installed. Restore it before selecting full optimization.");
   if(UiOnly&&!Restore){
    if(!Optimize||Recovery!=null||PreserveCore)throw new InvalidOperationException("UI-only compatibility requires its separate optimization selection.");
    if(ActiveRecord(Path.Combine(Root,@"VaMSuiteOptimization\state.json")))throw new InvalidOperationException("Existing optimization transaction; restore it before UI-only install.");
    Performance=false;Prebuild=false;Bc7=false;Render=false;Fg=false;NativeFg=false;AddCompatibleRoute=false;
   }
   version.RequireCertified(Root,Check,Restore,Optimize||Performance||FixesOnly,Render,log);
   if(PreserveCore&&!Restore){if(!Optimize||Recovery!=null)throw new InvalidOperationException("Preserved-core mode requires the optimization package.");Performance=false;Prebuild=false;if(UnknownPreserved03||GameVersion==VersionProfile.V13){Render=false;Fg=false;NativeFg=false;Bc7=false;AddCompatibleRoute=false;log("PRESERVE_CORE: independent memory modules only.");}}
   if(!Restore)version.RequireFeatures(Optimize,Performance,Bc7,Prebuild,Render,Vrs,Fg);
   if(Render&&OpenVR&&Fg)throw new InvalidOperationException("OFXR requires OpenXR");
   if(!Restore&&NativeFg&&(!Render||!OpenVR||GameVersion!=VersionProfile.V13||Vrs!="auto"||Fg))throw new InvalidOperationException("Native68 requires 1.22.0.13 SteamVR/OpenVR and auto VRS");
   if(Render&&!Check&&!Restore){bool existing=RenderRoutePolicy.HasRecord(Root);if(existing&&!AddCompatibleRoute)throw new InvalidOperationException("Existing Suite Render transaction; confirm compatible route append.");if(AddCompatibleRoute&&(!existing||Optimize||Performance||Bc7||Prebuild))throw new InvalidOperationException("RENDER_APPEND_CONFLICT: Existing render transaction or render-only append authorization missing.");}
   string baseDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VaM-Optimization-Suite","Installer",Program.Version);
   if(version.CacheSubdirectory.Length!=0)baseDir=Path.Combine(baseDir,version.CacheSubdirectory);
   string optCache=Path.Combine(baseDir,"optimization-cache"),renderCache=Path.Combine(baseDir,"render-cache"),work=Path.Combine(baseDir,"work-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(work);
   using(var payload=new Payload()){
    log("SUITE_STAGE verify");log("Verifying embedded payload SHA-256...");payload.Verify();
    payload.Extract(work,version.PayloadPath("scripts"),VersionProfile.IsDirectPayload,log);
    if(uiRoute)payload.Extract(Path.Combine(work,"ui-only"),"scripts/optimization/ui-only/",x=>true,log);
    if(Restore||FixesOnly||Optimize)payload.Extract(Path.Combine(work,"common-fixes"),"scripts/optimization/compat-fixes/",x=>true,log);
    if(version.OptimizationCertified&&(Optimize||Restore))payload.Extract(optCache,version.PayloadPath("optimization-cache"),x=>VersionProfile.IsDirectPayload(x)&&(!Restore||x.StartsWith("VaM_Load_Acceleration_")||x.StartsWith("VaM.Performance-")),log);
    if(!Restore&&Render)payload.Extract(renderCache,version.PayloadPath("render-cache"),x=>VersionProfile.IsDirectPayload(x)&&((Vrs=="auto"&&(x.StartsWith("EyeVRS-")||x.StartsWith("openvr_api-")))||(Vrs=="fixed"&&x.StartsWith("VRPerfKit-"))||(Fg&&x=="OFXR-VRS-V068.zip")),log);
   }
   string opt=Path.Combine(work,"optimization","Install-Optimization.ps1"),render=Path.Combine(work,"render","Install-Render.ps1");
   string fixes=Path.Combine(work,"common-fixes","Install-CommonFixes.ps1");
   var fixVersion=GameVersion==VersionProfile.V03?"03":"13";
   Action<string> fixAction=action=>RunPS(fixes,new[]{"-Action",action,"-Version",fixVersion,"-GameRoot",Root},line=>{
    if(line.StartsWith("COMMON_FIX_PENDING=",StringComparison.Ordinal)){var value=line.Substring("COMMON_FIX_PENDING=".Length).Split(';')[0];int pending;if(Int32.TryParse(value,out pending))FixesPending=pending;}
    log(line);
   });
   if(Restore&&File.Exists(Path.Combine(Root,@"VaMSuiteCompatibilityFixes\state.json"))){log("SUITE_STAGE restore-optimization");fixAction("Restore");}
   if(FixesOnly&&!Restore){log("SUITE_STAGE optimization");fixAction(Check?"Check":"Install");log("SUITE_STAGE finalize");return;}
   if(uiRoute){
    log("SUITE_STAGE optimization");
    string ui=Path.Combine(work,"ui-only","Install-UiOnly.ps1");
    RunPS(ui,new[]{"-Action",Restore?"Restore":Check?"Check":"Install","-Version",GameVersion==VersionProfile.V03?"03":"13","-GameRoot",Root,"-PackageDir",optCache},line=>{if(line.IndexOf("headAllowed=True",StringComparison.OrdinalIgnoreCase)>=0)UiHeadStatus="true";if(line.IndexOf("headAllowed=False",StringComparison.OrdinalIgnoreCase)>=0)UiHeadStatus="false";log(line);});
    if(!Restore){if(!Check)fixAction("Install");log("SUITE_STAGE finalize");log(Check?"UI-only check complete; no game started.":"UI-only install complete: core and Mono preserved, no new rendering route installed.");return;}
   }
   string optProf=OpenVR?"PSP-SteamVR":Profile;
   bool preserve13=GameVersion==VersionProfile.V13&&(PreserveCore||Restore&&HasPreserve13Record(Root));
   if(preserve13)opt=Path.Combine(work,"optimization","preserve13","Install-Preserve13.ps1");
   if(Restore){
    string txn=Path.Combine(Root,"tools","VaMSuiteRender","transaction.json");
    if(File.Exists(txn)){log("SUITE_STAGE restore-render");RunPS(Path.Combine(work,"render","Restore-Render.ps1"),new[]{"-VaMRoot",Root},log);}
    string state=Path.Combine(Root,"VaMSuiteOptimization","state.json");
    if(File.Exists(state)){log("SUITE_STAGE restore-optimization");RunPS(opt,preserve13?new[]{"-Action","Restore","-GameRoot",Root,"-PackageDir",optCache}:new[]{"-Action","Restore","-GameRoot",Root,"-Profile",optProf,"-PackageDir",optCache},log);}
    CoreRecovery.Restore(Root,GameVersion,log);
    log("SUITE_STAGE finalize");log("Restore complete for the recorded suite transactions. Unrelated files retained.");return;
   }
   var b=new List<string>{"-VaMRoot",Root,"-CacheRoot",renderCache,"-OnlyProfile",Profile,"-RequireExplicitReplace"};
   if(Check&&!RenderPlanCheck)b.Add("-Check");if(RenderPlanCheck)b.Add("-PlanOnly");if(AddCompatibleRoute&&(!Check||RenderPlanCheck)&&!Restore)b.Add("-AddCompatibleRoute");if(Vrs=="none")b.Add("-NoVRS");if(Vrs=="fixed")b.Add("-FixedOnly");if(!Fg)b.Add("-NoFG");if(NativeFg)b.Add("-NativeFG");if(Replace&&(!Check||RenderPlanCheck))b.Add("-ReplaceExisting");
   // A confirmed recovery has its own journal even if a later render preflight fails.
   if(Recovery!=null)Recovery.Apply(log);
   // Before installing optimization, surface render collisions that need consent.
   if(Render&&!Check&&(!Replace||AddCompatibleRoute||NativeFg)){log("SUITE_STAGE preflight");var plan=new List<string>(b);plan.Add("-PlanOnly");RunPS(render,plan,log);}
   if(!Check){log("SUITE_STAGE prerequisites");RunPS(Path.Combine(work,"Ensure-Prerequisites.ps1"),new[]{"-CacheRoot",renderCache},log);}
   if(Optimize){
    log("SUITE_STAGE optimization");var a=new List<string>{"-Action",Check?"Check":"Install","-GameRoot",Root,"-Profile",optProf,"-PackageDir",optCache};
    if(!version.PerformanceCertified||!Performance)a.Add("-SkipPerformance");
    if(!version.PrebuildCertified||(!Prebuild&&!Check))a.Add("-SkipPrebuild");
    if(version.Bc7Certified&&Bc7&&!Check)a.Add("-BC7");
    if(PreserveCore)a.Add("-PreserveCore");
    if(preserve13)RunPS(opt,new[]{"-Action",Check?"Check":"Install","-GameRoot",Root,"-PackageDir",optCache},log);else RunPS(opt,a,log);
   }
   if(Optimize&&!Check)fixAction("Install");
   if(Render){log("SUITE_STAGE render");RunPS(render,b,log);}log("SUITE_STAGE finalize");
   log(Check?"Static check finished. No game started.":Render?"Installation finished. Use the new selected runtime launcher in the game root. No game launched.":"Basic compatibility installation finished. No render launcher installed. No game launched.");
  }
 }
}
