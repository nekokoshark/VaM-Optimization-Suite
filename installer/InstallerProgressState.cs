using System;
using System.Text.RegularExpressions;
namespace VaMSuiteInstaller {
 // Only report percentages where a worker supplies a genuine denominator.
 sealed class InstallerProgressState {
  public string Stage { get; private set; }
  public string Detail { get; private set; }
  public int? Percent { get; private set; }
  public bool UserConfigSaved { get; private set; }
  int bc7Total=-1,bc7Processed=-1;
  public InstallerProgressState(){Reset();}
  public void Reset(){Stage="正在准备";Detail="正在初始化，请勿退出。";Percent=null;UserConfigSaved=false;bc7Total=-1;bc7Processed=-1;}
  void Set(string stage,string detail,int? percent=null){
   Stage=stage;Detail=detail;Percent=percent;bc7Total=-1;bc7Processed=-1;
  }
  public static string Duration(long seconds){
   seconds=Math.Max(0,seconds);
   return (seconds>=3600?(seconds/3600)+"小时 ":"")+(seconds/60%60)+"分 "+(seconds%60)+"秒";
  }
  public bool Apply(string line){
   if(String.IsNullOrEmpty(line))return false;
   if(line.StartsWith("RESTORE_USER_CONFIG_SAVED ",StringComparison.Ordinal)){
    UserConfigSaved=true;return false;
   }
   if(line.StartsWith("SUITE_STAGE ",StringComparison.Ordinal)){
    switch(line.Substring(12).Trim()){
     case "verify":Set("校验安装包","正在验证和解压组件。");return true;
     case "preflight":Set("检查渲染组件","正在核对目标文件及冲突。");return true;
     case "prerequisites":Set("准备运行环境","正在检查或安装所需运行库。");return true;
     case "optimization":Set("处理基础与性能优化","正在检查、安装组件并创建所选缓存。");return true;
     case "base":Set("安装基础优化","正在安装基础组件及用户所选缓存。");return true;
     case "performance":Set("安装 Performance","正在备份、写入和校验性能组件。");return true;
     case "restore-base":Set("恢复基础优化","正在恢复原始组件及缓存。");return true;
     case "restore-performance":Set("恢复 Performance","正在备份用户配置并恢复原始组件。");return true;
     case "render":Set("处理渲染组件","正在处理 VR 运行环境和所选渲染模块。");return true;
     case "restore-render":Set("恢复渲染组件","正在核对备份并恢复原文件。");return true;
     case "restore-optimization":Set("恢复基础与性能优化","正在核对事务及备份。");return true;
     case "finalize":Set("完成最终检查","正在确认已选操作的最终结果。");return true;
    }
   }
   if(line.StartsWith("BC7_PROGRESS ",StringComparison.Ordinal)){
    var m=Regex.Match(line,@"^BC7_PROGRESS processed=(\d+) total=(\d+) converted=(\d+) elapsedSeconds=(\d+)\s*$");
    int n,t,c,e;
    if(!m.Success||!Int32.TryParse(m.Groups[1].Value,out n)||!Int32.TryParse(m.Groups[2].Value,out t)||!Int32.TryParse(m.Groups[3].Value,out c)||!Int32.TryParse(m.Groups[4].Value,out e)||n>t||c>n)return false;
    if(bc7Total==t&&n<bc7Processed)return false;
    bc7Total=t;bc7Processed=n;
    Stage="BC7 缓存转换";Percent=t==0?100:(int)((long)n*100/t);
    Detail="已处理 "+n+" / "+t+" 个候选文件（已转换 "+c+"） · "+Percent+"%";
    if(n==t)Detail+=" · BC7 处理结束，仍需等待后续步骤";
    else if(n>=3&&e>=5)Detail+=" · 预计剩余 "+Duration((long)Math.Ceiling((double)e*(t-n)/n));
    else Detail+=" · 正在估算剩余时间";
    return true;
   }
   if(line.StartsWith("STAGE worker-preflight",StringComparison.Ordinal)){Set("验证基础优化组件","正在执行安装前检查。");return true;}
   if(line.StartsWith("STAGE install-files",StringComparison.Ordinal)){Set("安装优化文件","正在校验、备份并写入优化组件。");return true;}
   if(line.StartsWith("STAGE prebuild-caches",StringComparison.Ordinal)){Set("生成预构建缓存","这一步可能耗时较长，请勿退出。");return true;}
   if(line.StartsWith("WORKER_PROGRESS ",StringComparison.Ordinal)){
    var m=Regex.Match(line,@"processed=(\d+)");if(m.Success){Set("生成预构建缓存","已处理 "+m.Groups[1].Value+" 项，仍在执行。");return true;}
   }
   if(line.StartsWith("CACHE_COMMIT_PROGRESS ",StringComparison.Ordinal)){
    var m=Regex.Match(line,@"^CACHE_COMMIT_PROGRESS (\d+)/(\d+)");
    int n,t;if(m.Success&&Int32.TryParse(m.Groups[1].Value,out n)&&Int32.TryParse(m.Groups[2].Value,out t)&&n<=t&&t>0){
     Set("写入预构建缓存","已写入 "+n+" / "+t+" 项 · "+((long)n*100/t)+"%",(int)((long)n*100/t));return true;}
   }
   if(line.StartsWith("RESTORE_PROGRESS ",StringComparison.Ordinal)){Set("恢复缓存与文件","正在处理记录中的缓存，请勿退出。");return true;}
   return false;
  }
  public void Finish(bool success,string operation){Set(success?operation+"完成":operation+"未完成",success?(UserConfigSaved?"已备份用户修改后的配置；备份位置见运行日志。":"全部已选操作已完成。"):"请查看中文提示与运行日志。",success?(int?)100:0);}
 }
}
