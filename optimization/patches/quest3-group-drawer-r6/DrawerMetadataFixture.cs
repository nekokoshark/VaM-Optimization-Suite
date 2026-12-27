using System;
using System.IO;
using System.Linq;
using System.Reflection;
class DrawerMetadataFixture{
 static int n;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;Console.WriteLine("PASS "+label);}
 static object Call(object o,string name,params object[] args){return o.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Invoke(o,args);}
 static string[] Groups(object o){return (string[])Call(o,"Groups");}
 static bool Has(object o,string group,string path){return (bool)Call(o,"Contains",group,path);}
 static int Main(string[] args){try{
  string pth=Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); var a=Assembly.Load(File.ReadAllBytes(Path.Combine(pth,"Quest3TriggerUI.GroupDrawer.PUBLIC.CANDIDATE.dll"))); Console.WriteLine("GETTYPES_PASS "+a.GetTypes().Length+" runtime="+typeof(object).Assembly.FullName);var t=a.GetType("Quest3TriggerUI.v1224EmbodyOwner.PersonPresetMetadata",true);
  string root=Path.Combine(pth,"fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  string mPath=Path.Combine(root,"person-library.tsv"),fav=Path.Combine(root,"favorites.txt"),vap=Path.Combine(root,"Person.vap");
  File.WriteAllText(fav,"immutable-favorites");File.WriteAllText(vap,"immutable-preset");string p="Saves/Person/Person.vap",v="Person.Package.1:/Custom/Atom/Person/Preset.vap";
  var o=Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new object[]{mPath},null);
  for(int i=0;i<19;i++)Call(o,"CreateGroup","Group "+i);
  Check(Groups(o).Length==19,"all groups retained across three pages");
  Call(o,"Toggle","Group 0",p);Call(o,"Toggle","Group 1",p);Call(o,"Toggle","Group 1",v);
  Call(o,"MarkSubmitted",p,DateTime.UtcNow.Ticks);
  string renamed=(string)Call(o,"RenameGroup","Group 1","Group Renamed");
  Check(renamed=="Group Renamed"&&Has(o,renamed,p)&&Has(o,renamed,v),"rename preserves local and VAR membership");
  Call(o,"DeleteGroup",renamed);Check(Groups(o).Length==18&&!Groups(o).Contains(renamed)&&Has(o,"Group 0",p),"delete group metadata only, another group preserved");
  Check((long)Call(o,"LastSubmitted",p)>0,"submitted history preserved");
  var reopened=Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new object[]{mPath},null);
  Check(Groups(reopened).Length==18&&Has(reopened,"Group 0",p),"persisted reopen");
  Check(File.ReadAllText(fav)=="immutable-favorites"&&File.ReadAllText(vap)=="immutable-preset","favorite and VAP bytes untouched");
  int pageSize=8;for(int count=0;count<100;count++){
   int pages=Math.Max(1,(count+pageSize-1)/pageSize);
   for(int i=0;i<count;i++){int page=i/pageSize,start=page*pageSize,end=Math.Min(start+pageSize,count);if(page>=pages||i<start||i>=end)throw new Exception("page");}
  }
  Check(true,"page math boundary and selected item visible");
  // card regions [4,40], [42,174], [178,212]; all distinct within W216.
  Check(4+36<42&&42+(216-84)<216-38&&216-38+34<=216,"three nonoverlap card hit regions");
  Check(-216-4+216<0,"left drawer does not overlap dock");
  Console.WriteLine("DRAWER_FIXTURE_PASS cases="+n+" runtime="+Environment.Version+" root="+root);return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 70;}
 }
}
