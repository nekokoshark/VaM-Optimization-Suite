using System;
using System.IO;
using System.Net;
using System.ComponentModel;
using System.Text;

namespace VaMSuiteInstaller {
 // Only human-facing explanations; callers must retain ex.ToString() in the run log.
 static class InstallerErrorText {
  public static string Describe(Exception ex) { return Explain(ex, false); }
  public static string DescribeUpdate(Exception ex) { return Explain(ex, true); }

  static string Messages(Exception ex) {
   var b=new StringBuilder();
   for(var e=ex;e!=null;e=e.InnerException) b.AppendLine(e.Message);
   return b.ToString();
  }
  static bool Has(string text,params string[] values) {
   foreach(string v in values) if(text.IndexOf(v,StringComparison.OrdinalIgnoreCase)>=0)return true;
   return false;
  }
  static T Find<T>(Exception ex) where T:Exception {
   for(var e=ex;e!=null;e=e.InnerException)if(e is T)return (T)e;
   return null;
  }
  static string Hint(string reason,string action) {
   return "原因："+reason+"\r\n\r\n解决办法："+action+"\r\n\r\n完整错误和文件路径请查看运行日志。";
  }
  // Shared wording for the preflight report, confirmation, and fallback error.
  public static string CoreCompatibilityChoice(string version,bool core,bool mono) {
   string selected=String.IsNullOrWhiteSpace(version)?"当前选中的 VaM 版本":("VaM "+version);
   string files=(core?@"VaM_Data\Managed\Assembly-CSharp.dll":"")+(core&&mono?"\r\n":"")+(mono?@"Mono\EmbedRuntime\mono.dll":"");
   return "下列文件与 "+selected+" 的已知校验值不符：\r\n"+files+
    "\r\n\r\n可选两种处理方式："+
    "\r\n1. 完整安装：先备份您的修改，用官方更新工具恢复对应版本的原文件，再打开安装器运行环境检查，安装该版本支持的全部功能。"+
    "\r\n2. 保留修改：选择通用功能兼容模式。核心文件不替换，检查通过后可安装圆盘、键盘和兼容的控件等功能；不兼容项自动禁用。当前模式不安装 Performance、GC、BC7、预构建、VRS 或补帧。若接口兼容性检查未通过，兼容模式也会停止，不绕过校验。";
  }
  static string RenderConflictFiles(string t) {
   const string marker="Conflicts:";
   int pos=t.IndexOf(marker,StringComparison.OrdinalIgnoreCase);
   if(pos<0)return null;
   string tail=t.Substring(pos+marker.Length);
   var b=new StringBuilder();
   foreach(string raw in tail.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
    string line=raw.Trim();
    if(line.Length==0)continue;
    if(line.StartsWith("+")||line.StartsWith("At ",StringComparison.OrdinalIgnoreCase)||line.StartsWith("See Run Log",StringComparison.OrdinalIgnoreCase)||
       Has(line,"CategoryInfo","FullyQualifiedErrorId","所在位置","字符:","行:","位置 行","位置:","throw (","$conflicts"))break;
    // Normal conflict paths are relative file names in the render plan. Avoid echoing PowerShell source, stack, or absolute paths.
    if(line.IndexOf('*')>=0||line.IndexOf('?')>=0||line.IndexOf(':')>=0||line.IndexOf('<')>=0||line.IndexOf('>')>=0)break;
    int remain=320-b.Length;if(remain<=0)break;
    if(b.Length>0){b.Append(" ");remain--;}
    if(line.Length>remain){b.Append(line.Substring(0,remain));b.Append("…");break;}
    b.Append(line);
   }
   string result=b.ToString().Trim();
   return result.Length>0&&Has(result,".dll",".yml",".json",".exe",".bat",".ps1",".bin")?result:null;
  }
  static string Explain(Exception ex,bool updating) {
   string t=Messages(ex);
   if(updating)return UpdateText(ex,t);

   if(Has(t,"RENDER_APPEND_CONFLICT:")){
    const string marker="RENDER_APPEND_CONFLICT:";int at=t.IndexOf(marker,StringComparison.OrdinalIgnoreCase);
    string detail=at<0?"":t.Substring(at+marker.Length).Split(new[]{'\r','\n'},StringSplitOptions.None)[0].Trim();
    if(detail.Length>240)detail=detail.Substring(0,240)+"…";
    return Hint("新路线与当前游戏目录中已有路线的共享渲染文件、VRS 设置或备份记录不兼容。"+(detail.Length==0?"":"\r\n冲突信息："+detail),"本次追加未获准。请查看运行日志中的具体冲突，先尝试与已安装路线保持相同 VRS 设置；如果确实需要换用不同文件，请先恢复原来的安装记录后重新选择路线。不要直接覆盖或删除备份。");
   }
   // A render plan-only conflict is intentionally raised before core installation.
   if(Has(t,"RENDER_CONFLICT:")){string files=RenderConflictFiles(t);return Hint("游戏目录已有与套件不同的渲染组件，安装器停止了本次渲染目标文件的替换。"+(files==null?"":"\r\n冲突文件："+files),"如果确定由本套件替换这些组件，勾选“备份并替换冲突的 VRS / OpenComposite 文件”后再安装。若需要保留原组件，请取消当前安装或选择适合的其他启动路线。冲突文件完整列表见运行日志。");}
   if(Has(t,"Restore version conflict","Wrong render transaction version","Wrong or missing 0.3 render transaction","Wrong or unknown 03 suite transaction","Invalid gameVersion in restore transaction"))return Hint("当前选择的游戏版本与已有安装记录不一致，或记录中的版本信息无效。","选择日志中安装记录对应的 1.22.0.3 或 1.22.0.13，再执行恢复。若记录损坏或无法识别，请保留备份和日志，不要继续覆盖。");
   if(Has(t,"RESTORE_CONFLICT","User-changed file","Tracked file changed","Tracked file missing","Core changed after install","Input bridge changed since installation"))return Hint("原安装后有文件被修改或丢失，自动恢复无法确认应当覆盖哪一个版本。","先备份当前文件及套件的恢复记录，根据日志确认冲突文件。不要手动删除恢复记录或盲目再次安装；必要时从备份恢复该文件后再重试。");
   if(Has(t,"BACKUP_HASH_MISMATCH","Missing or invalid verified backup","Backup hash mismatch","Backup game root mismatch","BACKUP_GAME_ROOT_MISMATCH","Suite backup root mismatch","Upstream backup belongs to another game root","Invalid recorded backup folder","Missing complete Acc transaction","INSTALLED_BACKUP_NOT_FOUND","Untracked core bridge","Optimized Mono exists without its exact original backup","Cannot read restore transaction","Invalid restore transaction object","UNRECORDED_TRANSACTION","AMBIGUOUS_TRANSACTION","A newer or foreign acceleration transaction","A newer or foreign performance transaction"))return Hint("恢复所需的原文件或事务记录缺失、异常，或来自其他安装目录，安装器不能安全恢复。","保留现有备份和完整日志。确认选择的是原来安装套件的目录，按旧事务的实际顺序恢复；不要删除备份、记录或强行覆盖。");
   if(Has(t,"Existing Suite Render transaction","suite transaction is already installed","Interrupted 03 transaction","Suite transaction status:","Restore before installing","restore before reinstalling","Performance transaction incomplete","Optimization suite not in installed state","transaction is not fully installed","Unexpected Performance transaction status"))return Hint("此目录中已有套件安装记录，或上次安装/恢复尚未完整结束。","退出所有 VaM 实例，用对应版本的安装器执行“恢复原文件”后，再检查和安装；若恢复也报错，请保留日志及备份，不要反复覆盖。");
   if(Has(t,"No suite transaction to restore","No Suite Render transaction found","No independent 03 transaction to restore"))return Hint("未找到本套件可识别的恢复记录。","选择此前实际安装套件的 VaM 根目录并确认版本。若已手动移除记录，安装器无法自动恢复原文件，请从原备份或官方安装恢复。");
   if(Has(t,"GAME_RUNNING","PROCESS_PATH_UNAVAILABLE","exit VaM","close VaM","Close all VaM","Close this VaM instance","Target VaM is running","Cannot identify VaM process","Cannot identify running VaM","Unable to identify active VaM","VaM process path unavailable","Cannot determine path of running VaM"))return Hint("VaM 仍在运行，或安装器无法确认运行进程是否占用了目标文件。","先保存场景并正常退出 VaM，以及同一目录的 VaMSteamVR/VaMOpenXR；确认任务管理器中相关进程已退出后重试。");
   if(Has(t,"Please select the folder containing VaM.exe","Select the VaM root containing VaM.exe","Select the folder containing VaM.exe","VAM_EXE_MISSING","ASSEMBLY_CSHARP_MISSING","VaM.exe not found","Target VaM.exe missing","VaM_Data\\Plugins\\openvr_api.dll"))return Hint("没有找到完整的 VaM 游戏目录，或关键游戏文件缺失。","请选择同时包含 VaM.exe 和 VaM_Data 的游戏根目录，而不是 AddonPackages、BepInEx 或安装器所在目录。若关键文件缺失，请先使用官方工具修复游戏。");
   if(Has(t,"VERSION_NOT_CERTIFIED","has not been certified","尚未完成正式认证","selected VRS/OFXR submodule is not certified","does not support full Performance, BC7 or full cache prebuild","Unsupported VaM version selection","Selected 03 extension is absent"))return Hint("所选游戏版本或功能组合目前不在该安装器的兼容范围内。","确认版本选择无误，关闭尚未支持的功能，仅安装界面明确开放的兼容模块，或者使用支持该功能的官方游戏版本及新版安装器。");
   // An unknown core or Mono is not the same as choosing the wrong Unity engine.
   bool core=Has(t,"Unsupported 03 core","Unknown 03 game core","Assembly-CSharp.dll is not one of the supported","Unexpected official 1.22.0.3 assembly hash","UI core contract missing","Unexpected core assembly identity")||Has(t,"Unsupported game base")&&Has(t,"Assembly-CSharp.dll");
   bool mono=Has(t,"Unknown Mono build","unknown Mono runtime","Mono runtime missing required original exports")||Has(t,"Unsupported game base")&&Has(t,"mono.dll");
   if(core||mono){
    string version=Has(t,"1.22.0.3","Unknown 03","Unsupported 03","Preserve03")?"1.22.0.3":Has(t,"1.22.0.13","Preserve13")?"1.22.0.13":null;
    return Hint("游戏核心文件校验值不匹配，不能直接进行完整安装。",CoreCompatibilityChoice(version,core,mono)+"\r\n\r\n返回安装器主页，点击“环境检查”，如兼容检查通过，勾选“通用功能兼容模式”即可安装。");
   }
   if(Has(t,"Unsupported game base","Unsupported game build","Unsupported UnityPlayer build","Unsupported 03 core","UNITY_VERSION_MISMATCH","Unknown 03 game core","Unknown Mono build","does not match the verified 1.22.0.3 reference","UnityPlayer does not match","Assembly-CSharp.dll is not one of the supported","Requires genuine original 1.22.0.3","Unexpected official 1.22.0.3 assembly hash"))return Hint("游戏核心的文件校验值与所选版本的已知原版或兼容版不同。可能选错版本，或核心曾被其他补丁修改。","先确认 VaM 的准确版本和根目录。如果装过其他优化，先用其恢复工具回退；必要时通过官方工具修复原版文件，然后重新检查。不要用另一版本的 DLL 覆盖。");
   if(Has(t,"DOORSTOP_CONFIG_CONFLICT","Unknown managed Mono.Cecil","Pre-existing managed Cecil modification","Pre-existing BepInEx/doorstop file","Existing differing component","Pre-existing candidate file","Pre-existing file not owned","Untracked existing module","Existing untracked Transform03 config","Shared-file conflict","TARGET_CHANGED_BEFORE_WRITE"))return Hint("游戏中已有其他组件或配置，与本套件预期文件不同，不能安全自动接管。","查看日志确定具体组件，备份后使用原组件的卸载或恢复方式处理，或换到干净的同版本目录。不要为通过检查而直接删除 DLL 或配置。");
   if(Has(t,"External cache","external/shared caches","cache inside the selected 03 game root","unknown BC7 conversion folder","BC7 transaction root","BC7 03")||Has(t,"keep its guard and transaction"))return Hint("BC7 转换路径或恢复记录不符合要求，或缓存转换未成功。","03 仅支持当前游戏根目录内的缓存。若已经执行过转换，先保留 BC7 加载保护、缓存备份和事务记录，使用对应的恢复方式处理后再卸载；不需要 BC7 时取消该选项。");
   if(Has(t,"OFXR requires OpenXR","OFXR is OpenXR only","Native OpenVR must use -NoFG"))return Hint("OFXR 依赖 OpenXR，不能用于原生 SteamVR/OpenVR 启动路线。","取消 OFXR 补帧选项，继续使用原生 OpenVR；若希望使用 OFXR，请选择支持的 OpenXR 路线，并在官方串流软件中设置对应运行时。");
   if(Has(t,"Active OpenXR runtime is not VDXR","Select VDXR","as current OpenXR runtime","Runtime not installed:","SteamVR runtime path file missing","PICO XR runtime identity mismatch","Runtime manifest name mismatch","Runtime library mismatch","Launch non-elevated","Known OpenComposite reference is not installed","Expected known OpenComposite loader","No verified official Valve OpenVR loader","Official signed SteamVR loader required","SteamVR client signature not verified"))return Hint("所选 VR 启动路线的运行环境、OpenXR 配置或加载器未通过检查。","确认安装并启动对应的官方 SteamVR、Virtual Desktop 或 PICO 互联软件，按其官方界面选择对应运行时，再执行检查。不要修改系统安全设置或随意替换运行时 DLL。");
   if(Has(t,"SteamVR copy outdated","SteamVR copy executable outdated","Native SteamVR copy incomplete","Native SteamVR copy outdated","Steam copy already exists","SteamVR data StreamingAssets junction","Native game data junction"))return Hint("独立 SteamVR 启动副本与当前游戏文件不一致，或目标位置已有旧副本。","先退出游戏，备份旧的独立启动副本；使用本套件的恢复和重新安装流程生成匹配当前版本的副本。不要混用其他游戏目录的副本。");
   if(Has(t,"Cache checksum mismatch:","Existing dependency differs:","Official download failed or hash mismatch","Download failed or checksum changed:","Microsoft runtime download failed","Missing pinned archive","Missing official offline archive"))return Hint("安装依赖缺失、下载中断，或下载文件校验不一致。","检查网络与磁盘空间。若日志指出某个下载缓存文件损坏，先将该文件移出缓存并重新检查；只从官方可信来源重新下载，不要跳过哈希校验。");
   if(Has(t,"Microsoft runtime signature validation failed","Microsoft runtime missing after install","Microsoft runtime installer returned"))return Hint("Microsoft Visual C++ 运行库未通过签名检查或安装失败。","从微软官网下载并安装/修复 x64 Visual C++ 运行库，必要时重启电脑，再执行安装检查。不要运行来源不明的运行库安装程序。");
   if(Has(t,"Missing Windows .NET Framework C# compiler","Bridge compilation failed","Local input bridge compilation failed","Missing compile reference","Input bridge output missing"))return Hint("本机 C# 编译环境或游戏依赖不完整，无法生成对应版本的手柄输入桥。","先通过 Windows 功能和官方修复工具补齐 .NET Framework 组件，确认游戏原版文件及套件依赖完整，再重试；仍失败时提交编译日志。");
   if(Has(t,"Unsafe path","Unsafe output","Unsafe relative path","Path escapes game root","Path escaped","Reparse-point target","VaM root cannot be a reparse point","TARGET_NOT_REGULAR_FILE","INVALID_RELATIVE_PATH","Unknown or duplicate 03 journal file entry"))return Hint("安装或恢复路径不符合安全边界，可能存在目录链接、异常记录或目标不是普通文件。","请选择实际游戏目录，而不是符号链接或其他安装的共享目录；保留异常记录与备份，请勿强行更改路径校验。");
   if(Has(t,"Embedded payload missing","Payload checksum index","Checksum index","Unexpected payload entries","Extracted file checksum mismatch","Checksum mismatch","PAYLOAD_HASH_MISMATCH","Archive entry hash mismatch","Damaged Acc payload","Damaged Performance payload","Pinned installer overlay hash mismatch","Local generated output mismatch","Hash mismatch","Unexpected SHA256","Unknown SHA256"))return Hint("文件完整性校验失败，安装器内嵌文件、依赖或本地生成结果与预期不一致。","查看日志确定具体文件。若是安装器或下载依赖，请从官方发布页重新下载；若是游戏文件，请先修复对应游戏版本。不要跳过校验，也不要直接覆盖冲突的文件。");
   if(Has(t,"POST_INSTALL_COMPATIBILITY_FAILED","INSTALL_HASH_MISMATCH","RESTORE_HASH_MISMATCH","Post-install","Install verification failed","Restore verify failed","Child transaction failed","Acceleration Install failed","Performance Install failed"))return Hint("安装或恢复事务执行中有步骤失败，未能完成全部校验。","请保存运行日志和事务备份，先确认当前游戏状态。若存在未完成的安装记录，使用对应版本的“恢复原文件”功能；解决日志中具体原因后再安装。");
   string system=SystemHint(ex,t);if(system!=null)return system;
   return Hint("安装器未能完成当前操作，暂时无法根据错误确定唯一原因。","请保存完整运行日志，查看最后的具体报错；若留下安装事务，先确认其状态并使用正确版本恢复。不要反复安装或删除备份。");
  }

  static string SystemHint(Exception ex,string t) {
   var io=Find<IOException>(ex);int code=io==null?0:io.HResult&0xffff;
   var win=Find<Win32Exception>(ex);if(win!=null)code=win.NativeErrorCode;
   if(code==112||code==39||Has(t,"not enough space","disk full","磁盘空间不足","空间不够"))return Hint("磁盘空间不足，无法完成写入或解压。","检查游戏盘及系统盘可用空间，释放安全可删除的空间后重试。如果留下未完成事务，请先恢复。");
   if(Find<UnauthorizedAccessException>(ex)!=null||code==5||Has(t,"Access is denied","Access to the path","UnauthorizedAccessException","拒绝访问","访问被拒绝"))return Hint("目标文件或目录没有当前用户所需的读写权限。","确认当前用户可以正常写入游戏及安装器所在目录，检查是否为只读目录或其他程序保护的位置。不要关闭安全保护；无法确认权限时，选择自己有权限的正常目录。");
   if(code==32||code==33||Has(t,"being used by another process","sharing violation","另一个进程正在使用","文件被占用"))return Hint("文件正被其他进程占用，无法安全写入。","先保存并退出正在使用该目录的 VaM、安装器或相关工具，确认文件占用解除后再重试。");
   if(Find<WebException>(ex)!=null||Has(t,"Could not resolve host","Connection timed out","connection was closed","无法连接","请求超时","远程服务器"))return Hint("网络连接或远程下载失败。","确认可以访问对应官方发布页，检查网络连接、代理及日期时间，再稍后重试。");
   if(Find<FileNotFoundException>(ex)!=null||Find<DirectoryNotFoundException>(ex)!=null||Has(t,"Missing file:","Missing local dependency:","Missing archive entry","Missing staged file","cannot find the file specified","找不到指定的文件"))return Hint("安装所需文件没有找到。","根据日志中的文件路径确认是游戏文件还是安装依赖；修复所选游戏版本或重新下载对应安装器，然后检查。");
   return null;
  }

  static string UpdateText(Exception ex,string t) {
   if(Has(t,"GitHub 更新地址不受信任","GitHub redirect missing","GitHub 更新地址重定向过多","更新参数无效"))return Hint("自动更新地址或参数没有通过安全校验。","通过项目的官方 GitHub Releases 页面手动下载正式安装器并校验 SHA-256，不要使用来历不明的镜像安装器。");
   if(Has(t,"SHA-256","更新校验文件包含重复条目","更新文件长度","新版安装器内嵌文件自检失败","新版安装器自检后文件发生变化","更新辅助程序缺失"))return Hint("新版安装器或校验文件不完整，未通过更新安全检查。","稍后重新尝试更新，或从项目官方 GitHub Releases 手动下载正式安装器并核对 SHA-256；不要继续使用未通过校验的下载文件。");
   if(Has(t,"新版安装器自检超时","新版安装器无法启动校验","无法启动更新辅助程序","新安装器启动失败","新安装器未启动"))return Hint("新版安装器或更新助手未能正常启动、自检或完成更新。","退出其他安装器实例，确认有正常的文件读写权限及足够磁盘空间；再尝试更新或从官方页面手动下载。");
   if(Has(t,"自动恢复未完成","覆盖后校验失败","安装器文件被其他程序修改","文件在更新前发生变化","原安装器尚未退出","更新等待的进程不匹配"))return Hint("替换安装器时文件或进程状态发生变化，自动更新没有可靠完成。","请退出其他安装器实例并保留日志中记录的原文件备份；确认当前安装器可正常启动后再重试，必要时从官方发布页重新下载。");
   if(Has(t,"GitHub HTTP 403","GitHub HTTP 429","GitHub HTTP 404","GitHub HTTP")||Find<WebException>(ex)!=null)return Hint("未能连接 GitHub 更新服务，或服务器暂时限制访问/未返回所需发布文件。","检查 GitHub 是否能正常打开，稍后重试；也可在项目官方 Releases 页面手动下载正式版本。");
   string system=SystemHint(ex,t);if(system!=null)return system;
   return Hint("自动更新未完成，原因请以运行日志为准。","保留当前安装器及日志，稍后尝试更新；或使用项目官方 Releases 页面手动下载已发布的正式版本并校验 SHA-256。");
  }
 }
}