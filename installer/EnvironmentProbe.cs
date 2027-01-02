using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace VaMSuiteInstaller {
 sealed class EnvironmentReport {
  public const int Blocked=0, Available=1, Installed=2;
  public int Base, Performance, Cache, Bc7, Render, Vrs, Fg, Fixes;
  public bool UiOnly;
  public string Mode, Detail;
  public bool HasInstall {get{return Base==Available||Render==Available||Fixes==Available;}}
  public static string Label(int state){return state==Installed?"已安装":state==Available?"可安装":"不可安装";}
  public string Summary(){return "基础功能："+Label(Base)+"\r\nPerformance："+Label(Performance)+"\r\n预构建缓存："+Label(Cache)+"\r\nBC7 缓存："+Label(Bc7)+"\r\n运行路线："+Label(Render)+"\r\nVRS："+Label(Vrs)+"\r\n补帧："+Label(Fg)+"\r\n\r\n"+Detail;}
 }
 static class EnvironmentProbe {
  static Dictionary<string,object> Record(string root,string rel){
   string path=Path.Combine(root,rel);if(!File.Exists(path))return null;
   var r=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
   if(r==null)throw new InvalidDataException(rel+" 记录格式无效");
   return r;
  }
  static string Value(Dictionary<string,object> row,string name){object v;return row!=null&&row.TryGetValue(name,out v)?Convert.ToString(v):"";}
  static bool Active(Dictionary<string,object> r){return r!=null&&Value(r,"status")!="restored";}
  static Job Copy(Job j){return new Job{Root=j.Root,GameVersion=j.GameVersion,Profile=j.Profile,Vrs=j.Vrs,Replace=j.Replace,Check=true,Prebuild=false,Render=false};}
  static string Check(Job j,Action<string> log){try{j.Execute(log);return null;}catch(Exception ex){log(ex.ToString());return InstallerErrorText.Describe(ex);}}
  static bool Launcher(string root,string profile,string variant){return File.Exists(Path.Combine(root,"VaM Suite ("+profile+" - "+variant+").bat"));}
  public static EnvironmentReport Inspect(Job j,Action<string> log){
   var r=new EnvironmentReport{Mode=j.Vrs};
   var d=new List<string>();var v=VersionProfile.For(j.GameVersion);
   string root=Path.GetFullPath(j.Root);j.Root=root;
   var absent=new[]{"VaM.exe","UnityPlayer.dll",@"VaM_Data\Managed\Assembly-CSharp.dll",@"Mono\EmbedRuntime\mono.dll"}.Where(x=>!File.Exists(Path.Combine(root,x))).ToArray();
   if(absent.Length>0){r.Detail="缺少核心文件："+String.Join("、",absent)+"。请选择正确的游戏目录，或通过官方更新工具恢复缺失文件。";return r;}
   string expectedExe=v.IsLegacy?"9F5959A81214322C8246D4915308BCEB06AD23F9675B20B9E88B39E028A93BFD":"80929E823D8DB6D09406FE0674730FF86D272B0FDE5AB1BF5C90ED1BD4A31727";
   string expectedUnity=v.IsLegacy?"29A6B8BC7F71DA08556D4F8A35D257F90D09D0D83B9F28B7DF5BEF3B5EFB534B":"0D13B2B805782B22F22B92503FFEB8B7B819302F20B7BB590EA636B670FFA268";
   var wrong=new List<string>();
   if(!String.Equals(Payload.HashFile(Path.Combine(root,"VaM.exe")),expectedExe,StringComparison.OrdinalIgnoreCase))wrong.Add("VaM.exe");
   if(!String.Equals(Payload.HashFile(Path.Combine(root,"UnityPlayer.dll")),expectedUnity,StringComparison.OrdinalIgnoreCase))wrong.Add("UnityPlayer.dll");
   if(wrong.Count>0){r.Detail="与所选游戏版本不匹配："+String.Join("、",wrong)+"。请核对03/13版本选择；如确实已修改这些文件，请使用官方工具恢复同版本原文件后重新检查。";return r;}
   var core=Record(root,@"VaMSuiteOptimization\state.json");
   var ui=Record(root,@"VaMSuiteUIOnly\state.json");
   var render=Record(root,@"tools\VaMSuiteRender\transaction.json");
   bool unknownCore=j.UnknownPreserved03||j.UnknownPreserved13,unknownMono=j.UnknownMono;
   bool unknown=unknownCore||unknownMono;
   if(unknown){d.Add(InstallerErrorText.CoreCompatibilityChoice(j.GameVersion,unknownCore,unknownMono));r.Mode="none";}
   if(Active(core)||Active(ui)){
    bool only=Active(ui);
    var state=only?ui:core;
    string rel=only?@"VaMSuiteUIOnly\state.json":@"VaMSuiteOptimization\state.json";
    if(Active(core)&&Active(ui)||Value(state,"status")!="installed"){
     d.Add(rel+"：存在不完整或冲突事务。请先退出游戏并点击恢复原文件。");
    }else{
     var c=Copy(j);c.Optimize=true;c.UiOnly=only;
     if(!only)c.PreserveCore=Value(state,"preserveCore")=="True"||Value(state,"mode")=="preserve13";
     var error=Check(c,log);
     if(error==null){r.Base=EnvironmentReport.Installed;r.UiOnly=only;if(!only&&Value(state,"performance")=="True")r.Performance=EnvironmentReport.Installed;d.Add("已有基础安装记录，检查通过。缓存是否已生成不以事务记录推断；新增基础或性能模块之前请先恢复原文件，不重复覆盖。");}
     else d.Add(rel+"：已有记录但检查未通过。请先恢复原文件。\r\n"+error);
    }
   }else{
    var c=Copy(j);c.Optimize=true;c.UiOnly=unknown;r.UiOnly=unknown;
    var error=Check(c,log);
    if(error==null){
     r.Base=EnvironmentReport.Available;r.UiOnly=unknown;
     if(unknown){d.Add("兼容检查已通过：返回功能选择页后，安装器已勾选通用功能兼容模式，不兼容项已停用。点击安装并确认即可；如需完整优化，先恢复原文件再重新检查。");}
     else{
      if(v.PerformanceCertified){var pc=Copy(j);pc.Optimize=true;pc.Performance=true;string pe=Check(pc,log);if(pe==null)r.Performance=EnvironmentReport.Available;else d.Add("Performance：\r\n"+pe);}
      r.Cache=v.PrebuildCertified?EnvironmentReport.Available:EnvironmentReport.Blocked;
      r.Bc7=v.Bc7Certified?EnvironmentReport.Available:EnvironmentReport.Blocked;
      if(!v.PrebuildCertified)d.Add("当前版本尚未开放完整预构建缓存。");
     }
    } else d.Add("基础功能：\r\n"+error);
   }
   if(r.Base==EnvironmentReport.Installed&&!r.UiOnly&&j.GameVersion==VersionProfile.V13){
    var memory=Path.Combine(root,@"BepInEx\plugins\VaMMemory\VaM.Memory.dll");
    var q3=Path.Combine(root,@"BepInEx\plugins\Quest3TriggerUI\Quest3TriggerUI.payload.dll.disabled");
    var perf=Path.Combine(root,@"BepInEx\plugins\VaM.Performance\VaM.Performance.dll");
    if(File.Exists(memory)&&Payload.HashFile(memory).Equals("5c6722e179ccb9e2912d2c90fc6c758b16bdb5d5b9fb61a33dfd65b0d6e29b62",StringComparison.OrdinalIgnoreCase)
      ||File.Exists(q3)&&new[]{"23b7dd38e5c512595740fe2d809647c842893891d2ca3ea8dfe394f2a61a3435","665595086a1d7631dc8f4dc9e90ec01ab88037630cf58e6ef601713a4eed49b8"}.Contains(Payload.HashFile(q3),StringComparer.OrdinalIgnoreCase)
      ||File.Exists(perf)&&Payload.HashFile(perf).Equals("4dbca56df1725f0979eafa7e7dfd4a6960cab6efeeb2b170b1d6924dd8d678f5",StringComparison.OrdinalIgnoreCase))
     d.Add("v0.5.6 的完整 13 功能更新需先使用新版安装器的“恢复原文件”，再重新检查并安装；不会直接覆盖旧事务中的 DLL。Keybindings / ZIP64 独立修复可在兼容检查通过后单独追加。");
   }
   if(r.Base==EnvironmentReport.Installed){
    var fixes=Copy(j);fixes.FixesOnly=true;
    string fe=Check(fixes,log);
    if(fe==null&&fixes.FixesPending>0){r.Fixes=EnvironmentReport.Available;d.Add("\u53ef\u66f4\u65b0 "+fixes.FixesPending+" \u9879\u517c\u5bb9\u6027\u4fee\u590d\uff1a\u65e0\u9700\u91cd\u88c5\u539f\u6709\u6a21\u5757\uff0c\u70b9\u51fb\u5b89\u88c5\u5373\u53ef\u66f4\u65b0\u3002");}
    else if(fe!=null)d.Add(fe);
   }
   if(unknown||r.UiOnly||Active(ui)){
    d.Add("VRS、补帧及原生渲染：当前通用兼容模式不安装这些模块。保留现有 VR 入口。");
   }else if(v.RenderCertified){
    string[] routes=RenderRoutePolicy.ReadRecordedRoutes(root);
    bool existing=routes!=null, same=existing&&routes.Contains(j.Profile);
    string mode=Value(render,"vrsMode");
    if(mode=="auto"||mode=="fixed"||mode=="none"){r.Mode=mode;if(mode!=j.Vrs)d.Add("已安装路线共享 VRS 模式为 "+mode+"，追加时沿用该模式；如需更改，请先恢复原文件。");}
    var c=Copy(j);c.Render=true;c.RenderPlanCheck=true;c.AddCompatibleRoute=existing;c.Vrs=r.Mode;
    string e=Check(c,log);
    if(e!=null&&!existing&&r.Mode!="none"){
     d.Add("VRS 模式 "+r.Mode+" 不可用：\r\n"+e);
     var basic=Copy(j);basic.Render=true;basic.RenderPlanCheck=true;basic.Vrs="none";
     string be=Check(basic,log);if(be==null){e=null;r.Mode="none";}else e=be;
    }
    if(e==null){
     r.Render=same?EnvironmentReport.Installed:EnvironmentReport.Available;
     if(r.Mode!="none")r.Vrs=existing?EnvironmentReport.Installed:EnvironmentReport.Available;
     else if(j.Vrs=="none"&&!existing&&v.FixedVrsCertified){
      var alt=Copy(j);alt.Render=true;alt.RenderPlanCheck=true;alt.Vrs=v.DynamicVrsCertified?"auto":"fixed";
      string ae=Check(alt,log);if(ae==null)r.Vrs=EnvironmentReport.Available;else d.Add("VRS：\r\n"+ae);
     }
     bool fgPossible=j.OpenVR?j.GameVersion==VersionProfile.V13&&r.Mode=="auto":v.FgCertified;
     if(fgPossible){
      string tag=j.OpenVR?"VRS + Native68":r.Mode=="none"?"OFXR":"VRS + OFXR";
      if(same&&Launcher(root,j.Profile,tag)){r.Fg=EnvironmentReport.Installed;}
      else{
       var f=Copy(j);f.Render=true;f.RenderPlanCheck=true;f.AddCompatibleRoute=existing;f.Vrs=r.Mode;f.NativeFg=j.OpenVR;f.Fg=!j.OpenVR;
       string fe=Check(f,log);if(fe==null){r.Fg=EnvironmentReport.Available;if(same)r.Render=EnvironmentReport.Available;}else d.Add("补帧：\r\n"+fe);
      }
     }else d.Add("当前版本或运行路线不支持所选补帧方式。");
    }else d.Add("渲染路线：\r\n"+e);
   }
   r.Detail=(d.Count==0?"没有发现阻止所选功能安装的已知问题。":String.Join("\r\n\r\n",d))+"\r\n\r\n本检查只读取游戏文件和安装记录；不会安装、恢复或启动游戏。可安装表示静态预检通过，不保证实际 VR 运行结果。";
   return r;
  }
 }
}
