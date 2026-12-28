using System;
using System.IO;
using System.Collections;
using System.Reflection;
using System.Runtime.Serialization;
class PathFixture {
 static Type fm, vp, vf, vd; static int n;
 const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 static void Ok(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("PASS "+s);}
 static object Call(string name,params object[] args){foreach(var m in fm.GetMethods(All))if(m.Name==name&&m.GetParameters().Length==args.Length)return m.Invoke(null,args);throw new Exception("missing "+name);}
 static void Prop(object o,string name,object v){o.GetType().GetProperty(name,All).GetSetMethod(true).Invoke(o,new object[]{v});}
 static void Index(string field,string key,object obj){var f=fm.GetField(field,All);var d=(IDictionary)f.GetValue(null);if(d==null){d=(IDictionary)Activator.CreateInstance(f.FieldType);f.SetValue(null,d);}d[key]=obj;}
 static string Norm(string p){return (string)Call("NormalizeLoadPath",p);}
 static string Current(){return (string)Call("get_CurrentLoadDir");}
 static void AddPackage(string id){
  object p=FormatterServices.GetUninitializedObject(vp);Prop(p,"Uid",id);
  var path=id+":/Custom/Atom/Person/Appearance";
  object d=FormatterServices.GetUninitializedObject(vd);Prop(d,"Package",p);
  object f=FormatterServices.GetUninitializedObject(vf);Prop(f,"Package",p);Prop(f,"Uid",path+"/Preset_test.vap");
  Index("uidToVarDirectoryEntry",path,d);Index("uidToVarFileEntry",path+"/Preset_test.vap",f);
  Index("packagesByUid",id,p);
 }
 static int Main(string[] a){try{
  string root=a[0];AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>{string filename=new AssemblyName(e.Name).Name+".dll";foreach(string d in new[]{Path.Combine(root,@"VaM_Data\Managed"),Path.Combine(root,@"BepInEx\core")}){string p=Path.Combine(d,filename);if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};
  var asm=Assembly.LoadFrom(Path.Combine(root,@"VaM_Data\Managed\Assembly-CSharp.dll"));
  fm=asm.GetType("MVR.FileManagement.FileManager",true);vp=asm.GetType("MVR.FileManagement.VarPackage",true);vd=asm.GetType("MVR.FileManagement.VarDirectoryEntry",true);vf=asm.GetType("MVR.FileManagement.VarFileEntry",true);
  string prior=Current();string loc=Path.Combine(a[1],"path-fixture","Appearance");Directory.CreateDirectory(loc);string file=Path.Combine(loc,"Preset_test.vap");File.WriteAllText(file,"{}");
  Call("PushLoadDirFromFilePath",file,false);
  Ok(Current().Replace('/','\\').EndsWith("path-fixture\\Appearance",StringComparison.OrdinalIgnoreCase),"native local preset directory");Ok(Norm("./face.png").Replace('/','\\').EndsWith("path-fixture\\Appearance\\face.png",StringComparison.OrdinalIgnoreCase),"native local relative texture resolution");
  Call("PopLoadDir");Ok(Current()==prior,"local source popped to original context");
  AddPackage("Test.SkinA.1");AddPackage("Test.SkinB.2");
  string sa="Test.SkinA.1:/Custom/Atom/Person/Appearance/Preset_test.vap",sb="Test.SkinB.2:/Custom/Atom/Person/Appearance/Preset_test.vap";
  Call("PushLoadDirFromFilePath",sa,false);Ok(Norm("SELF:/Custom/Textures/face.png")=="Test.SkinA.1:/Custom/Textures/face.png","native SELF resolves package A");
  Call("PushLoadDirFromFilePath",sb,false);Ok(Norm("SELF:/Custom/Textures/face.png")=="Test.SkinB.2:/Custom/Textures/face.png","native SELF resolves package B");
  var jsonType=asm.GetType("SimpleJSON.JSON",true);
  var data=jsonType.GetMethod("Parse",All).Invoke(null,new object[]{"{\"storables\":[{\"id\":\"textures\",\"faceDiffuseUrl\":\"SELF:/Custom/Textures/face.png\",\"faceNormalUrl\":\"Test.SkinA.1:/Custom/Textures/normal.png\",\"faceDecalUrl\":\"\"},{\"id\":\"skin\",\"customTexture_MainTex\":\"SELF:/Custom/Textures/skin.png\"},{\"id\":\"hair\",\"faceDiffuseUrl\":\"SELF:/untouched.png\"}]}"});
  var candidate=Assembly.LoadFrom(a[2]);
  var helper=candidate.GetType("Quest3TriggerUI.v1224EmbodyOwner.PresetPathCompatibility",true).GetMethod("NormalizeSkinTexturePaths",All);
  helper.Invoke(null,new object[]{data});
  string committed=data.ToString().Replace(" ","").Replace("\r","").Replace("\n","");
  Ok(committed.Contains("Test.SkinB.2:/Custom/Textures/face.png"),"actual candidate qualifies SELF to source B before async");
  Ok(committed.Contains("Test.SkinA.1:/Custom/Textures/normal.png"),"explicit other VAR path retained");
  Ok(committed.Contains("Test.SkinB.2:/Custom/Textures/skin.png"),"skin material custom texture qualified");
  Ok(committed.Contains("SELF:/untouched.png"),"non-skin fields untouched");
  Ok(Norm("Test.SkinA.1:/Custom/Textures/face.png")=="Test.SkinA.1:/Custom/Textures/face.png","explicit other VAR unchanged");
  Call("PopLoadDir");Ok(Norm("SELF:/Custom/Textures/face.png")=="Test.SkinA.1:/Custom/Textures/face.png","restore previous package context");
  Call("PopLoadDir");Ok(Current()==prior,"all source contexts popped");
  Console.WriteLine("NATIVE_PATH_FIXTURE_PASS "+n);return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
