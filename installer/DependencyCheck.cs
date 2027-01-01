using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VaMSuiteInstaller {
 enum DependencyState { Installed, Auto, Manual, Runtime, NotApplicable }
 sealed class DependencyRow {
  public readonly DependencyState State;public readonly string Feature,Status,Detail;
  public DependencyRow(DependencyState state,string feature,string status,string detail){State=state;Feature=feature;Status=status;Detail=detail;}
 }
 sealed class DependencyCheck {
  readonly Job job;readonly List<DependencyRow> rows=new List<DependencyRow>();string root;
  readonly Dictionary<string,string> hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=4*1024*1024};
  DependencyCheck(Job selected){job=selected;}
  public static List<DependencyRow> Scan(Job selected){var c=new DependencyCheck(selected);try{c.Run();}catch(Exception ex){c.Add(DependencyState.Runtime,"检查未完成","需人工核对","无法继续读取已知清单或文件："+ex.Message+"。未执行安装。");}return c.rows;}
  void Add(DependencyState state,string feature,string status,string detail){rows.Add(new DependencyRow(state,feature,status,detail));}
  static Dictionary<string,object> Map(object o){return o as Dictionary<string,object>;}
  static object Get(object o,string name){var m=Map(o);object x;return m!=null&&m.TryGetValue(name,out x)?x:null;}
  static string Str(object o,string name){return Get(o,name) as string;}
  static object[] Arr(object o,string name){return Get(o,name) as object[]??new object[0];}
  static object Read(Payload p,string key){return Json.DeserializeObject(p.ReadVerifiedText(key));}
  static bool Match(string h,string expected){return !String.IsNullOrEmpty(h)&&!String.IsNullOrEmpty(expected)&&String.Equals(h,expected,StringComparison.OrdinalIgnoreCase);}
  string Local(string rel){return Payload.SafePath(root,rel);}
  string Hash(string relative){
   string value;if(hashes.TryGetValue(relative,out value))return value;
   string p=Local(relative);
   try{value=File.Exists(p)?Payload.HashFile(p):null;}catch{value="UNREADABLE";}
   hashes[relative]=value;return value;
  }
  bool Present(string relative){return File.Exists(Local(relative));}
  string Selection(bool selected){return selected?"":" 当前未选择此项，本次不会自动安装。";}
  void Exact(string feature,string relative,string[] expected,bool bundled,bool selected,string next,string installedDetail=null){
   string actual=Hash(relative);
   if(actual==null){Add(bundled?DependencyState.Auto:DependencyState.Manual,feature,bundled?(selected?"缺失 · 可自动安装":"缺失 · 可选内置"):"缺失 · 手动获取",relative+"。"+next+Selection(selected));return;}
   if(expected.Any(x=>Match(actual,x))){Add(DependencyState.Installed,feature,"已安装 · SHA-256一致",relative+"。"+(installedDetail??"仅确认文件未改；是否加载需运行确认。"));return;}
   Add(DependencyState.Manual,feature,actual=="UNREADABLE"?"无法读取":"版本/哈希不符",relative+"。不是本版本认可的文件；"+(bundled?"先核对来源、恢复原文件，再使用安装器的相应选项。":"请核对合法来源与兼容性。"));
  }
  void Locked(string feature,object spec,bool selected,string next){
   string rel=Str(spec,"path"),sha=Str(spec,"sha256");if(rel!=null&&sha!=null)Exact(feature,rel,new[]{sha},true,selected,next);
  }
  void Group(string feature,Dictionary<string,string> expected,bool selected,string action){
   var missing=new List<string>();var different=new List<string>();
   foreach(var e in expected){var h=Hash(e.Key);if(h==null)missing.Add(e.Key);else if(!Match(h,e.Value))different.Add(e.Key);}
   if(expected.Count==0){Add(DependencyState.Runtime,feature,"清单未确认","此版本未找到对应文件校验清单。");return;}
   if(different.Count>0){Add(DependencyState.Manual,feature,"版本/哈希不符",String.Join("；",different)+"。先核对来源及恢复记录，不强制覆盖。"+(missing.Count>0?" 另缺 "+missing.Count+" 项。":""));return;}
   if(missing.Count>0){Add(DependencyState.Auto,feature,selected?"缺失 · 可自动安装":"缺失 · 可选内置",String.Join("；",missing)+"。"+action+Selection(selected));return;}
   Add(DependencyState.Installed,feature,"已安装 · 文件校验一致",expected.Count+" 项已知文件 SHA-256 一致。仅检查文件，未确认运行时启用状态。");
  }
  static Dictionary<string,string> Entries(object source,Func<string,bool> filter){
   var d=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var m=Map(source);
   if(m!=null)foreach(var e in m){var h=e.Value as string;if(h!=null&&filter(e.Key))d[e.Key]=h;}return d;
  }
  static Dictionary<string,string> Records(IEnumerable<object> source,Func<string,bool> filter){
   var d=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var e in source){var p=Str(e,"path");var h=Str(e,"sha256");if(p!=null&&h!=null&&filter(p))d[p]=h;}return d;
  }
  void Run(){
   var version=VersionProfile.For(job.GameVersion);bool legacy=version.IsLegacy;
   if(String.IsNullOrWhiteSpace(job.Root)){Add(DependencyState.Manual,"游戏根目录","未选择","请选择 VaM.exe 与 VaM_Data 所在根目录，再打开依赖检查。");return;}
   root=Path.GetFullPath(job.Root);
   if(!File.Exists(Path.Combine(root,"VaM.exe"))||!Directory.Exists(Path.Combine(root,"VaM_Data"))){Add(DependencyState.Manual,"游戏根目录","缺失/错误目录","请选择同时包含 VaM.exe 与 VaM_Data 的正版游戏根目录；未运行任何游戏程序。");return;}
   string pre=version.PayloadPath("scripts");
   object optManifest,render,bootstrap=null,mono=null;
   using(var payload=new Payload()){
    optManifest=Get(Read(payload,pre+"optimization/dependencies.lock.json"),"optimization");
    render=Read(payload,pre+"render/dependencies.json");
    if(legacy){bootstrap=Read(payload,pre+"optimization/bootstrap-profile.json");mono=Read(payload,pre+"optimization/mono-profile.json");}
   }
   var game=Get(render,"game");
   bool versionOk=Match(Hash("UnityPlayer.dll"),Str(game,"unityPlayer"))&&Arr(game,"assemblyAccepted").OfType<string>().Any(x=>Match(Hash("VaM_Data/Managed/Assembly-CSharp.dll"),x))&&(!legacy||Match(Hash("VaM.exe"),Str(game,"exe")));
   Add(versionOk?DependencyState.Installed:DependencyState.Manual,"游戏版本 "+job.GameVersion,versionOk?"已识别 · 文件指纹一致":"不兼容或文件缺失",versionOk?"游戏核心与本版本认可的原版/兼容版指纹匹配。": "UnityPlayer、Assembly-CSharp 或 VaM.exe 未通过所选版本校验。核对游戏版本，或通过官方工具恢复原版文件；勿混用 03/13。");
   if(!versionOk)return;
   string monoTarget=legacy?Str(mono,"target"):Str(Get(optManifest,"coreTarget"),"Mono/EmbedRuntime/mono.dll");
   string monoBase=legacy?Str(mono,"base"):Arr(Get(optManifest,"accelerationPatches"),"Mono/EmbedRuntime/mono.dll").Select(x=>Str(x,"base")).FirstOrDefault();
   var monoHash=Hash("Mono/EmbedRuntime/mono.dll");
   if(Match(monoHash,monoTarget))Add(DependencyState.Installed,"基础优化 · Mono/GC","已安装 · SHA-256一致","明确为本版本兼容运行库，游戏实际 GC 状态需运行确认。");
   else if(Match(monoHash,monoBase))Add(DependencyState.Auto,"基础优化 · Mono/GC","原版 · 可自动安装","原始 Mono 已识别；选择基础优化后，安装器按该版本差分处理。"+Selection(job.Optimize));
   else Add(DependencyState.Manual,"基础优化 · Mono/GC","缺失或不兼容","Mono/EmbedRuntime/mono.dll 不属于本版本的已知原版/兼容版；请先修复正版游戏。");
   var boot=Entries(legacy?Get(bootstrap,"files"):Get(optManifest,"accelerationPayload"),n=>n=="winhttp.dll"||n.StartsWith("BepInEx/core/",StringComparison.Ordinal));
   Group("插件加载 · BepInEx/Harmony",boot,job.Optimize,"安装器内置固定版本引导组件。");
   Add(Present("doorstop_config.ini")?DependencyState.Runtime:DependencyState.Auto,"插件启动配置",Present("doorstop_config.ini")?"已找到 · 需确认":"缺失 · 可自动安装","doorstop_config.ini 为可变配置；不读取用户私有配置或声称 BepInEx 已运行。选择基础优化可安装所需引导。"+Selection(job.Optimize));
   var q=Get(optManifest,"quest3Compatibility");var qpath=Str(q,"path");var qhash=new List<string>{Str(q,"sha256")};
   if(legacy)qhash.Add(Str(Get(q,"nativeControlsCandidate"),"sha256"));
   else foreach(var e in Arr(Get(optManifest,"hairProduction"),"files"))if(Str(e,"path")==qpath)qhash.Add(Str(e,"sha256"));
   Exact("圆盘/键盘 · Quest3TriggerUI",qpath,qhash.ToArray(),true,job.Optimize,"选择基础优化，安装器内置兼容 payload。");
   Exact("圆盘 · HotLoader","BepInEx/plugins/Quest3TriggerUI/Quest3TriggerUI.HotLoader.dll",new[]{legacy?Str(q,"hotLoaderSha256"):Str(Get(optManifest,"accelerationPayload"),"BepInEx/plugins/Quest3TriggerUI/Quest3TriggerUI.HotLoader.dll")},true,job.Optimize,"内置固定 HotLoader。");
   Group("离线拼音 · 四份词典",Records(Arr(Get(optManifest,"quest3Data"),"files"),x=>true),job.Optimize,"安装器内置公开词典。");
   Locked(legacy?"内存 · 03 八项模块":"内存/加载 · VaM.Memory",Get(optManifest,"memoryCompatibility"),job.Optimize,"选择基础优化，安装器内置锁定内存模块。");
   if(legacy){
    Group("03 · 原生性能候选",Records(Arr(Get(optManifest,"performanceCompatibility"),"files"),x=>x.StartsWith("BepInEx/plugins/")&&x.EndsWith(".dll")),job.Performance,"安装器可选内置候选，默认关闭，不保证实际性能收益。");
    foreach(string key in new[]{"clothCompatibility","stockSpCompatibility"}){
     var spec=Get(optManifest,key);Exact(key=="clothCompatibility"?"03 · 衣物本地数据":"03 · 毛发单通道 4×",Str(spec,"target"),new[]{Str(spec,"sha256")},true,job.Performance,"选中原生候选后由安装器从当前正版03本地生成，默认关闭。");
    }
    Group("03 · BC7 转换保护",Records(Arr(Get(optManifest,"bc7Compatibility"),"files"),x=>true),job.Bc7,"选择 BC7 后由安装器安装保护与本地转换工具。BC7 有损。");
    Add(DependencyState.NotApplicable,"完整 A9 / OnePassHair / HairMagic","03 不提供","03 仅提供独立原生单通道候选，13 的完整头发模式不安装；勿手动复制13 DLL。");
   }else{
    var hair=Arr(Get(optManifest,"hairProduction"),"files");
    Group("自研 A9 · VaM.Performance",Records(hair,x=>x.StartsWith("BepInEx/plugins/VaM.Performance/")),job.Performance,"选择 Performance，安装锁定生产组件。");
    foreach(var e in hair){
     var rel=Str(e,"path");
     if(rel!=null&&rel.EndsWith("Sally.OnePassHair.4.var"))Locked("头发 · OnePassHair 4（CC0）",e,job.Performance,"安装器内置作者原包，无须额外下载。");
     if(rel!=null&&rel.EndsWith("Aery.HairMagic.SharedHost.dll"))Locked("头发 · HairMagic 适配（CC BY-SA）",e,job.Performance,"安装器内置适配宿主和作者资源，无须另装 HairMagic VAR。");
     if(rel!=null&&rel.EndsWith("Aery.OnePassHairControl.dll"))Locked("头发 · 模式控制/互斥",e,job.Performance,"安装器内置模式控制器。");
    }
    Exact("13 · 纹理转换工具 texconv","BepInEx/plugins/Quest3TriggerUI/texconv.exe",new[]{Str(Get(optManifest,"accelerationPayload"),"BepInEx/plugins/Quest3TriggerUI/texconv.exe")},true,job.Optimize,"基础优化内置纹理转换工具。");
    Add(DependencyState.Runtime,"13 · BC7 缓存","需运行确认","预转换只按所选缓存执行；不读取用户纹理或私人缓存内容。"+Selection(job.Bc7));
   }
   CheckRuntime(render,version);
   CheckPackages();
  }
  void Unpinned(string feature,string rel,bool auto,bool selected,string detail){
   bool yes=Present(rel);
   Add(yes?DependencyState.Runtime:auto?DependencyState.Auto:DependencyState.Manual,feature,yes?"文件已找到 · 需运行确认":auto?"缺失 · 可自动处理":"缺失 · 需手动安装",rel+"。"+detail+Selection(selected));
  }
  static string RuntimePath(string profile){
   string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
   if(profile=="VDXR")return Path.Combine(pf,@"Virtual Desktop Streamer\OpenXR\virtualdesktop-openxr.json");
   if(profile=="PICOXR")return Path.Combine(pf,@"PICO Streaming Service\openxr_runtime_pc\PicoStreamingXRRuntime\picostreaming-openxr.json");
   string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"openvr\openvrpaths.vrpath");
   if(!File.Exists(file))return null;var data=Json.DeserializeObject(File.ReadAllText(file));var runtime=Arr(data,"runtime").OfType<string>().FirstOrDefault();
   return String.IsNullOrWhiteSpace(runtime)?null:Path.Combine(runtime,profile=="SteamVR-OpenVR"?@"bin\vrclient_x64.dll":"steamxr_win64.json");
  }
  void CheckRuntime(object render,VersionProfile version){
   bool native=job.Profile=="SteamVR-OpenVR";string path=null;
   try{path=RuntimePath(job.Profile);}catch{}
   if(String.IsNullOrWhiteSpace(path)||!File.Exists(path))Add(DependencyState.Manual,"VR 运行环境 · "+job.Profile,"缺失 · 手动安装","请安装对应官方 SteamVR、Virtual Desktop Streamer 或 PICO 互联；本套件不下载第三方串流软件。");
   else if(native)Add(DependencyState.Runtime,"VR 运行环境 · "+job.Profile,"文件已找到 · 需运行确认","SteamVR runtime 路径存在；无法仅凭文件确认实际 VR 会话、权限和头显连接。");
   else{
    bool valid=false,active=false;
    try{
     var m=Get(Json.DeserializeObject(File.ReadAllText(path)),"runtime");var library=Str(m,"library_path");var name=Str(m,"name");
     string want=job.Profile=="VDXR"?"virtualdesktop-openxr.dll":job.Profile=="PICOXR"?"picostreaming-openxr.dll":"vrclient_x64.dll";
     string expectedName=job.Profile=="VDXR"?"VirtualDesktopXR":job.Profile=="PICOXR"?"PICO XR Runtime":"SteamVR";
     valid=!String.IsNullOrEmpty(name)&&name.StartsWith(expectedName,StringComparison.OrdinalIgnoreCase)&&!String.IsNullOrEmpty(library)&&String.Equals(Path.GetFileName(library),want,StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.IsPathRooted(library)?library:Path.Combine(Path.GetDirectoryName(path),library));
     using(var k=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64))using(var sub=k.OpenSubKey(@"SOFTWARE\Khronos\OpenXR\1",false)){string selected=sub==null?null:sub.GetValue("ActiveRuntime") as string;active=!String.IsNullOrEmpty(selected)&&String.Equals(Path.GetFullPath(selected),Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase);}
    }catch{}
    Add(!valid?DependencyState.Manual:DependencyState.Runtime,"VR 运行环境 · "+job.Profile,!valid?"运行时清单不兼容":active?"注册表已选 · 需运行确认":"已找到 · 尚未设为当前运行时",!valid?"运行时清单或库不符合所选路线；请使用对应官方软件修复。":active?"仅确认注册表当前运行时，不代表已启动真实会话。":"在对应官方串流软件中选择此 OpenXR 运行时，再实测。");
   }
   string sys=Environment.GetFolderPath(Environment.SpecialFolder.System);
   bool vc=new[]{"vcruntime140.dll","vcruntime140_1.dll","msvcp140.dll"}.All(n=>File.Exists(Path.Combine(sys,n)));
   Add(vc?DependencyState.Runtime:DependencyState.Auto,"Microsoft Visual C++ x64",""+(vc?"运行库文件已找到 · 需运行确认":"缺失 · 官方自动下载"),vc?"仅检查运行库文件，不承诺所有版本符合要求。":"安装器可从微软官方下载并验证签名；也可自行安装官方 x64 运行库。");
   var files=Get(render,"files");var assets=Get(render,"assets");
   if(native)Unpinned("原生 OpenVR 加载器","VaM_Data/Plugins/openvr_api.dll",false,true,"原生路线允许正版 Valve 加载器或独立 VaMSteamVR 副本；实际加载需运行确认。");
   else {
    string r="VaM_Data/Plugins/openvr_api.dll";string h=Hash(r);
    if(Match(h,Str(files,"oldOpenComposite"))||Match(h,Str(Get(assets,"opencomposite"),"sha256")))Add(DependencyState.Installed,"OpenXR · OpenComposite","已安装 · SHA-256一致",r+"。实际运行时仍需确认。");
    else Add(DependencyState.Auto,"OpenXR · OpenComposite",h==null?"缺失 · 官方自动下载":"不同加载器 · 需确认替换","安装器可从官方固定来源下载；仅在明确同意备份替换的情况下处理已有不同文件。");
   }
   if(job.Profile=="VDXR")Add(DependencyState.NotApplicable,"手柄输入 · VDXR","无需额外 Steam/Pico 桥","VDXR 走其原生输入支持；实际手柄行为需运行确认。");
   else Unpinned(native||job.Profile=="PSP-SteamVR"?"手柄输入 · SteamVaM":"手柄输入 · PicoVaM",native||job.Profile=="PSP-SteamVR"?"BepInEx/plugins/SteamVaM/SteamVaM.dll":"BepInEx/plugins/PicoVaM/PicoVaM.dll",true,true,"输入桥按本机版本编译或由基础包提供；未验证实际手柄行为。");
   if(job.Vrs=="none")Add(DependencyState.NotApplicable,"VRS 注视点渲染","未选择","本次不安装 VRS；既有 DXGI 组件不会因本检查被禁用。");
   else{
    Exact("VRS · DXGI 代理","dxgi.dll",new[]{Str(files,job.Vrs=="fixed"?"fixedDxgi":"customDxgi")},true,true,"安装器内置固定包/锁定依赖；如存在不同代理需按冲突提示处理。");
    Unpinned("VRS · 注视区域配置","vrperfkit_RSF.yml",true,true,"配置可因用户设置变化；本检查不读取或覆盖。");
    if(job.Vrs=="auto"){
     Exact("动态眼追 · 跟踪器","tools/VaMSuiteRender/eye/tracker.exe",new[]{Str(files,"tracker")},true,true,"安装器内置动态眼追跟踪器。");
     Exact("动态眼追 · Valve 库","tools/VaMSuiteRender/eye/openvr_api.dll",new[]{Str(Get(assets,"valve"),"sha256")},true,true,"安装器使用锁定官方 Valve 依赖。");
     Add(DependencyState.Runtime,"动态眼追 · 头显/校准","需运行确认",native||job.Profile=="PSP-SteamVR"?"需要实际 PICO 双眼数据、有效校准及兼容 GPU；没有数据会回退固定 VRS。":"当前直连运行环境的动态眼追未认证，按实施规则回退固定 VRS。");
    }
   }
   if(job.Fg&&!native){
    Exact("OFXR · 光流补帧","tools/VaMSuiteRender/ofxr/XR_APILAYER_XRFrameBridge_diagnostic.dll",new[]{Str(files,"ofxr")},true,true,"安装器内置锁定 OFXR V068 兼容层。");
    Unpinned("OFXR · 本地层清单","tools/VaMSuiteRender/ofxr/OFXR_V068.json",true,true,"安装器生成本地层清单；GPU/头显/frame pacing 实际运行需确认。");
   }else Add(DependencyState.NotApplicable,"OFXR · 光流补帧",native?"原生 OpenVR 不适用":"未选择","OFXR 只用于 OpenXR 路线。");
   if(job.NativeFg&&!version.IsLegacy)Exact("Native68 · 原生补帧","tools/SteamVRBridge/Native68.dll",new[]{"BF06C66EA55DED5FEB73D0D733D46B1C5F494F766D409FDF8D92DE5B79F9097D"},true,true,"13 原生 SteamVR + 自动 VRS；安装器内置固定依赖。真实运行需确认。");
   else Add(DependencyState.NotApplicable,"Native68 · 原生补帧",version.IsLegacy?"03 不提供":"未选择","仅13原生 SteamVR-OpenVR/自动VRS通过对应条件开放，不与 OFXR 混用。");
   Add(DependencyState.Runtime,"GPU、驱动与头显","需运行确认","VRS/FG 需要对应 NVIDIA 驱动、GPU 与运行环境，安装文件不能证明实时生效或性能提升。");
  }
  // A pack is evidence of a local file, not of an enabled session plugin. Do not open its scripts or scene contents.
  List<string> packages=new List<string>();bool packageScanIncomplete;
  void IndexPackages(){
   string basePath=Path.Combine(root,"AddonPackages");if(!Directory.Exists(basePath))return;
   var dirs=new Queue<string>();dirs.Enqueue(basePath);
   while(dirs.Count>0){
    var d=dirs.Dequeue();
    try{
     if((File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0){packageScanIncomplete=true;continue;}
     foreach(var f in Directory.EnumerateFiles(d,"*.var",SearchOption.TopDirectoryOnly))packages.Add(f);
     foreach(var sub in Directory.EnumerateDirectories(d))dirs.Enqueue(sub);
    }catch{packageScanIncomplete=true;}
   }
  }
  string[] PackVersions(string id){
   string prefix=id+".";
   return packages.Select(Path.GetFileName).Where(n=>n.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&n.EndsWith(".var",StringComparison.OrdinalIgnoreCase)).Select(n=>n.Substring(prefix.Length,n.Length-prefix.Length-4)).Where(n=>n.Length>0&&n.All(Char.IsDigit)).Distinct().OrderBy(n=>n.Length).ThenBy(n=>n).ToArray();
  }
  bool PackMetadataMatches(string id,string version){
   string name=id+"."+version+".var";int sep=id.IndexOf('.');
   foreach(string path in packages.Where(x=>String.Equals(Path.GetFileName(x),name,StringComparison.OrdinalIgnoreCase)))try{
    if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
    using(var file=File.OpenRead(path))using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){
     var entry=zip.GetEntry("meta.json");if(entry==null||entry.Length<1||entry.Length>256*1024)continue;
     object meta;using(var sr=new StreamReader(entry.Open()))meta=Json.DeserializeObject(sr.ReadToEnd());
     if(String.Equals(Str(meta,"creatorName"),id.Substring(0,sep),StringComparison.OrdinalIgnoreCase)&&String.Equals(Str(meta,"packageName"),id.Substring(sep+1),StringComparison.OrdinalIgnoreCase))return true;
    }
   }catch{}
   return false;
  }
  void Pack(string feature,string id,string[] known,string detail){
   string[] versions=PackVersions(id);
   if(versions.Length==0){Add(packageScanIncomplete?DependencyState.Runtime:DependencyState.Manual,feature,packageScanIncomplete?"未找到 · 检查范围不完整":"缺失 · 手动获取",id+"。"+detail+" 请通过作者合法渠道或 VaM Hub 取得；安装器不下载这些插件。");return;}
   bool readable=versions.Any(v=>PackMetadataMatches(id,v));bool matched=versions.Any(v=>known.Contains(v)&&PackMetadataMatches(id,v));
   Add(!readable?DependencyState.Manual:matched?DependencyState.Installed:DependencyState.Runtime,feature,!readable?"包结构无效/不可读":matched?"已找到已知版本 · 需启用确认":"已找到包 · 版本需确认",id+"；找到版本 "+String.Join("、",versions.Take(8))+"。"+detail+" 仅核对文件名及 meta.json，不加载代码、不确认启用。");
  }
  void CheckPackages(){
   IndexPackages();
   string[] ui=PackVersions("JayJayWon.UIAssist");
   bool ace=ui.Any(x=>(x=="90"||x=="93")&&PackMetadataMatches("JayJayWon.UIAssist",x));
   if(ui.Length==0)Add(packageScanIncomplete?DependencyState.Runtime:DependencyState.Manual,"脱衣/服装编辑 · UI Assist ACE",packageScanIncomplete?"未找到 · 检查范围不完整":"缺失 · 手动获取","需要含 ACE 增强服装编辑器的 JayJayWon.UIAssist。已核对 Patron 90/93；Free 81 不含 ACE。自行合法取得并在 Session Plugins 启用。缺失时回退原生服装页。");
   else if(!ui.Any(x=>PackMetadataMatches("JayJayWon.UIAssist",x)))Add(DependencyState.Manual,"脱衣/服装编辑 · UI Assist ACE","包结构无效/不可读","检测到 UI Assist 文件名，但元数据无法证实作者和包名。请通过作者合法渠道确认包完整性与 ACE 功能。");
   else if(ace)Add(DependencyState.Installed,"脱衣/服装编辑 · UI Assist ACE","已找到已知版本 · 需启用确认","发现 "+String.Join("、",ui.Take(8))+"；已核对 Patron 90/93 ACE 接口，核对文件名及包元数据；需在 VaM Session Plugins 实际启用含 ACE 的版本。Free 81 不支持 ACE。");
   else if(ui.All(x=>x=="81"))Add(DependencyState.Manual,"脱衣/服装编辑 · UI Assist ACE","Free 81 不含 ACE","当前只发现81，无法使用增强服装编辑器。请通过作者合法渠道取得明确含 ACE 的版本（已核对 Patron 90/93）。原生服装页仍可用。");
   else Add(DependencyState.Runtime,"脱衣/服装编辑 · UI Assist ACE","已找到 · 需确认 ACE","找到版本 "+String.Join("、",ui.Take(8))+"；可对照已核对 Patron 90/93，未知版本需实际检查 ACE 编辑器。Free 81 不支持 ACE。");
   Pack("UI Assist 依赖","JayJayWon.AtomStorablesCatalogue",new[]{"1"},"文档要求 latest，本地核对版本1。");
   Pack("浏览器联动","JayJayWon.BrowserAssist",new[]{"91"},"可选，本地核对版本91。");
   Pack("Alternate UI 衣物面板","via5.AlternateUI",new[]{"1"},"可选，本地核对版本1。");
   Pack("Embody 第一人称","AcidBubbles.Embody",new[]{"61"},"按场景需要启用；本地核对61。");
   Pack("播放/表情 Timeline","AcidBubbles.Timeline",new[]{"287"},"源码明确引用287。");
   if(Present("Custom/Scripts/LightLinker/LightLinker.cslist"))Add(DependencyState.Runtime,"灯光快捷控制","已找到本地脚本 · 需确认","存在已知可配置 LightLinker 路径；未读取脚本、未确认版本或启用。");else Pack("灯光快捷控制","Lzswwx.LightLinker",new string[0],"插件支持自行配置 LightLinker 路径。");
   Pack("附加形变控制","vecterror._MorphCollection_",new[]{"26"},"源码引用26。");
   Pack("男性对齐 · DiviningRod","ToumeiHitsuji.DiviningRod",new string[0],"仅相关功能使用。");
   Pack("男性透明 · GoingGoingGone","HAL9001.GoingGoingGone",new[]{"15"},"源码明确引用15。");
   if(job.GameVersion!=VersionProfile.V03){Pack("物理插件 · BetterBends","Skynet.BetterBends",new[]{"15"},"可选，源码明确引用15。");Pack("物理插件 · OrificeDynamics","Skynet.OrificeDynamics",new[]{"30"},"可选，源码明确引用30。");}
   else Add(DependencyState.NotApplicable,"03 高级物理插件操作","未移植","保留原生场景插件；03 圆盘不提供依赖未完成的高级物理操作。");
   Pack("衣物材质兼容 · Stocking","Regguise.Shader_Stocking",new[]{"3"},"可选，已知版本3。");
  }
 }
 sealed class DependencyDialog:Form{
  readonly Job job;readonly ListView list;readonly Label summary;readonly RoseButton close;
  public DependencyDialog(Job selected){
   job=selected;Text="依赖检查 · VaM Optimization Suite";StartPosition=FormStartPosition.CenterParent;ClientSize=new Size(930,620);MinimumSize=new Size(770,480);AutoScaleMode=AutoScaleMode.Dpi;BackColor=Theme.Page;Font=Theme.Font(10);
   var header=new Panel{Dock=DockStyle.Top,Height=120,Padding=new Padding(16,12,16,4)};
   var title=new Label{Text="依赖检查",Dock=DockStyle.Top,Height=30,Font=Theme.Font(15,true),ForeColor=Theme.Deep};
   var context=new Label{Text=selected.GameVersion+"  /  "+selected.Profile+"   |   "+(String.IsNullOrWhiteSpace(selected.Root)?"未选择目录":selected.Root),Dock=DockStyle.Top,Height=32,ForeColor=Theme.Text,AutoEllipsis=true};
   var legend=new Label{Text="● 绿：已安装/找到已知版本   ● 黄：安装器可自动处理   ● 红：手动获取/冲突   ● 灰：待运行确认或不适用",Dock=DockStyle.Top,Height=22,ForeColor=Theme.Text};
   summary=new Label{Text="正在只读检查… 不下载、不安装、不启动游戏。",Dock=DockStyle.Fill,ForeColor=Theme.Muted};
   header.Controls.Add(summary);header.Controls.Add(legend);header.Controls.Add(context);header.Controls.Add(title);
   list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,GridLines=true,HeaderStyle=ColumnHeaderStyle.Nonclickable,HideSelection=false,BackColor=Theme.White,ForeColor=Theme.Text,AccessibleName="依赖检查结果"};
   list.Columns.Add("",30);list.Columns.Add("功能 / 依赖",220);list.Columns.Add("状态",200);list.Columns.Add("说明与下一步",600);
   list.ShowItemToolTips=true;
   var footer=new Panel{Dock=DockStyle.Bottom,Height=60,Padding=new Padding(16,8,16,8)};
   close=new RoseButton(true){Text="关闭",Dock=DockStyle.Right,Width=92};close.Click+=(s,e)=>Close();
   var link=new LinkLabel{Text="手动依赖：打开 VaM Hub 官方资源入口（自行合法取得）",Dock=DockStyle.Fill,LinkColor=Theme.Deep,TextAlign=ContentAlignment.MiddleLeft};
   link.LinkClicked+=(s,e)=>{try{Process.Start("https://hub.virtamate.com/");}catch{}};
   footer.Controls.Add(link);footer.Controls.Add(close);
   Controls.Add(list);Controls.Add(footer);Controls.Add(header);AcceptButton=close;
   Shown+=async (s,e)=>{var result=await Task.Run(()=>DependencyCheck.Scan(job));if(!IsDisposed)ShowResult(result);};
   list.Resize+=(s,e)=>FitColumns();
  }
  void FitColumns(){if(list.Columns.Count==4)list.Columns[3].Width=Math.Max(300,list.ClientSize.Width-list.Columns[0].Width-list.Columns[1].Width-list.Columns[2].Width-24);}
  static Color Dot(DependencyState state){switch(state){case DependencyState.Installed:return Color.FromArgb(31,145,76);case DependencyState.Auto:return Color.FromArgb(200,145,20);case DependencyState.Manual:return Color.FromArgb(205,54,65);default:return Color.Gray;}}
  void ShowResult(List<DependencyRow> result){
   list.BeginUpdate();try{list.Items.Clear();foreach(var row in result){
    var item=new ListViewItem("●"){UseItemStyleForSubItems=false,ForeColor=Dot(row.State),ToolTipText=row.Detail};
    item.SubItems.Add(row.Feature).ForeColor=Theme.Text;item.SubItems.Add(row.Status).ForeColor=Theme.Text;item.SubItems.Add(row.Detail).ForeColor=Theme.Text;list.Items.Add(item);
   }}finally{list.EndUpdate();}
   summary.Text="检查结束："+result.Count+" 项。仅文件/配置条件检查，不代表插件已启用或真实 VR 性能。长说明可悬停查看。";
   FitColumns();
  }
 }
}