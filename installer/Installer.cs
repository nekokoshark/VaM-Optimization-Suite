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
  public const string Version = "0.2.0-preview";
  [STAThread] static int Main(string[] args) {
   if(args.Length==2 && args[0]=="--self-test") {
    try { using(var p=new Payload()){p.Verify();File.WriteAllText(args[1],"PAYLOAD_SELF_TEST_PASS "+p.Count+" entries, all embedded hashes verified",Encoding.UTF8);} return 0; }
    catch(Exception e){File.WriteAllText(args[1],e.ToString());return 1;}
   }
   if(args.Length==3 && args[0]=="--check-only") {
    var lines=new List<string>(); try {
     var job=new Job {Root=args[1],Profile="VDXR",Vrs="auto",Fg=true,Optimize=false,Check=true};
     job.Execute(x=>lines.Add(x));File.WriteAllLines(args[2],lines.ToArray(),Encoding.UTF8);return 0;
    } catch(Exception ex){lines.Add(ex.ToString());File.WriteAllLines(args[2],lines.ToArray(),Encoding.UTF8);return 1;}
   }
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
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
  public string Root,Profile,Vrs;public bool Optimize,Performance,Fg,Bc7,Replace,Restore,Check;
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
   psi.WorkingDirectory=Path.GetDirectoryName(script);using(var p=new Process()){p.StartInfo=psi;p.OutputDataReceived+=(s,e)=>{if(e.Data!=null)log(e.Data);};p.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)log(e.Data);};
    p.Start();p.StandardInput.Close();p.BeginOutputReadLine();p.BeginErrorReadLine();p.WaitForExit();p.WaitForExit();if(p.ExitCode!=0)throw new InvalidOperationException(Path.GetFileName(script)+" failed with exit code "+p.ExitCode);}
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
    if(Optimize&&!Restore)payload.Extract(optCache,"optimization-cache/",x=>true,log);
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
   if(!Check)RunPS(Path.Combine(work,"Ensure-Prerequisites.ps1"),new[]{"-CacheRoot",renderCache},log);
   if(Optimize){
    var a=new List<string>{"-Action",Check?"Check":"Install","-GameRoot",Root,"-Profile",optProf,"-PackageDir",optCache};
    if(Bc7&&!Check)a.Add("-BC7");if(!Performance)a.Add("-SkipPerformance");RunPS(opt,a,log);
   }
   var b=new List<string>{"-VaMRoot",Root,"-CacheRoot",renderCache,"-OnlyProfile",Profile};
   if(Check)b.Add("-Check");if(Vrs=="none")b.Add("-NoVRS");if(Vrs=="fixed")b.Add("-FixedOnly");if(!Fg)b.Add("-NoFG");if(Replace&&!Check)b.Add("-ReplaceExisting");
   RunPS(render,b,log);
   log(Check?"Static check finished. No game started.":"Installation finished. Use the new selected runtime launcher in the game root. No game launched.");
  }
 }
 sealed class InstallerForm : Form {
  TextBox root,log;ComboBox profile,vrs;CheckBox opt,perf,fg,bc7,replace;Button browse,install,check,restore;Label status;
  bool busy=false;
  public InstallerForm(){
   Text="VaM Optimization Suite — 1.22.0.13";Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(710,540);Size=new Size(820,690);AutoScaleMode=AutoScaleMode.Dpi;
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(16),AutoSize=false};Controls.Add(layout);
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,60));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,58));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,60));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,137));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,64));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,24));
   var title=new Label{Text="VaM 1.22.0.13 \u4f18\u5316\u4e0e\u6e32\u67d3\u5b89\u88c5\u5668",Font=new Font("Segoe UI",19,FontStyle.Bold),AutoSize=true};layout.Controls.Add(title,0,0);
   var pathRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};
   pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
   pathRow.Controls.Add(new Label{Text="\u6e38\u620f\u6839\u76ee\u5f55",Anchor=AnchorStyles.Left,AutoSize=true},0,0);root=new TextBox{Dock=DockStyle.Fill};pathRow.Controls.Add(root,1,0);browse=new Button{Text="\u6d4f\u89c8...",Dock=DockStyle.Top};pathRow.Controls.Add(browse,2,0);browse.Click+=(s,e)=>{using(var d=new FolderBrowserDialog()){d.Description="Select folder containing VaM.exe and VaM_Data";if(Directory.Exists(root.Text))d.SelectedPath=root.Text;if(d.ShowDialog()==DialogResult.OK)root.Text=d.SelectedPath;}};layout.Controls.Add(pathRow,0,1);
   var runtimeRow=new TableLayoutPanel{ColumnCount=2,Dock=DockStyle.Fill};
   runtimeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));runtimeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));runtimeRow.Controls.Add(new Label{Text="\u8fd0\u884c\u73af\u5883",AutoSize=true,Anchor=AnchorStyles.Left},0,0);
   profile=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};profile.Items.AddRange(new object[]{"VDXR / OpenXR","PSP SteamVR / OpenXR","PICO XR / OpenXR","SteamVR / native OpenVR (\u65e0 OFXR)"});profile.SelectedIndex=0;runtimeRow.Controls.Add(profile,1,0);layout.Controls.Add(runtimeRow,0,2);
   var opts=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
   opt=new CheckBox{Text="\u57fa\u7840\u4f18\u5316\u6574\u5408 (Load + Memory + Quest3TriggerUI)",Checked=true,AutoSize=true};opts.Controls.Add(opt);perf=new CheckBox{Text="VaM.Performance (依赖基础优化)",Checked=true,AutoSize=true};opts.Controls.Add(perf);
   var vrRow=new FlowLayoutPanel{FlowDirection=FlowDirection.LeftToRight,AutoSize=true,WrapContents=false};vrRow.Controls.Add(new Label{Text="VRS:",AutoSize=true,Margin=new Padding(0,7,12,0)});vrs=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=310};vrs.Items.AddRange(new object[]{"\u4e0d\u5b89\u88c5 VRS","\u81ea\u52a8\u773c\u8ffd / \u56fa\u5b9a VRS \u56de\u9000","\u4ec5\u56fa\u5b9a VRS"});vrs.SelectedIndex=1;vrRow.Controls.Add(vrs);opts.Controls.Add(vrRow);
   fg=new CheckBox{Text="OFXR 2x \u8865\u5e27 (OpenXR)",Checked=true,AutoSize=true};opts.Controls.Add(fg);
   bc7=new CheckBox{Text="\u53ef\u9009 BC7 \u9884\u5efa\u7f13\u5b58 / \u5168\u5e93\u8f6c\u6362\uff08\u8017\u65f6\uff09",Checked=false,AutoSize=true};opts.Controls.Add(bc7);layout.Controls.Add(opts,0,3);
   var info=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false};
   replace=new CheckBox{Text="\u5141\u8bb8\u5907\u4efd\u5e76\u66ff\u6362\u51b2\u7a81\u7684 VRS / OpenComposite \u6587\u4ef6",AutoSize=true};info.Controls.Add(replace);
   info.Controls.Add(new Label{Text="\u5df2\u5185\u7f6e\u4e3b\u8981\u7ec4\u4ef6\uff1b\u5176\u4ed6\u4f9d\u8d56\u81ea\u52a8\u5b98\u65b9\u4e0b\u8f7d / SHA-256 \u6821\u9a8c\u3002",AutoSize=true});
   info.Controls.Add(new Label{Text="\u9884\u89c8\u7248\uff1aVDXR / PICO XR \u76f4\u8fde\u8def\u7ebf\u6682\u56fa\u5b9a VRS\uff0c\u5b9e\u673a\u9a8c\u8bc1\u5f85\u5b8c\u6210\u3002",AutoSize=true,ForeColor=Color.DarkOrange});layout.Controls.Add(info,0,4);
   var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill};check=new Button{Text="\u68c0\u67e5",Width=120};install=new Button{Text="\u5f00\u59cb\u5b89\u88c5",Width=150};restore=new Button{Text="\u6062\u590d\u539f\u6587\u4ef6",Width=150};buttons.Controls.Add(check);buttons.Controls.Add(install);buttons.Controls.Add(restore);layout.Controls.Add(buttons,0,5);
   log=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,ReadOnly=true,Font=new Font("Consolas",9)};layout.Controls.Add(log,0,6);
   status=new Label{Text="v"+Program.Version+" | \u7b49\u5f85\u9009\u62e9",Dock=DockStyle.Fill};layout.Controls.Add(status,0,7);
   profile.SelectedIndexChanged+=(s,e)=>{fg.Enabled=profile.SelectedIndex!=3;if(!fg.Enabled)fg.Checked=false;};
   opt.CheckedChanged+=(s,e)=>{bc7.Enabled=opt.Checked;perf.Enabled=opt.Checked;if(!bc7.Enabled)bc7.Checked=false;if(!perf.Enabled)perf.Checked=false;};
   check.Click+=(s,e)=>Start(true,false);install.Click+=(s,e)=>Start(false,false);restore.Click+=(s,e)=>Start(false,true);
   FormClosing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show("Installation/check is running. Wait before closing.");}};
  }
  void WriteLog(string line){if(IsDisposed)return;if(InvokeRequired){BeginInvoke(new Action<string>(WriteLog),line);return;}log.AppendText(line+Environment.NewLine);}
  async void Start(bool checking,bool restoring){
   if(busy)return;if(String.IsNullOrWhiteSpace(root.Text)){MessageBox.Show("\u8bf7\u9009\u62e9 VaM \u6839\u76ee\u5f55");return;}
   if(!checking){var prompt=restoring?"\u6062\u590d\u672c\u5957\u4ef6\u7684\u5df2\u8bb0\u5f55\u4e8b\u52a1\uff1f":"\u5bf9\u6240\u9009 VaM \u76ee\u5f55\u5b89\u88c5\u6240\u9009\u529f\u80fd\uff1f\u8bf7\u5148\u9000\u51fa\u6e38\u620f\u3002";if(MessageBox.Show(prompt,Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;}
   var job=new Job{Root=root.Text,Profile=new[]{"VDXR","PSP-SteamVR","PICOXR","SteamVR-OpenVR"}[profile.SelectedIndex],Vrs=new[]{"none","auto","fixed"}[vrs.SelectedIndex],Optimize=opt.Checked,Performance=perf.Checked,Fg=fg.Checked&&profile.SelectedIndex!=3,Bc7=bc7.Checked,Replace=replace.Checked,Check=checking,Restore=restoring};
   busy=true;log.Clear();status.Text="\u6267\u884c\u4e2d...";SetControls(false);
   try{await Task.Run(()=>job.Execute(WriteLog));status.Text="\u5b8c\u6210";MessageBox.Show(status.Text,Text);}
   catch(Exception ex){WriteLog(ex.ToString());status.Text="\u5931\u8d25 / \u5c1a\u672a\u5b8c\u6210\uff1b\u8bf7\u67e5\u770b\u65e5\u5fd7";MessageBox.Show(ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   finally{busy=false;SetControls(true);}
  }
  void SetControls(bool enabled){foreach(Control c in new Control[]{root,browse,profile,vrs,opt,replace,install,check,restore})c.Enabled=enabled;fg.Enabled=enabled&&profile.SelectedIndex!=3;bc7.Enabled=enabled&&opt.Checked;perf.Enabled=enabled&&opt.Checked;}
 }
}
