using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using SimpleJSON;
class SkinFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("PASS "+s);}
 static JSONClass Row(string id){var x=new JSONClass();x["id"]=id;return x;}
 static JSONClass Input(bool hasSkin, bool hasTextures, bool packaged){
   var root=new JSONClass();root["storables"]=new JSONArray();var rows=root["storables"].AsArray;
   var geo=Row("geometry");geo["character"]="Base B";geo["morphs"]=new JSONArray();geo["clothing"]=new JSONArray();geo["hair"]=new JSONArray();rows.Add(geo);
   if(hasSkin){var skin=Row("skin");skin["Skin Color"]="test";rows.Add(skin);}
   if(hasTextures){var tex=Row("textures");foreach(string part in new[]{"face","torso","limbs","genitals"})foreach(string mode in new[]{"Diffuse","Normal","Specular","Gloss","Decal","Detail"})tex[part+mode+"Url"]=(packaged?"SELF:/Custom/Textures/":"Custom/Textures/")+part+mode+".png";tex["faceDecalUrl"]="";tex["autoBlendGenitalTextures"].AsBool=true;rows.Add(tex);}
   foreach(string id in new[]{"teeth","tongue","mouth","irises","sclera","lacrimals","hair","clothing","pluginManager"})rows.Add(Row(id));
   return root;
 }
 static Dictionary<string,JSONClass> Rows(JSONClass data){var dict=new Dictionary<string,JSONClass>();foreach(JSONNode x in data["storables"].AsArray)dict.Add(x["id"].Value,x.AsObject);return dict;}
 static int Main(string[] args){try{
  string game=args[1];AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>{string dep=new AssemblyName(e.Name).Name+".dll";foreach(string d in new[]{Path.Combine(game,@"VaM_Data\Managed"),Path.Combine(game,@"BepInEx\core")}){string p=Path.Combine(d,dep);if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};
  var asm=Assembly.LoadFrom(args[0]);var type=asm.GetType("Quest3TriggerUI.v1224EmbodyOwner.SceneQuickActions",true);var method=type.GetMethod("ExtractSkinPreset",BindingFlags.Static|BindingFlags.NonPublic);
  foreach(bool packaged in new[]{false,true}){
    var input=Input(true,true,packaged);var expected=Rows(input);var data=(JSONClass)method.Invoke(null,new object[]{input});var actual=Rows(data);
    Check(actual.Count==6&&actual.ContainsKey("geometry")&&actual.ContainsKey("skin")&&actual.ContainsKey("textures")&&actual.ContainsKey("teeth")&&actual.ContainsKey("tongue")&&actual.ContainsKey("mouth"),"skin-only domain "+packaged);
    Check(actual["geometry"].Count==2&&actual["geometry"]["character"].Value=="Base B","geometry character only; morph hair clothes untouched "+packaged);
    Check(actual["textures"].ToString()==expected["textures"].ToString(),"all 24 regional map URL fields + blend and explicit empty retained "+packaged);
    Check(data["setUnlistedParamsToDefault"].AsBool,"native skin default reset remains "+packaged);
  }
  Check(method.Invoke(null,new object[]{Input(false,true,false)})==null,"missing skin is rejected");
  Check(!Rows((JSONClass)method.Invoke(null,new object[]{Input(true,false,false)})).ContainsKey("textures"),"no fabricated texture data");
  var helper=asm.GetType("Quest3TriggerUI.v1224EmbodyOwner.PresetPathCompatibility",true).GetMethod("LoadFilteredSkin",BindingFlags.NonPublic|BindingFlags.Static);
  Check(helper!=null&&helper.GetParameters().Length==4,"exact source loader available");
  try{helper.Invoke(null,new object[]{null,null,"",null});throw new Exception("should reject");}catch(TargetInvocationException e){Check(e.InnerException is InvalidOperationException,"missing target rejected before file context");}
  Console.WriteLine("SKIN_FIXTURE_PASS "+n);return 0;
 } catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
