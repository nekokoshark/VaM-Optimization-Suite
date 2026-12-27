using System;using System.IO;using System.Reflection;using VaM.TextureCacheWarm;
class Fixture{
static void Need(bool ok,string what){if(!ok)throw new Exception(what);}
static void Main(string[] args){
var q=new ImageLoaderThreaded.QueuedImage{imgPath="Example.1:/Custom/test.png",compress=true,createMipMaps=true,linear=true,isNormalMap=true,createAlphaFromGrayscale=true,createNormalFromBump=true,invert=true,setSize=true,fillBackground=true,width=8192,height=8192,bumpStrength=.75f};
Need(Profile.Eligible(q),"eligible");
var p=Profile.From(q,"test_123_456_8192_8192_C_L_N_A_BN_0.75_I.vamcache");
var m=new MemoryStream();using(var w=new BinaryWriter(m)){p.Write(w);w.Flush();var data=m.ToArray();
var r=new BinaryReader(new MemoryStream(data));var p2=Profile.Read(r);Need(p.Key==p2.Key&&p.Same(p2),"roundtrip");Need(p.Same(Profile.From(p2.Make(),p.Key)),"all input flags reproduced");p2.Path="Other.1:/Custom/test.png";Need(!p.Same(p2),"collision separated");}
q.isPreload=true;Need(!Profile.Eligible(q),"no recapture");q.isPreload=false;q.imgPath="https://example.invalid/a.png";Need(!Profile.Eligible(q),"no web");
Need(Profile.Expected(8192,8192,14,"DXT5")==89478512,"DXT5 full mips");Need(Profile.Expected(8192,8192,14,"BC7")==89478512,"BC7 full mips");Need(Profile.Expected(8192,8192,14,"DXT1")==44739256,"DXT1 full mips");Need(Profile.Expected(8192,8192,14,"RGBA32")==0,"unknown reject");
var t=typeof(SuperController);var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;var prop=t.GetProperty("isLoading",flags);var field=t.GetField("isLoading",flags);Need((prop!=null&&prop.PropertyType==typeof(bool))||(field!=null&&field.FieldType==typeof(bool)),"actual load guard shape");
var task=typeof(ImageLoaderThreaded).GetNestedType("ImageLoaderTaskInfo",BindingFlags.Public|BindingFlags.NonPublic);foreach(var f in task.GetFields(flags))Console.WriteLine("TASKFIELD "+f.Name+" "+f.FieldType);
AtomicTest(args[0]); NativeWriterSmoke(args[0]);
Console.WriteLine("WARM_PROFILE_PASS exact flags, roundtrip, collision, nonweb/exclusions, compressed sizes, actual SuperController.isLoading shape.");
}
static void AtomicTest(string directory){
    Directory.CreateDirectory(directory);
    string p=Path.Combine(directory,"concurrent.vamcache");
    string meta="{\"width\":\"8\",\"height\":\"8\",\"format\":\"DXT5\"}";
    byte[] data=new byte[112];for(int i=0;i<data.Length;i++)data[i]=(byte)(i*3);
    int writes=0;var threads=new System.Threading.Thread[8];
    for(int i=0;i<threads.Length;i++){threads[i]=new System.Threading.Thread(delegate(){if(AtomicCache.Write(p,meta,data))System.Threading.Interlocked.Increment(ref writes);});threads[i].Start();}
    foreach(var thread in threads)thread.Join();
    Need(writes==1&&AtomicCache.ValidLength(p,112),"one atomic publisher and exact size");
    var actual=File.ReadAllBytes(p);for(int i=0;i<data.Length;i++)Need(actual[i]==data[i],"exact bytes");
    Need(File.ReadAllText(p+"meta")==meta,"exact metadata");
    Need(!AtomicCache.Write(p,"other",new byte[8]),"existing untouched");
    string partial=Path.Combine(directory,"meta-only.vamcache");File.WriteAllText(partial+"meta",meta);
    Need(AtomicCache.Write(partial,meta,data)&&AtomicCache.ValidLength(partial,112),"matching orphan metadata resumes");
    string conflicting=Path.Combine(directory,"conflict.vamcache");File.WriteAllText(conflicting+"meta","unknown");
    Need(!AtomicCache.Write(conflicting,meta,data)&&!File.Exists(conflicting)&&File.ReadAllText(conflicting+"meta")=="unknown","conflicting metadata untouched");
    string invalid=Path.Combine(directory,"invalid.vamcache");File.WriteAllBytes(invalid,new byte[3]);File.WriteAllText(invalid+"meta",meta);
    Need(!AtomicCache.ValidExisting(invalid)&&!AtomicCache.Write(invalid,meta,data)&&new FileInfo(invalid).Length==3,"invalid preexisting raw untouched");
    Need(Directory.GetFiles(directory,"*.tmp*").Length==0,"no staging debris");
    Console.WriteLine("ATOMIC_CACHE_PASS concurrent same key, exact bytes/meta, valid length, matching orphan resume, conflicting/invalid preserved, no temp debris");
}static void NativeWriterSmoke(string directory){
    const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    var q=typeof(ImageLoaderThreaded.QueuedImage);Type closure=null;MethodInfo actual=null;
    foreach(var t in q.GetNestedTypes(BindingFlags.NonPublic|BindingFlags.Public)){var m=t.GetMethod("<Finish>b__0",flags);if(m!=null){Need(actual==null,"unique native writer");actual=m;closure=t;}}
    Need(actual!=null&&closure!=null,"native writer exists");
    var path=closure.GetField("cachePath",flags);var meta=closure.GetField("contents",flags);var bytes=closure.GetField("rawTextureData2",flags);
    var plugin=typeof(Plugin);const BindingFlags stat=BindingFlags.NonPublic|BindingFlags.Static;
    plugin.GetField("WriterPath",stat).SetValue(null,path);plugin.GetField("WriterMeta",stat).SetValue(null,meta);plugin.GetField("WriterBytes",stat).SetValue(null,bytes);
    var obj=Activator.CreateInstance(closure,true);string dest=Path.Combine(directory,"native-writer.vamcache");
    string contents="{\"width\":\"8\",\"height\":\"8\",\"format\":\"DXT5\"}";
    byte[] blob=new byte[112];blob[111]=231;path.SetValue(obj,dest);meta.SetValue(obj,contents);bytes.SetValue(obj,blob);
    var harmony=new HarmonyLib.Harmony("vam.warm.fixture.actual");
    harmony.Patch(actual,prefix:new HarmonyLib.HarmonyMethod(plugin.GetMethod("AtomicWritePrefix")));
    actual.Invoke(obj,new object[]{null});Need(AtomicCache.ValidLength(dest,112)&&File.ReadAllBytes(dest)[111]==231,"actual Harmony native closure invocation");
    harmony.UnpatchAll(harmony.Id);
    Console.WriteLine("NATIVE_WRITER_HARMONY_PASS actual Unity Mono native closure patched/invoked with synthetic cache data");
}}
