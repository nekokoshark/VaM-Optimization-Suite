using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using SimpleJSON;
using MVR.FileManagement;
class AsyncSkinFixture {
 static int n;
 const BindingFlags All=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
 class TextureProbe : JSONStorable {
   public string face,normal,decal;
   public bool appear,phys;
   public override void RestoreFromJSON(JSONClass jc,bool restorePhysical,bool restoreAppearance,JSONArray jca,bool setMissingToDefault) {
     face=jc["faceDiffuseUrl"].Value;normal=jc["faceNormalUrl"].Value;decal=jc["faceDecalUrl"].Value;appear=restoreAppearance;phys=restorePhysical;
   }
   public override void LateRestoreFromJSON(JSONClass jc,bool restorePhysical,bool restoreAppearance,bool setMissingToDefault) {}
 }
 static void Ok(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("PASS "+s);}
 static JSONClass Skin(string face,string normal,string decal){
   var j=new JSONClass();var arr=new JSONArray();j["storables"]=arr;var tx=new JSONClass();tx["id"]="textures";tx["faceDiffuseUrl"]=face;tx["faceNormalUrl"]=normal;tx["faceDecalUrl"]=decal;arr.Add(tx);var skin=new JSONClass();skin["id"]="skin";skin["customTexture_MainTex"]="./custom.png";skin["Skin Color"]="UNCHANGED";arr.Add(skin);return j;
 }
 static void SimulateLateRestore(Atom atom,TextureProbe tex){
   var saved=(JSONClass)typeof(Atom).GetField("lastRestoredData",All).GetValue(atom);
   bool physical=(bool)typeof(Atom).GetField("lastRestorePhysical",All).GetValue(atom);
   bool appearance=(bool)typeof(Atom).GetField("lastRestoreAppearance",All).GetValue(atom);
   foreach(JSONNode node in saved["storables"].AsArray)if(node["id"].Value=="textures"){
      tex.RestoreFromJSON(node.AsObject,physical,appearance,null,true);return;
   }
   tex.RestoreFromJSON(new JSONClass(),physical,appearance,null,true);
 } static int Run(string[] args){
   var asm=Assembly.LoadFrom(args[0]);var helper=asm.GetType("Quest3TriggerUI.v1224EmbodyOwner.PresetPathCompatibility",true).GetMethod("NormalizeSkinTexturePaths",All);
   var atom=(Atom)FormatterServices.GetUninitializedObject(typeof(Atom));var tex=(TextureProbe)FormatterServices.GetUninitializedObject(typeof(TextureProbe));typeof(JSONStorable).GetField("overrideId",All).SetValue(tex,"textures");
   var old=Skin("Custom/old.png","Custom/oldnormal.png","");
   atom.SetLastRestoredData(old,true,false);SimulateLateRestore(atom,tex);
   Ok(tex.face=="Custom/old.png"&&tex.appear&&!tex.phys,"native snapshot + modeled delayed lookup reproduce old texture source before commit");
   string dir=Path.Combine(args[2],"async-fixture","Appearance");Directory.CreateDirectory(dir);string file=Path.Combine(dir,"Preset_test.vap");File.WriteAllText(file,"{}");var current=Skin("./new.png","./newnormal.png","");
   string prior=FileManager.CurrentLoadDir;FileManager.PushLoadDirFromFilePath(file,false);
   try{
     helper.Invoke(null,new object[]{current});
     atom.SetLastRestoredData(current,true,false);
     Ok(current["storables"][0]["faceDiffuseUrl"].Value.EndsWith("/Appearance/new.png"),"candidate resolves diffuse URL under selected file");
     Ok(current["storables"][1]["customTexture_MainTex"].Value.EndsWith("/Appearance/custom.png"),"candidate resolves skin material custom texture");
     Ok(current["storables"][1]["Skin Color"].Value=="UNCHANGED","unrelated skin value preserved");
   }finally{FileManager.PopLoadDir();}
   Ok(FileManager.CurrentLoadDir==prior,"temporary context restored");
   SimulateLateRestore(atom,tex);
   Ok(tex.face.EndsWith("/Appearance/new.png")&&tex.normal.EndsWith("/Appearance/newnormal.png"),"modeled delayed lookup reads committed new paths after context popped");
   Ok(tex.appear&&!tex.phys&&tex.decal=="","appearance-only flags and explicit clearing preserved");
   atom.SetLastRestoredData(old,true,false);SimulateLateRestore(atom,tex);Ok(tex.face=="Custom/old.png","undo restores previous skin in delayed callback");
   Console.WriteLine("ASYNC_SKIN_FIXTURE_PASS "+n);return 0;
 }
 static int Main(string[] args){try{
  string game=args[1];AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>{string dep=new AssemblyName(e.Name).Name+".dll";foreach(string d in new[]{Path.Combine(game,@"VaM_Data\Managed"),Path.Combine(game,@"BepInEx\core")}){string p=Path.Combine(d,dep);if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};return Run(args);
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
