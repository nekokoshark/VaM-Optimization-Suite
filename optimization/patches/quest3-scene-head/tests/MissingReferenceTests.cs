
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using SimpleJSON;
using Quest3TriggerUI;
class MissingReferenceTests {
 static int checks;
 static void Check(bool b,string message){checks++;if(!b)throw new Exception(message);}
 static DAZMorph Make(DAZMorphBank bank,string uid,string name,int vertex,float value){
 var m=new DAZMorph{uid=uid,morphName=name,displayName=name,morphValue=value,deltas=new[]{new DAZMorphVertex{vertex=vertex,delta=new Vector3(.1f,0,0)}},numDeltas=1,deltasLoaded=true};bank.AddMorphUsingSubBanks(m);return m;
 }
 static void Save(string path,params object[] values){
 var root=new JSONClass(); var ss=new JSONArray(); var g=new JSONClass();g["id"]="geometry";var rows=new JSONArray();
 for(int i=0;i<values.Length;i+=3){var r=new JSONClass();r["uid"]=(string)values[i];r["name"]=(string)values[i+1];r["value"].AsFloat=(float)values[i+2];rows.Add(r);}
 g["morphs"]=rows;ss.Add(g);root["storables"]=ss;File.WriteAllText(path,root.ToString());
 }
 static void Equal(float a,float b,string msg){Check(Math.Abs(a-b)<.000001f,msg);}
 static int Main(string[] args){
 AppDomain.CurrentDomain.AssemblyResolve+=delegate(object o,ResolveEventArgs e){string p=Path.Combine(Path.Combine(Environment.GetEnvironmentVariable("VAM_ROOT"),"VaM_Data","Managed"),new System.Reflection.AssemblyName(e.Name).Name+".dll");return File.Exists(p)?System.Reflection.Assembly.LoadFrom(p):null;};
 try { return Run(args); }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
 static int Run(string[] args){
 string dir=args[0];Directory.CreateDirectory(dir);var bank=new DAZMorphBank{autoImportFolder=dir+"/female"};
 var a=new Atom{selector=new DAZCharacterSelector{morphBank1=bank}};SuperController.singleton.atom=a;
 var oldHead=Make(bank,"oldFace","oldFace",61,1);var oldBody=Make(bank,"oldBody","oldBody",0,1);var newHead=Make(bank,"creator.head.2:/Custom/Head.vmi","newFace",61,0);
 var wrong=Make(bank,"other.creator.1:/Custom/Missing.vmi","missing",61,.2f);
 var newBody=Make(bank,"creator.body.1:/Custom/Body.vmi","newBody",0,0);
 var disabled=Make(bank,"disabled","disabled",61,0);disabled.disable=true;
 var duplicate1=Make(bank,"first","duplicate",61,0);var duplicate2=Make(bank,"second","duplicate",61,0);
 var path=dir+"/test.vap";
 Save(path,newHead.uid,newHead.displayName,0.8f,newBody.uid,newBody.displayName,0.5f,"creator.missing.1:/Custom/Missing.vmi","missing",1f,"disabled","disabled",1f,"","duplicate",0.7f);
 var v=PresetMorphSections.Validate(a,path,true);Check(v["skippedMorphs"].AsInt==3,"three issues logged");Equal(oldHead.morphValue,1,"validate does not edit");
 PresetMorphSections.Apply(a,path,true);Equal(newHead.morphValue,.8f,"head updated");Equal(oldBody.morphValue,1,"body unchanged");Equal(newBody.morphValue,0,"incoming body ignored");Equal(wrong.morphValue,0,"no same-name wrong UID substitution");Equal(duplicate1.morphValue,0,"ambiguity does not assign");Equal(duplicate2.morphValue,0,"ambiguity does not assign");Check(Quest3TriggerUIPlugin.Log.Last.Contains("creator.missing.1"),"warning recorded");
 PresetMorphSections.Apply(a,path,true);Equal(newHead.morphValue,.8f,"repeat stable");
 Save(path,newBody.uid,newBody.displayName,1f,"creator.missing.1:/Custom/Missing.vmi","missing",1f);
 bool failed=false;try{PresetMorphSections.Apply(a,path,true);}catch(InvalidOperationException){failed=true;}
 Check(failed,"no resolved target-side morph => fail");Equal(newHead.morphValue,.8f,"head preserved when partial target missing");
 Save(path,newBody.uid,newBody.displayName,1f);
 PresetMorphSections.Apply(a,path,true);Equal(newHead.morphValue,0,"valid no-face preset still clears previous face");Equal(oldBody.morphValue,1,"body still retained");
 Console.WriteLine("MISSING_REFERENCE_TEST_PASS checks="+checks+" partial=True exactUid=True noSideGuard=True repeated=True");return 0;
 }
}
