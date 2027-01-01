using System;
using System.IO;
using System.Net;
using System.ComponentModel;
using System.Collections.Generic;
using VaMSuiteInstaller;
class ErrorFixture {
 static int count;
 static void Match(Exception e,string keyword,bool updater=false){
  string s=updater?InstallerErrorText.DescribeUpdate(e):InstallerErrorText.Describe(e);
  if(!s.Contains(keyword)||!s.Contains("原因：")||!s.Contains("解决办法：")||!s.Contains("运行日志")||s.Contains("failed with exit code"))throw new Exception("Unexpected description: "+keyword+"\n"+s);
  count++;
 }
 static void Main(string[] args){
  Match(new Exception("RENDER_CONFLICT: no rendering target files changed. Conflicts: dxgi.dll"),"备份并替换冲突的 VRS / OpenComposite 文件");
  Match(new Exception("RENDER_CONFLICT: no rendering target files changed. Conflicts: \r\nVaM_Data\\Plugins\\openvr_api.dll;\r\ndxgi.dll\r\nAt script.ps1:3 char:1"),"VaM_Data\\Plugins\\openvr_api.dll; dxgi.dll");
  Match(new Exception("Restore version conflict: abc belongs to VaM 1.22.0.13"),"选择日志中安装记录对应");
  Match(new Exception("RESTORE_CONFLICT dxgi.dll"),"自动恢复无法确认");
  Match(new Exception("BACKUP_HASH_MISMATCH 001.bak"),"备份");
  Match(new Exception("A suite transaction is already installed or incomplete; restore first."),"上次安装/恢复");
  Match(new Exception("No Suite Render transaction found"),"未找到本套件");
  Match(new Exception("GAME_RUNNING: exit VaM normally"),"任务管理器");
  Match(new Exception("Please select the folder containing VaM.exe and VaM_Data."),"AddonPackages");
  Match(new Exception("VERSION_NOT_CERTIFIED"),"兼容范围");
  Match(new Exception("Unknown 03 game core; leave it untouched."),"文件校验值");
  Match(new Exception("Pre-existing candidate file foo; no overwrite."),"其他组件");
  Match(new Exception("BC7 03 restore failed; keep its guard."),"加载保护");
  Match(new Exception("OFXR requires OpenXR"),"取消 OFXR");
  Match(new Exception("Active OpenXR runtime is not VDXR"),"对应运行时");
  Match(new Exception("SteamVR copy outdated: foo"),"旧的独立启动副本");
  Match(new Exception("Cache checksum mismatch: foo"),"重新下载");
  Match(new Exception("Microsoft runtime signature validation failed"),"Visual C++");
  Match(new Exception("Bridge compilation failed Steam"),"C#");
  Match(new Exception("Reparse-point target refused: foo"),"安全边界");
  Match(new Exception("Checksum mismatch foo"),"完整性校验");
  Match(new Exception("INSTALL_HASH_MISMATCH foo"),"未能完成全部校验");
  Match(new IOException("disk",unchecked((int)0x80070070)),"磁盘空间不足");
  Match(new IOException("file",unchecked((int)0x80070020)),"进程占用");
  Match(new UnauthorizedAccessException("access"),"读写权限");
  Match(new Exception("other",new WebException("x")),"网络连接");
  Match(new Exception("GitHub 更新地址不受信任"),"官方 GitHub Releases",true);
  Match(new Exception("新版安装器内嵌文件自检失败"),"安全检查",true);
  Match(new Exception("新安装器启动失败"),"更新助手",true);
  Match(new Exception("自动恢复未完成"),"原文件备份",true);
  Match(new WebException("HTTP 429"),"GitHub 更新服务",true);
  string u=InstallerErrorText.Describe(new Exception("unrecognized foo"));
  if(u.Contains("未修改")||u.Contains("没有修改")||!u.Contains("暂时无法"))throw new Exception("unknown falsely promises");
  count++;
  var log=new List<string>();
  try{Job.RunPS(args[0],new string[0],x=>log.Add(x));throw new Exception("expected child failure");}
  catch(InvalidOperationException e){
   if(!e.Message.Contains("failed with exit code")||!e.Message.Contains("RENDER_CONFLICT")||!log.Exists(x=>x.Contains("RENDER_CONFLICT")))throw;
   Match(e,"备份并替换冲突的 VRS / OpenComposite 文件");
  }
  Console.WriteLine("INSTALLER_ERROR_TEXT_PASS cases="+count+"; real Job.RunPS raw log preserved");
 }
}