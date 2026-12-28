using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace VaMSuiteInstaller {
 sealed class UpdateRelease {
  public string Tag,FileName,ExeUrl,HashUrl;
  public long Size;
 }
 static class InstallerUpdater {
  const string Repo="nekokoshark/VaM-Optimization-Suite";
  const string Api="https://api.github.com/repos/"+Repo+"/releases/latest";
  const long MaxInstaller=512L*1024*1024;
  static Version StableVersion(string s) {
   if(s==null||!Regex.IsMatch(s,@"^v?\d+\.\d+(?:\.\d+){0,2}$"))return null;
   Version v;if(!Version.TryParse(s.TrimStart('v'),out v))return null;
   return new Version(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
  }
  static string StringValue(Dictionary<string,object> d,string n) {object o;return d.TryGetValue(n,out o)?o as string:null;}
  static bool ExplicitFalse(Dictionary<string,object> d,string n) {object o;return d.TryGetValue(n,out o)&&o is bool&&!(bool)o;}
  internal static UpdateRelease ParseRelease(string json,string current) {
   var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
   if(d==null||!ExplicitFalse(d,"draft")||!ExplicitFalse(d,"prerelease"))return null;
   string tag=StringValue(d,"tag_name");
   Version v=StableVersion(tag),old=StableVersion(current);
   if(v==null||old==null||v<=old||!tag.StartsWith("v",StringComparison.Ordinal))return null;
   string exe="VaM-Optimization-Suite-Installer-"+tag+".exe";
   string prefix="https://github.com/"+Repo+"/releases/download/"+tag+"/";
   object assets;if(!d.TryGetValue("assets",out assets))return null;
   var rows=assets as System.Collections.IEnumerable;if(rows==null)return null;
   Dictionary<string,object> er=null,hr=null;
   foreach(var row in rows) {
    var a=row as Dictionary<string,object>;if(a==null)continue;
    string name=StringValue(a,"name"),url=StringValue(a,"browser_download_url");
    if(name==exe&&url==prefix+exe){if(er!=null)return null;er=a;}
    if(name=="SHA256-Installer.txt"&&url==prefix+"SHA256-Installer.txt"){if(hr!=null)return null;hr=a;}
   }
   if(er==null||hr==null)return null;
   long size,hashSize;
   object x,y;if(!er.TryGetValue("size",out x)||!hr.TryGetValue("size",out y)||
    !long.TryParse(Convert.ToString(x),out size)||!long.TryParse(Convert.ToString(y),out hashSize)||
    size<=0||size>MaxInstaller||hashSize<=0||hashSize>16384)return null;
   return new UpdateRelease{Tag=tag,FileName=exe,ExeUrl=prefix+exe,HashUrl=prefix+"SHA256-Installer.txt",Size=size};
  }
  static bool Allowed(Uri u) {
   return u.Scheme==Uri.UriSchemeHttps&&u.IsDefaultPort&&String.IsNullOrEmpty(u.UserInfo)&&
    new[]{"api.github.com","github.com","release-assets.githubusercontent.com","objects.githubusercontent.com","github-releases.githubusercontent.com"}.Contains(u.Host,StringComparer.OrdinalIgnoreCase);
  }
  static HttpWebResponse Open(string url) {
   ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   Uri uri=new Uri(url);
   for(int i=0;i<6;i++){
    if(!Allowed(uri))throw new IOException("GitHub 更新地址不受信任。");
    var req=(HttpWebRequest)WebRequest.Create(uri);req.UserAgent="VaM-Optimization-Suite/"+Program.Version;req.Accept="application/vnd.github+json, application/octet-stream;q=0.9, */*;q=0.8";
    req.AllowAutoRedirect=false;req.Timeout=15000;req.ReadWriteTimeout=30000;
    var resp=(HttpWebResponse)req.GetResponse();
    int status=(int)resp.StatusCode;if(status>=300&&status<400){
     string next=resp.Headers["Location"];resp.Dispose();if(String.IsNullOrEmpty(next))throw new IOException("GitHub redirect missing.");uri=new Uri(uri,next);continue;
    }
    if(status!=200){resp.Dispose();throw new IOException("GitHub HTTP "+status);}
    return resp;
   }
   throw new IOException("GitHub 更新地址重定向过多。");
  }
  static void CopyBounded(Stream from,Stream to,long max,Action<long> progress) {
   byte[] buf=new byte[65536];long total=0;int n;
   var clock=Stopwatch.StartNew();long next=0;
   while((n=from.Read(buf,0,buf.Length))>0) {
    total+=n;if(total>max)throw new IOException("更新文件长度超出发布记录。");to.Write(buf,0,n);
    if(progress!=null&&clock.ElapsedMilliseconds>=next){progress(total);next=clock.ElapsedMilliseconds+250;}
   }
   if(progress!=null)progress(total);
  }
  static string TextAt(string url,long max){
   using(var resp=Open(url))using(var stream=resp.GetResponseStream())using(var mem=new MemoryStream()){
    CopyBounded(stream,mem,max,null);return new UTF8Encoding(false,true).GetString(mem.ToArray()).TrimStart('\ufeff');
   }
  }
  internal static string ParseChecksum(string text,string name){
   string found=null;
   foreach(string line in text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)) {
    var m=Regex.Match(line.Trim(),@"^([0-9a-fA-F]{64})[ \t]+\*?([^\r\n]+)$");
    if(!m.Success||m.Groups[2].Value!=name)continue;
    if(found!=null)throw new InvalidDataException("更新校验文件包含重复条目。");
    found=m.Groups[1].Value.ToLowerInvariant();
   }
   if(found==null)throw new InvalidDataException("缺少对应安装器的 SHA-256。");
   return found;
  }
  internal static UpdateRelease Check(){return ParseRelease(TextAt(Api,2*1024*1024),Program.Version);}
  internal static void StageAndHandoff(UpdateRelease release,Action<long> progress) {
   string target=Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
   string id=Guid.NewGuid().ToString("N"),stage=target+".update-"+id+".new.exe";
   string helper=Path.Combine(Path.GetTempPath(),"VaMSuiteUpdate-"+id+".exe");
   bool handed=false;
   try {
    string hash=ParseChecksum(TextAt(release.HashUrl,16384),release.FileName);
    string previous=Payload.HashFile(target);
    using(var resp=Open(release.ExeUrl))using(var stream=resp.GetResponseStream())
    using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
     if(resp.ContentLength>=0&&resp.ContentLength!=release.Size)throw new InvalidDataException("更新文件长度不符。");
     CopyBounded(stream,output,release.Size,progress);
    }
    if(new FileInfo(stage).Length!=release.Size||Payload.HashFile(stage)!=hash)throw new InvalidDataException("安装器 SHA-256 或长度校验失败，已保留原版本。");
    // The download is trusted only after user consent and matching the release hash.
    // Run its existing non-interactive payload check before touching the old executable.
    string report=stage+".selftest.txt";
    try{
     var test=new ProcessStartInfo(stage,"--self-test "+Job.Quote(report)){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(target)};
     using(var child=Process.Start(test)){
      if(child==null)throw new IOException("新版安装器无法启动校验。");
      if(!child.WaitForExit(90000)){try{child.Kill();child.WaitForExit(5000);}catch{}throw new IOException("新版安装器自检超时。");}
      if(child.ExitCode!=0||!File.Exists(report)||!File.ReadAllText(report).StartsWith("PAYLOAD_SELF_TEST_PASS ",StringComparison.Ordinal))
       throw new InvalidDataException("新版安装器内嵌文件自检失败，未覆盖旧版本。");
     }
    }finally{try{if(File.Exists(report))File.Delete(report);}catch{}}
    if(Payload.HashFile(stage)!=hash)throw new InvalidDataException("新版安装器自检后文件发生变化。");
    using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("VaMSuite.UpdateWorker.exe")){
     if(src==null)throw new InvalidDataException("更新辅助程序缺失。");
     using(var dst=new FileStream(helper,FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(dst);
    }
    var args=new[]{"--apply",Process.GetCurrentProcess().Id.ToString(),target,stage,previous,hash,id};
    var psi=new ProcessStartInfo(helper,String.Join(" ",args.Select(Job.Quote))){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(target)};
    using(var child=Process.Start(psi)){if(child==null)throw new IOException("无法启动更新辅助程序。");}
    handed=true;
   } finally {
    if(!handed){try{if(File.Exists(stage))File.Delete(stage);}catch{}try{if(File.Exists(helper))File.Delete(helper);}catch{}}
   }
  }
 }
}
