import argparse, hashlib, json, pathlib, shutil, subprocess, tempfile, zipfile
HERE=pathlib.Path(__file__).resolve().parent
ROOT=HERE.parent
def digest(p):
 h=hashlib.sha256()
 with open(p,'rb') as f:
  for chunk in iter(lambda:f.read(1024*1024),b''):h.update(chunk)
 return h.hexdigest()
def fetch(spec,cache):
 p=cache/spec['filename'] if 'filename' in spec else cache/spec['name']
 expected=spec['sha256'].lower()
 if p.exists():
  if digest(p)!=expected:raise RuntimeError('Cache hash mismatch: '+p.name)
  return p
 tmp=p.with_suffix(p.suffix+'.part')
 if tmp.exists():raise RuntimeError('Partial download exists: '+tmp.name)
 subprocess.run(['curl.exe','--fail','--location','--proto','=https','--proto-redir','=https','--connect-timeout','20','--max-time','1200',spec['url'],'-o',str(tmp)],check=True)
 if digest(tmp)!=expected:raise RuntimeError('Download checksum mismatch: '+p.name)
 tmp.rename(p);return p
def main():
 ap=argparse.ArgumentParser();ap.add_argument('--cache',type=pathlib.Path,default=HERE/'build-cache');ap.add_argument('--out',type=pathlib.Path,default=HERE/'out');a=ap.parse_args()
 cache=a.cache.resolve();out=a.out.resolve();cache.mkdir(parents=True,exist_ok=True);out.mkdir(parents=True,exist_ok=True)
 opt=json.loads((ROOT/'optimization/dependencies.lock.json').read_text(encoding='utf-8-sig'))['optimization']
 ren=json.loads((ROOT/'render/dependencies.json').read_text(encoding='utf-8-sig'))['assets']
 q3=[(key,v) for key,v in opt.items() if isinstance(v,dict) and str(v.get('filename','')).startswith('Quest3TriggerUI_')]
 if len(q3)!=1:raise RuntimeError('Quest3 data dependency not found')
 optspecs=[opt['acceleration'],opt['performance'],q3[0][1]]
 renspecs=[ren['custom'],ren['ofxr'],ren['fixed'],ren['valve']]
 files=[]
 for s in optspecs:
  p=fetch(s,cache);files.append((p,'optimization-cache/'+p.name))
 for s in renspecs:
  p=fetch(s,cache);files.append((p,'render-cache/'+p.name))
 for mod in ['optimization','render']:
  for p in (ROOT/mod).rglob('*'):
   if p.is_file() and p.suffix.lower() in ('.ps1','.bat','.json','.cs','.md','.py','.sha256') and not any(x in ('packages','build','cache','hair-production-v04') for x in p.relative_to(ROOT/mod).parts):
    files.append((p,'scripts/'+p.relative_to(ROOT).as_posix()))
 for key in ('quest3Compatibility','memoryCompatibility','textureCacheWarm'):
  compat=opt[key]; patch=ROOT/'optimization'/compat['file']
  if digest(patch)!=compat['sha256']:raise RuntimeError(key+' overlay checksum mismatch')
  files.append((patch,'scripts/optimization/'+compat['file']))
 for h in opt['hairProduction']['files']:
  p=ROOT/'optimization'/h['file']
  if digest(p)!=h['sha256']:raise RuntimeError('Hair production checksum mismatch: '+h['file'])
  files.append((p,'scripts/optimization/'+h['file']))
 files.append((ROOT/'optimization/patches/hair-production-v04/Controller.cs','scripts/optimization/patches/hair-production-v04/Controller.cs'))
 for name in ('radial-overview.png','radial-functions-1.png','radial-functions-2.png','radial-hair.png','keyboard.png','bindings.png','performance-loading.png','performance-cpu.png','performance-hair-lighting.png','performance-hair.png','performance-vr.png'):
  files.append((HERE/'guide'/name,'guide/'+name))
 files.append((HERE/'Ensure-Prerequisites.ps1','scripts/Ensure-Prerequisites.ps1'))
 payload=out/'InstallerPayload.zip'
 with zipfile.ZipFile(payload,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
  rows=[]
  for p,n in files: z.write(p,n);rows.append(digest(p)+'  '+n)
  z.writestr('payload.sha256','\n'.join(rows)+'\n')
 with zipfile.ZipFile(payload) as z:
  if z.testzip() is not None:raise RuntimeError('Payload archive failed CRC')
 csc=pathlib.Path(r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe')
 if not csc.exists():raise RuntimeError('Microsoft .NET Framework C# compiler missing')
 worker=out/'VaMSuite.UpdateWorker.exe'
 subprocess.run([str(csc),'/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+','/r:System.dll','/r:System.Windows.Forms.dll','/out:'+str(worker),str(HERE/'InstallerUpdateWorker.cs')],check=True)
 exe=out/'VaM-Optimization-Suite-Installer-v0.4.exe'
 opts=['/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+','/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Web.Extensions.dll','/resource:'+str(payload)+',VaMSuite.Payload.zip','/resource:'+str(worker)+',VaMSuite.UpdateWorker.exe','/out:'+str(exe),str(HERE/'Installer.cs'),str(HERE/'InstallerUi.cs'),str(HERE/'InstallerUpdater.cs'),str(HERE/'GuidePane.cs')]
 subprocess.run([str(csc)]+opts,check=True)
 report=out/'installer-self-test.txt'
 subprocess.run([str(exe),'--self-test',str(report)],check=True)
 print(report.read_text(encoding='utf-8-sig'))
 print(exe,exe.stat().st_size,digest(exe))
 (out/'SHA256-Installer.txt').write_text(digest(exe)+'  '+exe.name+'\n',encoding='ascii')
if __name__=='__main__':main()
