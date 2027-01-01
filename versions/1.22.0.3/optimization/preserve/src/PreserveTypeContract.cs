using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using Mono.Cecil;
namespace VaM.Memory {
 public static class PreserveTypeContract {
  public static readonly Dictionary<string,string[]> Groups=new Dictionary<string,string[]> {
   {"AllocatedObjectRetirement",new[]{"MVR.ObjectAllocator","DAZSkinV2","DAZSkinWrap","CubicBezierCurve"}},
   {"FailedAssetOperationRetirement",new[]{"AssetBundles.AssetBundleLoadAssetOperationFull","AssetBundles.AssetBundleLoadLevelOperation","AssetBundles.AssetBundleLoadManifestOperation"}},
   {"ZipEntryLookup",new string[0]},
   {"MorphTargetStringReuse",new[]{"DAZMorph","DAZMorphFormula"}},
   {"DependencyErrorPropagation",new[]{"AssetBundles.AssetBundleManager","AssetBundles.LoadedAssetBundle"}},
   {"AudioEncodedStream",new[]{"URLAudioClipManager","MVR.FileManagement.FileEntry","MVR.FileManagement.FileManager","MVR.FileManagement.VarFileEntry"}},
   {"TextureScratchLifetime",new[]{"ImageLoaderThreaded","ImageLoaderThreaded/QueuedImage"}},
   {"BumpNormalRowConverter",new[]{"ImageLoaderThreaded","ImageLoaderThreaded/QueuedImage"}}
  };
  // Compare exact original type code and layout, independently of container hash.
  // Never use this to certify a different UnityPlayer/Mono or remove script security checks.
  public static string Digest(TypeDefinition t){
   var b=new StringBuilder();
   Action<object> add=x=>{string s=x==null?"":x.ToString(); b.Append(s.Length).Append(':').Append(s).Append(';');};
   add(t.FullName);add((int)t.Attributes);add(t.BaseType==null?"":t.BaseType.FullName);add(t.ClassSize);add(t.PackingSize);
   foreach(var i in t.Interfaces) add(i.InterfaceType.FullName);
   foreach(var g in t.GenericParameters){add(g.FullName);add((int)g.Attributes);foreach(var c in g.Constraints)add(c.FullName);}
   foreach(var f in t.Fields){add(f.FullName);add((int)f.Attributes);add(f.Offset);add(f.HasConstant?f.Constant:null);if(f.InitialValue!=null)add(BitConverter.ToString(f.InitialValue));}
   foreach(var p in t.Properties){add(p.FullName);add(p.GetMethod==null?null:p.GetMethod.FullName);add(p.SetMethod==null?null:p.SetMethod.FullName);}
   foreach(var e in t.Events){add(e.FullName);add(e.AddMethod==null?null:e.AddMethod.FullName);add(e.RemoveMethod==null?null:e.RemoveMethod.FullName);}
   foreach(var m in t.Methods){
    add(m.FullName);add((int)m.Attributes);add((int)m.ImplAttributes);
    foreach(var p in m.Parameters){add(p.ParameterType.FullName);add((int)p.Attributes);add(p.HasConstant?p.Constant:null);}
    foreach(var g in m.GenericParameters){add(g.FullName);add((int)g.Attributes);foreach(var c in g.Constraints)add(c.FullName);}
    if(!m.HasBody){add("no-body");continue;}
    add(m.Body.InitLocals);add(m.Body.MaxStackSize);
    foreach(var v in m.Body.Variables)add(v.VariableType.FullName);
    foreach(var h in m.Body.ExceptionHandlers){add(h.HandlerType);add(h.TryStart);add(h.TryEnd);add(h.HandlerStart);add(h.HandlerEnd);add(h.FilterStart);add(h.CatchType==null?null:h.CatchType.FullName);}
    foreach(var i in m.Body.Instructions)add(i.ToString());
   }
   using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()))).Replace("-","");
  }
  public static Dictionary<string,string> Read(string assembly){
   using(var a=AssemblyDefinition.ReadAssembly(assembly)){
    if(a.Name.Name!="Assembly-CSharp")throw new InvalidOperationException("Unexpected managed assembly identity");
    var names=new HashSet<string>(Groups.Values.SelectMany(x=>x));
    return a.MainModule.GetTypes().Where(t=>names.Contains(t.FullName)).ToDictionary(t=>t.FullName,t=>Digest(t));
   }
  }
  public static bool Match(string group,Dictionary<string,string> observed,Dictionary<string,string> expected){
   return Groups[group].All(n=>expected.ContainsKey(n)&&observed.ContainsKey(n)&&String.Equals(expected[n],observed[n],StringComparison.Ordinal));
  }
 }
}
