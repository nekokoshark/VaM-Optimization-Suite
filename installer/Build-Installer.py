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
def profile_asset(spec,cache,version):
 # The same download may be reused only when its exact pinned digest matches.
 # Different binaries with an equal filename get their own cache.
 name=spec.get('filename',spec.get('name'))
 if not isinstance(name,str) or not name or pathlib.Path(name).name!=name:
  raise RuntimeError('Invalid versioned asset filename')
 common=cache/name
 if common.is_file() and digest(common)==spec['sha256'].lower():return common
 owned=cache/'versions'/version;owned.mkdir(parents=True,exist_ok=True)
 return fetch(spec,owned)

def versioned_script_files(base,mod,prefix,files):
 for p in (base/mod).rglob('*'):
  if p.is_file() and p.suffix.lower() in ('.ps1','.bat','.json','.cs','.md','.py','.sha256') and not any(x in ('packages','build','cache','hair-production-v04') for x in p.relative_to(base/mod).parts):
   if p.is_symlink() or not p.resolve().is_relative_to(base.resolve()):
    raise RuntimeError('Unsafe versioned source path: '+str(p))
   files.append((p,prefix+p.relative_to(base).as_posix()))

def versioned_locked_file(base,relative,sha,prefix,files):
 if not isinstance(relative,str) or not relative or '\\' in relative:
  raise RuntimeError('Invalid versioned file path')
 rel=pathlib.PurePosixPath(relative)
 if rel.is_absolute() or '..' in rel.parts:
  raise RuntimeError('Invalid versioned file path: '+relative)
 p=base/relative
 if p.is_symlink() or not p.resolve().is_relative_to(base.resolve()):
  raise RuntimeError('Unsafe versioned file path: '+relative)
 if not p.is_file() or not isinstance(sha,str) or digest(p)!=sha.lower():
  raise RuntimeError('Versioned file checksum mismatch: '+relative)
 files.append((p,prefix+rel.as_posix()))

def collect_version03(files,cache):
 version='1.22.0.3'
 base=ROOT/'versions'/version
 if not base.is_dir():
  print('VERSIONED_PROFILE_ABSENT '+version+'; no 03 payload embedded')
  return
 prefix='scripts/versions/'+version+'/'
 before=len(files)
 for mod in ('optimization','render'):versioned_script_files(base,mod,prefix,files)
 prerequisite=base/'Ensure-Prerequisites.ps1'
 if prerequisite.is_file():files.append((prerequisite,prefix+prerequisite.name))
 render_manifest=base/'render/dependencies.json'
 if render_manifest.is_file():
  ren=json.loads(render_manifest.read_text(encoding='utf-8-sig'))
  game=ren.get('game',{})
  if ren.get('vam_version')!=version or game.get('version')!=version or not isinstance(game.get('certified'),bool):
   raise RuntimeError('Version mismatch or missing certification in '+str(render_manifest))
  required=('custom','ofxr','fixed','valve')
  for name in required:
   p=profile_asset(ren['assets'][name],cache,version)
   files.append((p,'render-cache/versions/'+version+'/'+p.name))
  scripts=('Install-Render.ps1','Restore-Render.ps1','Launch.ps1','Render-Common.ps1')
  if any(not (base/'render'/name).is_file() for name in scripts):
   raise RuntimeError('Incomplete versioned render scripts')
  print('VERSIONED_RENDER_STAGED '+version+' manifestCertified='+str(game['certified'])+' pinnedAssets='+str(len(required)))
 # Incomplete optimization profiles are retained as separately scoped, locked
 # research inputs. A full independent dependency lock is optional until admitted.
 optim_base=base/'optimization'
 for manifest in optim_base.glob('*-profile.json'):
  profile=json.loads(manifest.read_text(encoding='utf-8-sig'))
  if profile.get('version')!=version:
   raise RuntimeError('Version mismatch in '+manifest.name)
  if ('patch' in profile)!=('patchSha256' in profile):
   raise RuntimeError('Versioned patch lacks checksum: '+manifest.name)
  if 'patch' in profile:versioned_locked_file(optim_base,profile['patch'],profile['patchSha256'],prefix+'optimization/',files)
 opt_manifest=optim_base/'dependencies.lock.json'
 if opt_manifest.is_file():
  opt=json.loads(opt_manifest.read_text(encoding='utf-8-sig'))['optimization']
  if opt.get('targetGameVersion')!=version:
   raise RuntimeError('Versioned optimization lock does not target '+version)
  for key in ('acceleration','performance','quest3Data'):
   if key in opt:
    p=profile_asset(opt[key],cache,version)
    files.append((p,'optimization-cache/versions/'+version+'/'+p.name))
  for key in ('quest3Compatibility','memoryCompatibility','textureCacheWarm'):
   if key in opt:
    compat=opt[key]
    versioned_locked_file(optim_base,compat['file'],compat['sha256'],prefix+'optimization/',files)
  if 'hairProduction' in opt:
   for h in opt['hairProduction']['files']:
    versioned_locked_file(optim_base,h['file'],h['sha256'],prefix+'optimization/',files)
  for artifact in opt.get('preserveCore03',{}).get('payloadFiles',[]):
   versioned_locked_file(optim_base,artifact['file'],artifact['sha256'],prefix+'optimization/',files)
  for artifact in opt.get('sourceArtifacts', []):
   versioned_locked_file(optim_base,artifact['file'],artifact['sha256'],prefix+'optimization/',files)
  for key in ('performanceCompatibility','bc7Compatibility'):
   for entry in opt.get(key, {}).get('files', []):
    verified=[]
    versioned_locked_file(optim_base,entry['file'],entry['sha256'],prefix+'optimization/',verified)
    if not any(dest==verified[0][1] for _,dest in files):files.extend(verified)
  print('VERSIONED_OPTIMIZATION_STAGED '+version+'; independent lock present')
 else:print('VERSIONED_OPTIMIZATION_PENDING '+version+'; no full independent dependency lock')
 print('VERSIONED_PROFILE_STAGED '+version+' entries='+str(len(files)-before)+'; packaging does not certify gameplay')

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
 for artifact in opt.get('preserveCore13',{}).get('payloadFiles',[]):
  versioned_locked_file(ROOT/'optimization',artifact['file'],artifact['sha256'],'scripts/optimization/',files)
 for artifact in opt.get('uiOnlyCompatibility',{}).get('files',[]):
  versioned_locked_file(ROOT/'optimization',artifact['file'],artifact['sha256'],'scripts/optimization/',files)
 for h in opt['hairProduction']['files']:
  p=ROOT/'optimization'/h['file']
  if digest(p)!=h['sha256']:raise RuntimeError('Hair production checksum mismatch: '+h['file'])
  files.append((p,'scripts/optimization/'+h['file']))
 files.append((ROOT/'optimization/patches/hair-production-v04/Controller.cs','scripts/optimization/patches/hair-production-v04/Controller.cs'))
 for name in ('radial-overview.png','radial-functions-1.png','radial-functions-2.png','radial-hair.png','keyboard.png','bindings.png','performance-loading.png','performance-cpu.png','performance-hair-lighting.png','performance-hair.png','performance-vr.png'):
  files.append((HERE/'guide'/name,'guide/'+name))
 files.append((HERE/'Ensure-Prerequisites.ps1','scripts/Ensure-Prerequisites.ps1'))
 versioned_locked_file(ROOT/'render','native68/Native68-Minimum13Append.zip','85cab25d46e86a9382043e1d209cf1f9e5237f86aeb9ef305850a9118fd0e4a4','scripts/render/',files)
 for artifact in opt['commonCompatibilityFixes']['files']:
  checked=[]
  versioned_locked_file(ROOT/'optimization',artifact['file'],artifact['sha256'],'scripts/optimization/',checked)
  if not any(dest==checked[0][1] for _,dest in files):files.extend(checked)
 collect_version03(files,cache)
 names=set()
 for p,n in files:
  if n in names:raise RuntimeError('Duplicate payload entry: '+n)
  names.add(n)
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
 exe=out/'VaM-Optimization-Suite-Installer-v0.5.6.exe'
 opts=['/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+','/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Web.Extensions.dll','/resource:'+str(payload)+',VaMSuite.Payload.zip','/resource:'+str(worker)+',VaMSuite.UpdateWorker.exe','/out:'+str(exe),str(HERE/'Installer.cs'),str(HERE/'InstallerUi.cs'),str(HERE/'InstallerUpdater.cs'),str(HERE/'GuidePane.cs'),str(HERE/'InstallerErrorText.cs'),str(HERE/'InstallerProgressState.cs'),str(HERE/'RenderRoutePolicy.cs'),str(HERE/'DependencyCheck.cs'),str(HERE/'CoreRecovery.cs'),str(HERE/'EnvironmentProbe.cs')]
 subprocess.run([str(csc)]+opts,check=True)
 report=out/'installer-self-test.txt'
 subprocess.run([str(exe),'--self-test',str(report)],check=True)
 print(report.read_text(encoding='utf-8-sig'))
 print(exe,exe.stat().st_size,digest(exe))
 (out/'SHA256-Installer.txt').write_text(digest(exe)+'  '+exe.name+'\n',encoding='ascii')
if __name__=='__main__':main()
