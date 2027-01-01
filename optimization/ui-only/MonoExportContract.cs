using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
public static class MonoExportContract {
 static uint U32(byte[] b,int p){if(p<0||p>b.Length-4)throw new InvalidDataException("Invalid PE field");return BitConverter.ToUInt32(b,p);}
 static ushort U16(byte[] b,int p){if(p<0||p>b.Length-2)throw new InvalidDataException("Invalid PE field");return BitConverter.ToUInt16(b,p);}
 static int ToInt(uint n){if(n>Int32.MaxValue)throw new InvalidDataException("PE offset too large");return (int)n;}
 sealed class Section {public uint Rva,Raw,RawSize;}
 static int Offset(List<Section> sect,uint rva,int size,int fileLength){
  foreach(var s in sect){if(rva<s.Rva)continue;ulong delta=(ulong)rva-s.Rva;
   if(delta+(ulong)size<=s.RawSize&&(ulong)s.Raw+delta+(ulong)size<=(ulong)fileLength)return (int)((ulong)s.Raw+delta);}
  throw new InvalidDataException("PE RVA outside file-backed section");
 }
 public static string[] Read(string path){
  var b=File.ReadAllBytes(path);if(U16(b,0)!=0x5a4d)throw new InvalidDataException("Not a PE image");
  int pe=ToInt(U32(b,0x3c));if(U32(b,pe)!=0x4550||U16(b,pe+4)!=0x8664||(U16(b,pe+22)&0x2000)==0)throw new InvalidDataException("Not an x64 DLL");
  int ns=U16(b,pe+6),opt=pe+24,os=U16(b,pe+20);if(ns<1||ns>96||os<120||U16(b,opt)!=0x20b||U32(b,opt+108)<1)throw new InvalidDataException("Invalid PE32+ export directory");
  uint exp=U32(b,opt+112);var sect=new List<Section>();int pos=opt+os;
  for(int i=0;i<ns;i++,pos+=40){sect.Add(new Section{Rva=U32(b,pos+12),RawSize=U32(b,pos+16),Raw=U32(b,pos+20)});}
  int e=Offset(sect,exp,40,b.Length);uint nn=U32(b,e+24),nf=U32(b,e+20);if(nn<1||nn>20000||nf<1||nf>20000)throw new InvalidDataException("Invalid export counts");
  int names=Offset(sect,U32(b,e+32),checked((int)nn*4),b.Length),ord=Offset(sect,U32(b,e+36),checked((int)nn*2),b.Length),funcs=Offset(sect,U32(b,e+28),checked((int)nf*4),b.Length);
  var result=new HashSet<string>(StringComparer.Ordinal);
  for(int i=0;i<nn;i++){int p=Offset(sect,U32(b,names+4*i),1,b.Length),end=p;while(end<b.Length&&end-p<512&&b[end]!=0)end++;if(end==b.Length||end-p==512||end==p)throw new InvalidDataException("Invalid export name");
   var o=U16(b,ord+2*i);if(o>=nf||U32(b,funcs+4*o)==0)throw new InvalidDataException("Invalid exported address");
   if(!result.Add(Encoding.ASCII.GetString(b,p,end-p)))throw new InvalidDataException("Duplicate named export");
  }
  var arr=new string[result.Count];result.CopyTo(arr);Array.Sort(arr,StringComparer.Ordinal);return arr;
 }
}
