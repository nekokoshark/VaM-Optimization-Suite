using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
namespace VaMSuiteInstaller {
 static class RenderRoutePolicy {
  static readonly string[] Known={"VDXR","PSP-SteamVR","PICOXR","SteamVR-OpenVR"};
  public static string Display(string profile){
   switch(profile){
    case "VDXR":return "VDXR";
    case "PSP-SteamVR":return "SteamVR/OpenXR";
    case "PICOXR":return "PICO XR";
    case "SteamVR-OpenVR":return "SteamVR/OpenVR";
    case "All":return "多条路线";
    default:return "待核对的旧记录";
   }
  }
  static void Add(HashSet<string> found,string value){
   if(value=="All"){found.Add("VDXR");found.Add("PSP-SteamVR");found.Add("PICOXR");return;}
   foreach(string n in Known)if(String.Equals(n,value,StringComparison.OrdinalIgnoreCase))found.Add(n);
  }
  public static string[] ReadRecordedRoutes(string gameRoot){
   string p=Path.Combine(Path.GetFullPath(gameRoot),@"tools\VaMSuiteRender\transaction.json");
   if(!File.Exists(p))return null;
   var found=new HashSet<string>();
   try{
    if(new FileInfo(p).Length>1024*1024)return new[]{"unknown"};
    var record=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(p)) as Dictionary<string,object>;
    if(record==null)return new[]{"unknown"};
    object raw;
    if(record.TryGetValue("profiles",out raw)){
     var entries=raw as IEnumerable;if(entries!=null&&!(raw is string))foreach(var entry in entries)if(entry is string)Add(found,(string)entry);
    }
    if(found.Count==0&&record.TryGetValue("profile",out raw)&&raw is string)Add(found,(string)raw);
    if(found.Count==0&&record.TryGetValue("files",out raw)){
     var rows=raw as IEnumerable;
     if(rows!=null)foreach(var row in rows){
      var d=row as Dictionary<string,object>;object rel;
      if(d==null||!d.TryGetValue("path",out rel)||!(rel is string))continue;
      var m=Regex.Match((string)rel,@"^VaM Suite \((VDXR|PSP-SteamVR|PICOXR|SteamVR-OpenVR) - [^\\\/]+\)\.bat$",RegexOptions.IgnoreCase);
      if(m.Success)Add(found,m.Groups[1].Value);
     }
    }
   }catch{return new[]{"unknown"};}
   var result=new List<string>();foreach(var n in Known)if(found.Contains(n))result.Add(n);
   return result.Count>0?result.ToArray():new[]{"unknown"};
  }
  public static bool HasRecord(string root){return ReadRecordedRoutes(root)!=null;}
  public static string RecordedLabel(string root){
   var rows=ReadRecordedRoutes(root);if(rows==null)return null;
   var names=new List<string>();foreach(var row in rows)names.Add(Display(row));return String.Join("、",names.ToArray());
  }
  static string Loader(string path){
   if(!File.Exists(path))return "缺失";
   string h=Payload.HashFile(path);
   if(h=="d0bd5c02751986040fb3bceec4b8a40928d4f3502c7c4419fef3864b670fea02"||h=="827ad85f3606a4dc4a8f5561a8ca69e4c6c1b5d2b9cd3315a461b9270b08242c")return "OpenComposite";
   if(h=="31f3fe4852266a8b01911505ff088259cea7560afef361b6996cecadefba176a"||h=="74eeb0c989d10e8aaf20da5ae2bc1fa7dd34e74fd3c54f9cce40544878e4e157"||h=="c3314d8822729fb7550d070f75c3efdd2d099965e53416b2901996fc6cee744f")return "Valve OpenVR";
   return "未识别";
  }
  static string Vrs(string path){
   if(!File.Exists(path))return "未发现";
   string h=Payload.HashFile(path);
   if(h=="ce0ed5dd9dc8563d5c933c2a653d7c40dbb692dabf6ebae96a2ef9b2d250702a5")return "自动/固定回退";
   if(h=="c6b729fe56c273180c80786f1b4a7ce942d7ea0b87571b116183d04a73905a48")return "固定";
   return "其他补丁";
  }
  static string SharedState(string root){
   string journal=Path.Combine(root,@"tools\VaMSuiteRender\transaction.json");
   if(!File.Exists(journal))return "";
   var known=new HashSet<string>(new[]{"dxgi.dll","vrperfkit_RSF.yml","VaM_Data/Plugins/openvr_api.dll","tools/VaMSuiteRender/Launch.ps1","tools/VaMSuiteRender/Render-Common.ps1"},StringComparer.OrdinalIgnoreCase);
   if(new FileInfo(journal).Length>1024*1024)return " · 记录需检查";
   var record=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(journal)) as Dictionary<string,object>;
   if(record==null)return " · 记录需检查";
   object raw;bool effective=record.TryGetValue("effective",out raw);
   if(!effective&&!record.TryGetValue("files",out raw))return " · 记录需检查";
   var rows=raw as IEnumerable;if(rows==null)return " · 记录需检查";
   var conflicts=new List<string>();int checkedCount=0;
   foreach(var row in rows){
    var d=row as Dictionary<string,object>;object rp,rh;
    if(d==null||!d.TryGetValue("path",out rp)||!(rp is string))continue;
    string rel=((string)rp).Replace('\\','/');
    if(!known.Contains(rel)||!d.TryGetValue(effective?"sha256":"after",out rh)||!(rh is string))continue;
    string file=Path.Combine(root,rel.Replace('/',Path.DirectorySeparatorChar));checkedCount++;
    if(!File.Exists(file)||!String.Equals(Payload.HashFile(file),(string)rh,StringComparison.OrdinalIgnoreCase))conflicts.Add(Path.GetFileName(file));
   }
   return conflicts.Count>0?" · 共用文件已变："+String.Join("、",conflicts.ToArray()):checkedCount>0?" · 已记录共用文件匹配":" · 兼容性需检查";
  }
  static string EngineVersion(string root){
   var path=Path.Combine(root,"UnityPlayer.dll");if(!File.Exists(path))return "引擎未知";
   var h=Payload.HashFile(path);
   return h=="29a6b8bc7f71da08556d4f8a35d257f90d09d0d83b9f28b7df5bef3b5efb534b"?"03 引擎":h=="0d13b2b805782b22f22b92503ffeb8b7b819302f20b7bb590ea636b670ffa268"?"13 引擎":"引擎未识别";
  }
  public static string Inventory(string root){
   try{
    if(String.IsNullOrWhiteSpace(root)||!Path.IsPathRooted(root)||!File.Exists(Path.Combine(root,"VaM.exe"))||!Directory.Exists(Path.Combine(root,"VaM_Data")))return "选择 VaM 游戏根目录后自动识别已有运行路线。";
    string routes=RecordedLabel(root)??"无本套件记录",loader=Loader(Path.Combine(root,@"VaM_Data\Plugins\openvr_api.dll")),vrs=Vrs(Path.Combine(root,"dxgi.dll"));
    string native=File.Exists(Path.Combine(root,"VaMSteamVR.exe"))&&Loader(Path.Combine(root,@"VaMSteamVR_Data\Plugins\openvr_api.dll"))=="Valve OpenVR"?" · 有独立原生副本":"";
    return EngineVersion(root)+" · 路线："+routes+" · 主加载器："+loader+" · VRS："+vrs+native+SharedState(root);
   }catch{return "现有文件状态无法读取，安装前将重新进行兼容检查。";}
  }
  public static string AppendConfirmation(string root,string selected){
   return "检测到现有运行路线："+RecordedLabel(root)+"\n本次希望追加："+Display(selected)+"\n\n安装器将先检查实际共用文件与备份记录。兼容时只附加该路线和启动 BAT，不重复安装基础优化或转换 BC7 缓存；若新路线与旧路线冲突，会停止并保留原有路线。\n\n继续检查并追加吗？";
  }
  public static string Confirmation(string selected){
   return "\n\n运行环境："+Display(selected)+"。\n不同路线可能共用渲染文件。同一 VaM 文件夹仅在实际配置兼容时支持追加；已有第三方渲染补丁可能被替换，但会备份。不同游戏文件夹互不影响。";
  }
 }
}
