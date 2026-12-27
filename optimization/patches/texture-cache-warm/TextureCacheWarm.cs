using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace VaM.TextureCacheWarm {
[BepInPlugin("vam.texture.cachewarm","VaM Native Texture Cache Warm","0.1.0")]
public sealed class Plugin:BaseUnityPlugin {
    const int Limit=4096;
    static readonly object Gate=new object();
    static readonly Dictionary<string,Profile> Records=new Dictionary<string,Profile>(StringComparer.OrdinalIgnoreCase);
    static bool dirty, capture;
    static FieldInfo WriterPath,WriterMeta,WriterBytes;
    static BepInEx.Logging.ManualLogSource WriterLog;
    static readonly Type Q=typeof(ImageLoaderThreaded.QueuedImage);
    static readonly MethodInfo DiskPath=AccessTools.Method(Q,"GetDiskCachePath");
    static readonly FieldInfo Queued=AccessTools.Field(typeof(ImageLoaderThreaded),"queuedImages"),Pending=AccessTools.Field(typeof(ImageLoaderThreaded),"_pendingQueue"),Processed=AccessTools.Field(typeof(ImageLoaderThreaded),"_processedQueue"), Real=AccessTools.Field(typeof(ImageLoaderThreaded),"numRealQueuedImages");
    static readonly FieldInfo PendingLock=AccessTools.Field(typeof(ImageLoaderThreaded),"_pendingLock"),ProcessedLock=AccessTools.Field(typeof(ImageLoaderThreaded),"_processedLock");
    ConfigEntry<bool> record,autoWarm;
    bool autoAttempted;
    string profilePath,runPath,stopPath;
    static readonly FieldInfo WorkerTasks=AccessTools.Field(typeof(ImageLoaderThreaded),"imageLoaderTasks");
    Harmony h;
    float nextPoll,nextSave,startAt,deadline,idleSince=-1;
    int savePending;
    int remaining,warmed,skipped,failed,index;
    List<Profile> batch;
    ImageLoaderThreaded.QueuedImage active;
    string activePath;
    long expected;
    bool complete, started;
    float stableSince=-1;
    readonly string prefix="[texture-warm] ";
    void Awake(){
        record=Config.Bind("CacheWarm","RecordObservedRequests",true,"Record bounded local compressed/mipmapped request profiles. No texture processing starts during VR.");
        autoWarm=Config.Bind("CacheWarm","AutoWarmDesktopIdle",true,"One bounded native warm pass (up to two missing observed requests) in explicit desktop mode after 30 seconds of system input idle. Never starts VaM or warms in VR. ");
        profilePath=Path.Combine(Paths.ConfigPath,"vam.texture.cachewarm.requests");
        runPath=Path.Combine(Paths.ConfigPath,"vam.texture.cachewarm.run");
        stopPath=Path.Combine(Paths.ConfigPath,"vam.texture.cachewarm.stop");
        try{Load();
            if(DiskPath==null || Queued==null || Pending==null || Processed==null || Real==null || PendingLock==null || ProcessedLock==null)throw new InvalidOperationException("native queue shape unavailable");
            h=new Harmony("vam.texture.cachewarm.capture");
            h.Patch(DiskPath,postfix:new HarmonyMethod(typeof(Plugin).GetMethod("Observed",BindingFlags.Public|BindingFlags.Static)));
            InstallAtomicWriter();
            capture=record.Value;
            startAt=Time.realtimeSinceStartup+15;
            started=true;
            Logger.LogInfo(prefix+"ready; "+Records.Count+" profiles; automatic native atomic cache publication; bounded desktop-idle warm only.");
        }catch(Exception e){capture=false;Logger.LogError(prefix+"disabled: "+e.GetType().Name);if(h!=null)h.UnpatchAll(h.Id);}
    }
    public static void Observed(ImageLoaderThreaded.QueuedImage __instance,string __result){
        if(!capture || !Profile.Eligible(__instance) || String.IsNullOrEmpty(__result))return;
        try{var p=Profile.From(__instance,Path.GetFileName(__result));
            lock(Gate){Profile old;
                if(Records.TryGetValue(p.Key,out old)){
                    if(!old.Same(p)&&!old.Blocked){old.Blocked=true;dirty=true;}
                }else if(Records.Count<Limit){Records.Add(p.Key,p);dirty=true;}
            }
        }catch{}
    }
    void Load(){
        if(!File.Exists(profilePath))return;
        using(var r=new BinaryReader(File.OpenRead(profilePath),Encoding.UTF8)){
            if(r.ReadInt32()!=0x57414D31)throw new InvalidDataException();
            int n=r.ReadInt32();if(n<0||n>Limit)throw new InvalidDataException();
            for(int i=0;i<n;i++){Profile p=Profile.Read(r);if(!Records.ContainsKey(p.Key))Records.Add(p.Key,p);}
        }
    }
    void Save(){
        List<Profile> data;
        lock(Gate){if(!dirty)return;data=new List<Profile>(Records.Values);dirty=false;}
        string temp=profilePath+".tmp";
        try{
            using(var w=new BinaryWriter(File.Create(temp),Encoding.UTF8)){
                w.Write(0x57414D31);w.Write(data.Count);foreach(var p in data)p.Write(w);
            }
            if(File.Exists(profilePath))File.Replace(temp,profilePath,null);else File.Move(temp,profilePath);
        }catch(Exception e){lock(Gate)dirty=true;Logger.LogWarning(prefix+"profile save failed: "+e.GetType().Name);}
    }
    void InstallAtomicWriter(){
        try {
            Type closure=null;MethodInfo method=null;
            foreach(var t in Q.GetNestedTypes(BindingFlags.NonPublic|BindingFlags.Public)){
                var candidate=t.GetMethod("<Finish>b__0",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
                if(candidate==null)continue;
                if(method!=null)throw new InvalidOperationException("ambiguous writer");
                method=candidate;closure=t;
            }
            if(method==null||method.ReturnType!=typeof(void)||method.GetParameters().Length!=1||method.GetParameters()[0].ParameterType!=typeof(object))throw new InvalidOperationException("writer mismatch");
            var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            WriterPath=closure.GetField("cachePath",flags);WriterMeta=closure.GetField("contents",flags);WriterBytes=closure.GetField("rawTextureData2",flags);
            if(WriterPath==null||WriterMeta==null||WriterBytes==null||WriterPath.FieldType!=typeof(string)||WriterMeta.FieldType!=typeof(string)||WriterBytes.FieldType!=typeof(byte[]))throw new InvalidOperationException("writer fields mismatch");
            var patches=Harmony.GetPatchInfo(method);
            if(patches!=null&&(patches.Prefixes.Count>0||patches.Transpilers.Count>0))throw new InvalidOperationException("writer already modified");
            WriterLog=Logger;
            h.Patch(method,prefix:new HarmonyMethod(typeof(Plugin).GetMethod("AtomicWritePrefix",BindingFlags.Public|BindingFlags.Static)));
            Logger.LogInfo(prefix+"native cache writer atomic publication enabled.");
        } catch(Exception e){Logger.LogWarning(prefix+"native writer left unchanged: "+e.GetType().Name);}
    }
    public static bool AtomicWritePrefix(object __instance){
        string path,meta;byte[] bytes;
        try{path=(string)WriterPath.GetValue(__instance);meta=(string)WriterMeta.GetValue(__instance);bytes=(byte[])WriterBytes.GetValue(__instance);}
        catch{return true;}
        if(!AtomicCache.Eligible(path,meta,bytes))return true;
        try{AtomicCache.Write(path,meta,bytes);}
        catch(Exception e){if(WriterLog!=null)WriterLog.LogWarning("[texture-warm] atomic cache publication failed: "+e.GetType().Name);}
        return false;
    }
    [StructLayout(LayoutKind.Sequential)]struct LastInput {public uint cbSize,dwTime;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput data);
    static bool UserIdle(){
        try{var data=new LastInput();data.cbSize=(uint)Marshal.SizeOf(typeof(LastInput));return GetLastInputInfo(ref data)&&unchecked((uint)Environment.TickCount-data.dwTime)>=30000;}
        catch{return false;}
    }
    static bool Desktop(){
        try{
            var a=Environment.GetCommandLineArgs();bool explicitDesktop=false;for(int i=0;i+1<a.Length;i++)if(String.Equals(a[i],"-vrmode",StringComparison.OrdinalIgnoreCase)&&String.Equals(a[i+1],"None",StringComparison.OrdinalIgnoreCase)){explicitDesktop=true;break;} return explicitDesktop && !UnityEngine.XR.XRSettings.enabled && !UnityEngine.XR.XRDevice.isPresent;
        }catch{return false;}
    }
    static int Count(object q){if(q==null)return -1;var p=q.GetType().GetProperty("Count");return p==null?-1:(int)p.GetValue(q,null);}
    static bool Empty(ImageLoaderThreaded loader){
        try{
            if(loader==null || (int)Real.GetValue(loader)!=0 || Count(Queued.GetValue(loader))!=0)return false;
            if(WorkerTasks==null)return false;var tasks=WorkerTasks.GetValue(loader) as Array;if(tasks==null)return false;foreach(var task in tasks){if(task==null)return false;var wf=AccessTools.Field(task.GetType(),"working");if(wf==null||(bool)wf.GetValue(task))return false;}
            var pl=PendingLock.GetValue(loader);var cl=ProcessedLock.GetValue(loader);
            // Never wait on loader workers while running this optional task.
            if(!Monitor.TryEnter(pl))return false;
            try{if(Count(Pending.GetValue(loader))!=0)return false;}finally{Monitor.Exit(pl);}
            if(!Monitor.TryEnter(cl))return false;
            try{return Count(Processed.GetValue(loader))==0;}finally{Monitor.Exit(cl);}
        }catch{return false;}
    }
    static bool NotLoading(){
        try{var sc=SuperController.singleton;if(sc==null)return false;
            var t=sc.GetType();var p=AccessTools.Property(t,"isLoading");
            if(p!=null&&p.PropertyType==typeof(bool))return !(bool)p.GetValue(sc,null);
            var f=AccessTools.Field(t,"isLoading");
            return f!=null&&f.FieldType==typeof(bool)&&!(bool)f.GetValue(sc);
        }catch{return false;}
    }
    void End(string reason){
        Logger.LogInfo(prefix+"done: "+reason+"; warmed="+warmed+" skipped="+skipped+" failed="+failed);
        batch=null;remaining=0;active=null;activePath=null;
    }
    void Update(){
        if(!started)return;
        capture=record.Value;
        float now=Time.realtimeSinceStartup;
        if(now>=nextSave){nextSave=now+30;if(Interlocked.CompareExchange(ref savePending,1,0)==0)ThreadPool.QueueUserWorkItem(delegate(object ignored){try{Save();}finally{Interlocked.Exchange(ref savePending,0);}});}
        if(now<startAt||now<nextPoll)return;nextPoll=now+.5f;
        bool desktop=Desktop();
        if(active!=null){
            if(now>=deadline){failed++;End("native completion timed out; no further work. Native task may still finish");return;}
            if(!complete)return;
            if(expected<=0||active.hadError){failed++;End("native request failed");return;}
            try{
                if(AtomicCache.ValidLength(activePath,expected)){
                    if(stableSince<0)stableSince=now;
                    if(now-stableSince>=1){warmed++;Logger.LogInfo(prefix+"valid-length native cache written ("+expected+" bytes)");active=null;activePath=null;idleSince=-1;}
                }else stableSince=-1;
            }catch{stableSince=-1;}
            return;
        }
        if(File.Exists(stopPath)){try{File.Delete(stopPath);}catch{}if(batch!=null)End("stop requested");return;}
        if(batch==null){
            bool manual=File.Exists(runPath); if(!manual&&(!autoWarm.Value||autoAttempted||!desktop||now<60||!UserIdle()||!NotLoading()||!Empty(ImageLoaderThreaded.singleton)))return; int n=2;
            if(manual){try{if(!Int32.TryParse(File.ReadAllText(runPath).Trim(),out n)||n<1||n>8)n=0;File.Delete(runPath);}catch{return;}}else autoAttempted=true;
            if(n==0||!desktop){Logger.LogWarning(prefix+"command refused: expected 1-8 requests and no active XR device/runtime.");return;}
            lock(Gate)batch=new List<Profile>(Records.Values);
            remaining=n;warmed=skipped=failed=index=0;idleSince=-1;deadline=now+120;
            Logger.LogInfo(prefix+"desktop idle run accepted; "+n+" maximum native completions, "+batch.Count+" observed profiles.");
        }
        if(!desktop){End("XR active; no new native tasks");return;}
        if(remaining<=0||index>=batch.Count){End("limit or profile end reached");return;}
        var loader=ImageLoaderThreaded.singleton;
        if(!UserIdle()||!NotLoading()||!Empty(loader)){idleSince=-1;if(now>=deadline)End("desktop not idle");return;}
        if(idleSince<0){idleSince=now;return;}if(now-idleSince<3)return;
        // Check at most eight candidates each poll, no long library walk on one frame.
        for(int i=0;i<8&&index<batch.Count;i++){
            Profile p=batch[index++];
            if(p.Blocked){skipped++;continue;}
            try{
                var q=p.Make();
                string disk=(string)DiskPath.Invoke(q,null);
                if(String.IsNullOrEmpty(disk)||!String.Equals(Path.GetFileName(disk),p.Key,StringComparison.Ordinal)||loader.IsTextureCached(q.cacheSignature)){skipped++;continue;}
                if(File.Exists(disk)||File.Exists(disk+"meta")){if(!AtomicCache.ValidExisting(disk))failed++;skipped++;continue;}
                // Preserve native settings and callback/queue ordering. A normal native
                // preload owns its texture via VaM's own lifecycle, not this plugin.
                active=q;activePath=disk;expected=0;complete=false;stableSince=-1;
                q.callback=OnCompleted;remaining--;deadline=now+120;
                loader.PreloadImage(q);
                Logger.LogInfo(prefix+"one native preload queued; others wait.");
                return;
            }catch(Exception e){failed++;Logger.LogWarning(prefix+"candidate skipped: "+e.GetType().Name);active=null;activePath=null;End("native dispatch failure");return;}
        }
    }
    void OnCompleted(ImageLoaderThreaded.QueuedImage q){
        if(!System.Object.ReferenceEquals(q,active))return;
        try{
            if(q.tex!=null)expected=Profile.Expected(q.tex.width,q.tex.height,q.tex.mipmapCount,q.tex.format.ToString());
        }catch{expected=0;}
        complete=true;
    }
    void OnDestroy(){capture=false;if(Interlocked.CompareExchange(ref savePending,1,0)==0)try{Save();}finally{Interlocked.Exchange(ref savePending,0);}if(h!=null)h.UnpatchAll(h.Id);}
}
public static class AtomicCache {
    static readonly object[] Stripes=MakeStripes();
    static object[] MakeStripes(){var a=new object[32];for(int i=0;i<a.Length;i++)a[i]=new object();return a;}
    public static bool Eligible(string path,string meta,byte[] bytes){return !String.IsNullOrEmpty(path)&&path.EndsWith(".vamcache",StringComparison.OrdinalIgnoreCase)&&!String.IsNullOrEmpty(meta)&&bytes!=null&&bytes.Length>0;}
    public static bool Write(string path,string meta,byte[] bytes){
        if(!Eligible(path,meta,bytes))return false;
        lock(Stripes[(StringComparer.OrdinalIgnoreCase.GetHashCode(System.IO.Path.GetFullPath(path))&Int32.MaxValue)%Stripes.Length]){
            if(File.Exists(path))return false; if(File.Exists(path+"meta")&&File.ReadAllText(path+"meta")!=meta)return false;
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllBytes(tmp,bytes);File.WriteAllText(tmp+"meta",meta);
                if(new FileInfo(tmp).Length!=bytes.LongLength)throw new IOException("incomplete raw staging");
                if(File.Exists(path))return false; if(File.Exists(path+"meta")&&File.ReadAllText(path+"meta")!=meta)return false;
                if(!File.Exists(path+"meta"))File.Move(tmp+"meta",path+"meta");File.Move(tmp,path);return true;
            }finally{if(File.Exists(tmp))File.Delete(tmp);if(File.Exists(tmp+"meta"))File.Delete(tmp+"meta");}
        }
    }
    public static bool ValidLength(string path,long expected){
        return expected>0&&File.Exists(path)&&File.Exists(path+"meta")&&new FileInfo(path).Length==expected&&ValidExisting(path);
    }
    public static bool ValidExisting(string path){
        try{
            if(!File.Exists(path)||!File.Exists(path+"meta")||new FileInfo(path+"meta").Length>4096)return false;
            string meta=File.ReadAllText(path+"meta");
            var f=Regex.Match(meta,"\"format\"\\s*:\\s*\"([A-Za-z0-9]+)\"");
            var w=Regex.Match(meta,"\"width\"\\s*:\\s*\"?(\\d+)");
            var h=Regex.Match(meta,"\"height\"\\s*:\\s*\"?(\\d+)");
            if(!f.Success||!w.Success||!h.Success)return false;int wi=Int32.Parse(w.Groups[1].Value),he=Int32.Parse(h.Groups[1].Value);
            int full=1;for(int n=Math.Max(wi,he);n>1;n/=2)full++;
            long len=new FileInfo(path).Length;return len>0&&(len==Profile.Expected(wi,he,full,f.Groups[1].Value)||len==Profile.Expected(wi,he,1,f.Groups[1].Value));
        }catch{return false;}
    }
}
public sealed class Profile {
    public string Key,Path;
    public int Bits,W,H,Format;
    public float Bump;
    public bool Blocked;
    public static bool Eligible(ImageLoaderThreaded.QueuedImage q){
        return q!=null&&!q.isThumbnail&&!q.isPreload&&!q.skipCache&&!q.forceReload&&!q.cancel&&!q.processed&&!q.preprocessed&&!q.useWebCache&&q.webRequest==null&&q.compress&&q.createMipMaps&&!String.IsNullOrEmpty(q.imgPath)&&q.imgPath.IndexOf("://",StringComparison.Ordinal)<0;
    }
    public static Profile From(ImageLoaderThreaded.QueuedImage q,string key){
        return new Profile{Key=key,Path=q.imgPath,W=q.width,H=q.height,Format=(int)q.textureFormat,Bump=q.bumpStrength,
            Bits=(q.compress?1:0)|(q.createMipMaps?2:0)|(q.linear?4:0)|(q.isNormalMap?8:0)|(q.createAlphaFromGrayscale?16:0)|(q.createNormalFromBump?32:0)|(q.invert?64:0)|(q.setSize?128:0)|(q.fillBackground?256:0)};
    }
    public bool Same(Profile p){return Path==p.Path&&Bits==p.Bits&&W==p.W&&H==p.H&&Format==p.Format&&Bump==p.Bump;}
    bool Flag(int bit){return (Bits&bit)!=0;}
    public ImageLoaderThreaded.QueuedImage Make(){
        return new ImageLoaderThreaded.QueuedImage{imgPath=Path,compress=Flag(1),createMipMaps=Flag(2),linear=Flag(4),isNormalMap=Flag(8),createAlphaFromGrayscale=Flag(16),createNormalFromBump=Flag(32),invert=Flag(64),setSize=Flag(128),fillBackground=Flag(256),width=W,height=H,textureFormat=(TextureFormat)Format,bumpStrength=Bump};
    }
    public void Write(BinaryWriter w){w.Write(Key);w.Write(Path);w.Write(Bits);w.Write(W);w.Write(H);w.Write(Format);w.Write(Bump);w.Write(Blocked);}
    public static Profile Read(BinaryReader r){return new Profile{Key=r.ReadString(),Path=r.ReadString(),Bits=r.ReadInt32(),W=r.ReadInt32(),H=r.ReadInt32(),Format=r.ReadInt32(),Bump=r.ReadSingle(),Blocked=r.ReadBoolean()};}
    public static long Expected(int w,int h,int mip,string format){
        if(w<=0||h<=0||w>16384||h>16384||mip<=0||mip>15)return 0;
        int block=format=="DXT1"?8:(format=="DXT5"||format=="BC7")?16:0;
        if(block==0)return 0;
        long n=0;for(int i=0;i<mip;i++){n+=(long)((w+3)/4)*((h+3)/4)*block;w=Math.Max(1,w/2);h=Math.Max(1,h/2);}return n;
    }
}
}
