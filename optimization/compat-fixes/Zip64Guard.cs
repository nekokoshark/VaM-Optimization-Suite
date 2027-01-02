// Standalone primitive-only donor; cloned into ZipFile, with no assembly dependency.
public static class Zip64Guard {
 public static bool CanRetain32(short version,int centralVersion,short flags,int centralFlags,short method,int centralMethod,uint crc,long centralCrc,long compressed,long size,long centralCompressed,long centralSize,byte[] localExtra,byte[] centralExtra){
  if(version!=45||centralVersion!=45||method!=8||centralMethod!=8||
     (flags!=0&&flags!=2048)||centralFlags!=flags||
     compressed<=0||compressed>=0xffffffffL||size<=0||size>=0xffffffffL||
     centralCompressed!=compressed||centralSize!=size||centralCrc!=crc||
     localExtra==null||localExtra.Length!=20||localExtra[0]!=1||localExtra[1]!=0||localExtra[2]!=16||localExtra[3]!=0||
     centralExtra==null||centralExtra.Length!=20)return false;
  for(int i=0;i<20;i++)if(centralExtra[i]!=localExtra[i])return false;
  ulong oldSize=0,oldCompressed=0;
  for(int i=0;i<8;i++){oldSize|=(ulong)localExtra[4+i]<<(8*i);oldCompressed|=(ulong)localExtra[12+i]<<(8*i);}
  return oldSize>0&&oldSize<0xffffffffUL&&oldCompressed>0&&oldCompressed<0xffffffffUL;
 }
}
