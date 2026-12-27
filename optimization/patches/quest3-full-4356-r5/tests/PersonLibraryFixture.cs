using System;
using System.IO;
using System.Threading;
using Quest3TriggerUI;
internal static class PersonLibraryFixture
{
    static void Check(bool ok,string label) {if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
    static PersonLibrarySnapshot WaitFor(PersonLibraryIndex index,long previous,int count,string label)
    {
        DateTime end=DateTime.UtcNow.AddSeconds(8);
        while(DateTime.UtcNow<end)
        {
            index.Request(false);
            PersonLibrarySnapshot s=index.Snapshot;
            if(s!=null&&s.Version>previous&&s.Paths.Count==count){Check(true,label);return s;}
            Thread.Sleep(60);
        }
        throw new Exception(label+" no snapshot; "+index.ConsumeError());
    }
    static void Main()
    {
        string root=Path.Combine(Path.GetTempPath(),"vam-q3-person-fixture-"+Guid.NewGuid().ToString("N"));
        string dir=Path.Combine(root,"Appearance");Directory.CreateDirectory(dir);
        string nested=Path.Combine(dir,"Nested");Directory.CreateDirectory(nested);
        string a=Path.Combine(dir,"Alice.vap"),b=Path.Combine(nested,"Bob.vap"),c=Path.Combine(dir,"Carol.vap");
        string keyA="Appearance/Alice.vap",keyB="Appearance/Nested/Bob.vap",keyC="Appearance/Carol.vap";
        string fav=Path.Combine(root,"Quest3TriggerUI.preset-dock.txt");
        File.WriteAllText(fav,"#v2\r\n0|"+keyA+"\r\n0|"+keyB+"\r\n");
        string favoritesBefore=File.ReadAllText(fav);
        File.WriteAllText(a,"alice");File.WriteAllText(b,"bob");
        File.WriteAllText(Path.Combine(dir,"Preset_Base_CFusionerCache.vap"),"cache");
        File.WriteAllText(Path.Combine(dir,"Alice.jpg"),"preview");
        string store=Path.Combine(root,"Quest3TriggerUI.person-library.tsv");
        PersonPresetMetadata m=new PersonPresetMetadata(store);
        string g=m.CreateGroup("组 A"),h=m.CreateGroup("组 B");
        Check(m.Toggle(g,keyA)&&m.Toggle(h,keyA),"one-person-many-groups");
        Check(m.Toggle(g,keyB),"second-person-group");
        long t=DateTime.UtcNow.Ticks;m.MarkSubmitted(keyB,t);m.MarkSubmitted(keyA,t+5);
        string varPath="Author.Package.1:/Custom/Atom/Person/Appearance/Preset_模型.vap"; m.Toggle(h,varPath); m.MarkSubmitted(varPath,t+10); m=new PersonPresetMetadata(store); Check(m.Contains(h,varPath)&&m.LastSubmitted(varPath)==t+10,"VAR-path-metadata-only-roundtrip");
        Check(m.Contains(g,keyA)&&m.Contains(h,keyA)&&m.Contains(g,keyB),"persistent-membership-roundtrip");
        Check(m.LastSubmitted(keyA)>m.LastSubmitted(keyB),"persistent-recent-submitted");
        Check(m.RenameGroup(g,"Renamed")=="Renamed"&&!m.HasGroup(g)&&m.Contains("Renamed",keyB),"rename-group-preserves-members");
        Check(!m.Toggle(h,keyA)&&m.Contains("Renamed",keyA),"remove-from-one-group-only");
        m.MovePath(keyB,"Appearance/NewName.vap",false);
        Check(!m.Contains("Renamed",keyB)&&m.Contains("Renamed","Appearance/NewName.vap"),"rename-path-membership");
        Check(m.LastSubmitted("Appearance/NewName.vap")==t&&m.LastSubmitted(keyB)==0,"rename-path-recent");
        m.DeleteGroup("Renamed");
        Check(!m.HasGroup("Renamed")&&m.HasGroup(h),"delete-group-only");
        Check(File.ReadAllText(fav)==favoritesBefore&&File.Exists(a)&&File.Exists(b),"favorites-and-presets-untouched");
        bool duplicate=false;try{m.CreateGroup("组 b");}catch(InvalidOperationException){duplicate=true;}
        // The ASCII B in group B is case-insensitive.
        Check(duplicate,"duplicate-group-rejected");
        string corrupt=Path.Combine(root,"corrupt.tsv");File.WriteAllText(corrupt,"unrecognized");
        bool rejected=false;try{new PersonPresetMetadata(corrupt);}catch(InvalidDataException){rejected=true;}
        Check(rejected&&File.ReadAllText(corrupt)=="unrecognized","corrupt-store-preserved");
        using(PersonLibraryIndex index=new PersonLibraryIndex(root,dir))
        {
            index.Request(true); PersonLibrarySnapshot s=WaitFor(index,0,2,"initial-background-index");
            Check(s.Paths.Contains(keyA)&&s.Paths.Contains(keyB)&&s.Paths.Count==2,"recursive-index-excludes-cache-and-jpg");
            long v=s.Version;File.WriteAllText(c,"carol");s=WaitFor(index,v,3,"watcher-create-incremental");
            Check(s.Paths.Contains(keyC),"new-file-visible");
            v=s.Version;File.SetLastWriteTimeUtc(c,DateTime.UtcNow.AddMinutes(2));s=WaitFor(index,v,3,"watcher-mtime-incremental");
            v=s.Version;string d=Path.Combine(dir,"Daisy.vap");File.Move(c,d);s=WaitFor(index,v,3,"watcher-rename");
            Check(s.Paths.Contains("Appearance/Daisy.vap")&&!s.Paths.Contains(keyC),"rename-updated-index");
            v=s.Version;File.Delete(d);s=WaitFor(index,v,2,"watcher-delete");
            Check(!s.Paths.Contains("Appearance/Daisy.vap"),"deleted-file-removed-view-only");
            Check(File.ReadAllText(fav)==favoritesBefore,"index-never-rewrites-favorites");
        }
        Console.WriteLine("FIXTURE_ROOT "+root);
    }
}
