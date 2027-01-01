using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace VaMSuiteInstaller {
 // Only admit byte-exact known original files from the user's own local installation/backups.
 sealed class CoreRecovery {
  public sealed class Entry { public string Relative {get;set;} public string Before {get;set;} public string Original {get;set;} public string Source {get;set;} }
  public sealed class Receipt { public string Version {get;set;} public string Root {get;set;} public Entry[] Entries {get;set;} }
  public readonly Receipt Record;
  static readonly string[] Rel={@"VaM_Data\Managed\Assembly-CSharp.dll",@"Mono\EmbedRuntime\mono.dll"};
  static readonly string[] Base03={"6817470f0f82d668461fba2e58ce2a954ab5ae68f0f9da693330ab2cb50fe6bb","3c4bdfdee7f942d4f04f02f919e7e57d4d3a1bf966e317cd821742f35b775eda"};
  static readonly string[] Base13={"b368d7a6bf3c2a51861741d26c13a0e92e687db55c99c6285320717d7e4978db","d4b2d136e59822ee6ebcaa6abdeb65d3ecb0d0a80e05efa0f0790ed3e795fa24"};
  const string TargetMono="4829439127752424c4ee6d42c3e379337e125a470df51492ae2493455a336201";
  static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
  static string Hash(string p){return File.Exists(p)?Payload.HashFile(p):null;}
  static string Dir(string root){return Path.Combine(root,"VaMSuiteCoreRecovery");}
  static string Journal(string root){return Path.Combine(Dir(root),"state.json");}
  static string Backup(string root,Entry e){return Path.Combine(Dir(root),Path.GetFileName(e.Relative)+".before");}
  static void NoLinks(string path){
   for(string p=Path.GetFullPath(path);!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){
    if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Core recovery does not write through reparse points: "+p);
   }
  }
  static void GameClosed(){foreach(string name in new[]{"VaM","VaMSteamVR"})if(Process.GetProcessesByName(name).Length!=0)throw new InvalidOperationException("Please exit VaM before core recovery.");}
  static bool Legacy(string v){return v==VersionProfile.V03;}
  static string[] Originals(string v){return Legacy(v)?Base03:Base13;}
  static bool Known(string v,int i,string hash){
   if(Eq(hash,Originals(v)[i]))return true;
   if(i==1)return Eq(hash,TargetMono);
   return Legacy(v)?Eq(hash,"bfec3721587603814f277babca2d49e2674a65a6940d44e58c711b318020d89d"):
    new[]{"e48a6639a2d07a1bfceddf05164a66ada9cefac837fee0f1d65df9ca4e2063bc","6f049438c4515cf0539d3044ffb04d5412d76aa9955d71bfaa17bd287e18f286","2440172dcd4fc5bf71b677fc464cc26d7ea0e8d5289209c37217f7870df6875c"}.Any(x=>Eq(hash,x));
  }
  static void VerifyVersion(string root,string version){
   bool legacy=Legacy(version);
   if(!Eq(Hash(Path.Combine(root,"UnityPlayer.dll")),legacy?"29A6B8BC7F71DA08556D4F8A35D257F90D09D0D83B9F28B7DF5BEF3B5EFB534B":"0D13B2B805782B22F22B92503FFEB8B7B819302F20B7BB590EA636B670FFA268")
    ||!Eq(Hash(Path.Combine(root,"VaM.exe")),legacy?"9F5959A81214322C8246D4915308BCEB06AD23F9675B20B9E88B39E028A93BFD":"80929E823D8DB6D09406FE0674730FF86D272B0FDE5AB1BF5C90ED1BD4A31727"))
    throw new InvalidOperationException("Core recovery: VaM.exe/UnityPlayer.dll fingerprints do not match selected version.");
  }
  static void NoActiveSuite(string root){
   string p=Path.Combine(root,@"VaMSuiteOptimization\state.json");
   if(File.Exists(p)){
    var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(p));
    if(!d.ContainsKey("status")||!Eq(d["status"] as string,"restored"))throw new InvalidOperationException("Core recovery: existing optimization transaction; restore first.");
   }
  }
  CoreRecovery(Receipt record){Record=record;}
  public static CoreRecovery Inspect(string root,string version){
   root=Path.GetFullPath(root);
   var rows=new List<Entry>();
   for(int i=0;i<Rel.Length;i++){
    string target=Path.Combine(root,Rel[i]),before=Hash(target);
    if(!Known(version,i,before)){
     if(before==null)throw new InvalidOperationException("Core recovery: missing file "+Rel[i]);
     rows.Add(new Entry{Relative=Rel[i],Before=before,Original=Originals(version)[i]});
    }
   }
   if(rows.Count==0)return null;
   VerifyVersion(root,version);NoActiveSuite(root);NoLinks(root);NoLinks(Dir(root));
   if(File.Exists(Journal(root)))throw new InvalidOperationException("Core recovery: a prior recovery exists; restore it first.");
   return new CoreRecovery(new Receipt{Version=version,Root=root,Entries=rows.ToArray()});
  }
  public bool Complete {get{return Record.Entries.All(e=>!String.IsNullOrEmpty(e.Source));}}
  public void Locate(string sourceRoot){
   if(String.IsNullOrEmpty(sourceRoot)||!Directory.Exists(sourceRoot))return;
   foreach(var e in Record.Entries.Where(x=>x.Source==null)){
    string p=Path.Combine(sourceRoot,e.Relative);
    try{NoLinks(p);if(Eq(Hash(p),e.Original))e.Source=p;}catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }
  public void LocateFile(string file){
   try{NoLinks(file);string hash=Hash(file);foreach(var e in Record.Entries.Where(x=>x.Source==null))if(Eq(hash,e.Original))e.Source=file;}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  public void AutoLocate(){
   Locate(Record.Root);
   foreach(var e in Record.Entries){
    string target=Path.Combine(Record.Root,e.Relative);
    try{foreach(string f in Directory.GetFiles(Path.GetDirectoryName(target),Path.GetFileNameWithoutExtension(target)+"*"))LocateFile(f);}catch(IOException){}catch(UnauthorizedAccessException){}
   }
   foreach(string area in new[]{"VaMAcceleration","VaMPerformance","VaMSuiteOptimization"}){
    string p=Path.Combine(Record.Root,area);
    if(!Directory.Exists(p))continue;
    Walk(p,0);
   }
   var parent=Directory.GetParent(Record.Root);
   if(parent!=null)try{foreach(string p in Directory.GetDirectories(parent.FullName)){if(Complete)break;Locate(p);}}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  void Walk(string folder,int depth){
   if(Complete||depth>8)return;
   try{
    NoLinks(folder);
    foreach(string f in Directory.GetFiles(folder)){
     string n=Path.GetFileName(f);
     if(n.IndexOf("Assembly-CSharp",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("mono",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("core03.original",StringComparison.OrdinalIgnoreCase)>=0)LocateFile(f);
    }
    foreach(string p in Directory.GetDirectories(folder)){if(Complete)break;Walk(p,depth+1);}
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  static void ReplaceVerified(string source,string target,string hash){
   NoLinks(source);NoLinks(target);
   string stage=target+"."+Guid.NewGuid().ToString("N")+".stage";
   try{File.Copy(source,stage);if(!Eq(Hash(stage),hash))throw new IOException("Core recovery source hash changed.");File.Replace(stage,target,null);if(!Eq(Hash(target),hash))throw new IOException("Core recovery destination hash mismatch.");}
   finally{if(File.Exists(stage))File.Delete(stage);}
  }
  public void Apply(Action<string> log){
   if(!Complete)throw new InvalidOperationException("Core recovery: matching original files not found.");
   string root=Record.Root;GameClosed();VerifyVersion(root,Record.Version);NoActiveSuite(root);NoLinks(Dir(root));
   if(File.Exists(Journal(root)))throw new IOException("Core recovery already exists.");
   foreach(var e in Record.Entries){
    string p=Path.Combine(root,e.Relative);NoLinks(p);NoLinks(e.Source);
    if(!Eq(Hash(p),e.Before)||!Eq(Hash(e.Source),e.Original))throw new IOException("Core recovery files changed after confirmation.");
   }
   string pending=Dir(root)+"-pending-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(pending);
   foreach(var e in Record.Entries){string b=Path.Combine(pending,Path.GetFileName(e.Relative)+".before");File.Copy(Path.Combine(root,e.Relative),b,false);if(!Eq(Hash(b),e.Before))throw new IOException("Core recovery backup verification failed.");}
   File.WriteAllText(Path.Combine(pending,"state.json"),new JavaScriptSerializer().Serialize(Record));Directory.Move(pending,Dir(root));
   try{foreach(var e in Record.Entries){ReplaceVerified(e.Source,Path.Combine(root,e.Relative),e.Original);log("CORE_RECOVERY_REPLACED "+e.Relative);}}
   catch{Restore(root,Record.Version,log);throw;}
  }
  public static void Restore(string root,string version,Action<string> log){
   string journal=Journal(root);if(!File.Exists(journal))return;
   GameClosed();VerifyVersion(root,version);NoLinks(journal);
   var r=new JavaScriptSerializer().Deserialize<Receipt>(File.ReadAllText(journal));
   if(r==null||!Eq(r.Root,Path.GetFullPath(root))||!Eq(r.Version,version)||r.Entries==null||r.Entries.Length<1||r.Entries.Length>2||r.Entries.Select(x=>x.Relative).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=r.Entries.Length)throw new IOException("Invalid core recovery record.");
   foreach(var e in r.Entries){
    int i=Array.IndexOf(Rel,e.Relative);if(i<0||!Eq(e.Original,Originals(version)[i]))throw new IOException("Invalid core recovery entry.");
    string t=Path.Combine(root,e.Relative),b=Backup(root,e);NoLinks(t);NoLinks(b);
    if(!Eq(Hash(b),e.Before)||!(Eq(Hash(t),e.Original)||Eq(Hash(t),e.Before)))throw new IOException("Core recovery restore conflict: "+e.Relative);
   }
   foreach(var e in r.Entries){string t=Path.Combine(root,e.Relative);if(!Eq(Hash(t),e.Before))ReplaceVerified(Backup(root,e),t,e.Before);log("CORE_RECOVERY_RESTORED "+e.Relative);}
   // Keep the complete backup and journal together for manual inspection without blocking later runs.
   string archived=Dir(root)+"-restored-"+Guid.NewGuid().ToString("N");Directory.Move(Dir(root),archived);
  }
 }
}
