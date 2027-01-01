"""03-only native colour cache conversion. Never writes source assets or shared external caches."""
from __future__ import annotations
import argparse, hashlib, json, os, shutil, stat, subprocess, tempfile, time
from pathlib import Path
CORE={"6817470f0f82d668461fba2e58ce2a954ab5ae68f0f9da693330ab2cb50fe6bb", "bfec3721587603814f277babca2d49e2674a65a6940d44e58c711b318020d89d"}
UNITY="29a6b8bc7f71da08556d4f8a35d257f90d09d0d83b9f28b7df5bef3b5efb534b"
EXE="9f5959a81214322c8246d4915308bce06ad23f9675b20b9e88b39e028a93bfd"
GUARD="b6660523f05fcc11b79885175faaa364892983cdd80ad1ab4d6d3555755b2e03"
TEXCONV="61628997fc723a273627f4f8efc63ffae1f45181925571f7e8764d8a45cccf6c"
CLI="8a8be6b0b7fdd4ff2e05e077cd75bfb5fa6f0fc343b6d9ce237a16b549899952"

def sha(p):
    if not p.is_file(): return None
    with p.open('rb') as f: return hashlib.file_digest(f,'sha256').hexdigest()

def reparse(p):
    return bool(p.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT) if p.exists() else False

def inside(p, root):
    if not p.is_relative_to(root) or not p.resolve().is_relative_to(root): raise ValueError('Path escapes the 03 root')
    for path in (p,*p.parents):
        if path == root.parent: break
        if reparse(path): raise ValueError('Reparse point refused: '+str(path))

def game_stopped():
    # Refuse all VaM processes so even externally configured cache access cannot overlap.
    result=subprocess.run(['tasklist.exe','/FO','CSV','/NH'],check=True,capture_output=True,text=True,errors='replace')
    import csv
    if any(r and r[0].lower() in ('vam.exe','vamsteamvr.exe','vamopenxr.exe') for r in csv.reader(result.stdout.splitlines())):
        raise RuntimeError('Close all VaM processes before conversion/restore')

def root_check(root):
    if sha(root/'VaM.exe')!=EXE or sha(root/'UnityPlayer.dll')!=UNITY or sha(root/'VaM_Data/Managed/Assembly-CSharp.dll') not in CORE:
        raise ValueError('Exact VaM 1.22.0.3 installation required')
    prefs=root/'prefs.json'
    folder=json.loads(prefs.read_text('utf-8-sig')).get('cacheFolder') or 'Cache' if prefs.is_file() else 'Cache'
    if not isinstance(folder,str): raise ValueError('Invalid cacheFolder')
    cache=Path(os.path.abspath(root/folder))/'Textures'
    inside(cache,root)
    return cache

def atomic_copy(src,dest):
    fd,tmp=tempfile.mkstemp(prefix='.bc703-',dir=dest.parent); os.close(fd)
    try:
        shutil.copyfile(src,tmp)
        with open(tmp,'rb+') as f: os.fsync(f.fileno())
        os.replace(tmp,dest)
    finally:
        if os.path.exists(tmp): os.unlink(tmp)

def save_state(folder,state):
    fd,tmp=tempfile.mkstemp(prefix='.journal-',dir=folder)
    try:
        with os.fdopen(fd,'w',encoding='utf-8') as f: json.dump(state,f,indent=2); f.flush(); os.fsync(f.fileno())
        os.replace(tmp,folder/'state.json')
    finally:
        if os.path.exists(tmp): os.unlink(tmp)

def run(args, allow_skip=False):
    p=subprocess.run([str(x) for x in args],capture_output=True,text=True,errors='replace')
    if allow_skip and p.returncode==3: return None
    if p.returncode: raise RuntimeError('Converter failed: '+p.stderr.strip())
    return p.stdout.strip()

def convert_pair(data, meta, work, cli, texconv, cpu=False):
    j=json.loads(meta.read_text('utf-8-sig')); fmt=j.get('format'); length=data.stat().st_size
    if j.get('type')!='image' or fmt not in ('RGB24','RGBA32') or not 256*1024<=length<=256*1024*1024: return None
    w,h=int(j['width']),int(j['height']); bpp=3 if fmt=='RGB24' else 4
    if not 1<=w<=16384 or not 1<=h<=16384: return None
    a,b,total,mips=w,h,0,0
    for i in range(1,16):
        total+=a*b*bpp
        if total==length: mips=i; break
        if a==b==1: break
        a,b=max(1,a//2),max(1,b//2)
    if not mips or run([cli,'source',data,w,h,mips,bpp],True) is None: return None
    plan=run([cli,'plan',data,w,h,mips,length],True)
    if plan is None: return None
    tw,th,tm,expected=map(int,plan.split()); source=work/'input.dds'; out=work/'encoded'; verify=work/'decoded'
    out.mkdir(); verify.mkdir()
    run([cli,'input',data,w,h,mips,bpp,source]); args=[texconv,'-nologo','-dx10','-f','BC7_UNORM','-bcmax','-aw','1024','-w',tw,'-h',th,'-m',tm,'-o',out]
    if cpu: args+=['-nogpu']
    run(args+[source]); enc=next(out.glob('*.[dD][dD][sS]'))
    run([texconv,'-nologo','-dx10','-f','R8G8B8A8_UNORM','-m',tm,'-o',verify,enc]); dec=next(verify.glob('*.[dD][dD][sS]'))
    if run([cli,'decoded',dec,tw,th,tm],True) is None:return None
    payload,metadata=work/'data.raw',work/'metadata.json'; run([cli,'extract',enc,tw,th,tm,payload]); run([cli,'metadata',meta,tw,th,tm,metadata]);
    if payload.stat().st_size!=expected or expected>=length:raise ValueError('Size verification failed')
    return payload,metadata,length-expected

def commit_pair(root, folder, state, items):
    rows=[]
    for p,src in items:
        inside(p,root); before=sha(p); after=sha(src)
        if not before or not after: raise ValueError('Pair missing')
        backup=folder/('backup-%06d'%(len(state['entries'])+len(rows)))
        shutil.copy2(p,backup)
        if sha(backup)!=before:raise ValueError('Backup verification failed')
        rows.append(dict(path=str(p.relative_to(root)),backup=backup.name,before=before,after=after,status='pending'))
    state['entries'].extend(rows);save_state(folder,state)
    for (p,src),row in zip(items,rows):
        game_stopped(); inside(p,root)
        if sha(p)!=row['before']:raise ValueError('Pair changed before commit')
        atomic_copy(src,p)
        if sha(p)!=row['after']:raise ValueError('Write verification failed')
        row['status']='written';save_state(folder,state)

def restore(root,folder):
    state=json.loads((folder/'state.json').read_text('utf-8'))
    if state['root']!=str(root):raise ValueError('Different backup root')
    for row in reversed(state['entries']):
        if row['status']=='restored':continue
        game_stopped(); p=root/row['path']; inside(p,root); src=folder/row['backup']; inside(src,folder)
        if sha(src)!=row['before']:raise ValueError('Backup hash mismatch')
        current=sha(p)
        if current not in (row['before'],row['after']): raise ValueError('Later cache change; retained, restore blocked: '+str(p))
        if current!=row['before']:atomic_copy(src,p)
        if sha(p)!=row['before']:raise ValueError('Restore hash mismatch')
        row['status']='restored';save_state(folder,state)
    state['status']='restored';save_state(folder,state)

def main():
    parser=argparse.ArgumentParser();parser.add_argument('action',choices=['check','convert','restore']);parser.add_argument('--game',type=Path,required=True);parser.add_argument('--cli',type=Path,default=Path(__file__).with_name('Bc7Compat03.exe'));parser.add_argument('--texconv',type=Path);parser.add_argument('--transaction',type=Path);args=parser.parse_args()
    game_stopped();root=args.game.resolve(strict=True); cache=root_check(root); transactions=root/'VaMOptimizationSuite/BC7-03'; inside(transactions,root)
    if args.action=='restore':
        if args.transaction is None:raise ValueError('Specify --transaction folder')
        folder=args.transaction.resolve(strict=True);inside(folder,transactions);restore(root,folder);print('BC7_03_RESTORE_PASS');return
    if not cache.is_dir():raise ValueError('Native 03 cache folder does not exist')
    if sha(args.cli)!=CLI or args.texconv is None or sha(args.texconv)!=TEXCONV:raise ValueError('Pinned BC7Compat/texconv required')
    guard=root/'BepInEx/plugins/Aery.VaM03.Bc7Load.dll';inside(guard,root)
    if sha(guard)!=GUARD:raise ValueError('Install exact 03 BC7 loader guard before changing native cache')
    guardcfg=root/'BepInEx/config/aery.vam03.bc7load.cfg'
    if guardcfg.exists() and any('enabled' in x.lower() and '= false' in x.lower() for x in guardcfg.read_text('utf-8-sig').splitlines() if not x.startswith('#')):raise ValueError('BC7 loader guard disabled')
    # 03 native cache is flat and uniquely owned by the selected root; no recursive or external scans.
    paths=sorted(cache.glob('*_C.vamcache')); print('BC7_03_CHECK_PASS',len(paths))
    if args.action=='check':return
    transactions.mkdir(parents=True,exist_ok=True)
    for journal in transactions.glob('*/state.json'):
        if json.loads(journal.read_text('utf-8')).get('status')=='installing':raise RuntimeError('Restore unfinished transaction first')
    folder=transactions/(time.strftime('%Y%m%d-%H%M%S')+'-'+str(os.getpid()));folder.mkdir();state=dict(root=str(root),status='installing',entries=[]);save_state(folder,state)
    total=count=0
    started=last_report=time.monotonic(); path_count=len(paths)
    print(f'BC7_PROGRESS processed=0 total={path_count} converted=0 elapsedSeconds=0',flush=True)
    def progress_paths():
        nonlocal last_report
        for processed,data in enumerate(paths,1):
            yield data  # No progress is credited for a failed/aborted candidate.
            now=time.monotonic()
            if processed<path_count and now-last_report>=0.2:
                print(f'BC7_PROGRESS processed={processed} total={path_count} converted={count} elapsedSeconds={max(0,int(now-started))}',flush=True)
                last_report=now
    for data in progress_paths():
        meta=Path(str(data)+'meta');inside(data,root);inside(meta,root)
        if not meta.is_file():continue
        game_stopped()
        with tempfile.TemporaryDirectory(prefix='bc703-',dir=folder) as temp:
            pair=convert_pair(data,meta,Path(temp),args.cli,args.texconv)
            if pair is None:continue
            payload,metadata,saved=pair;commit_pair(root,folder,state,[(data,payload),(meta,metadata)]);count+=1;total+=saved
    state['status']='complete';save_state(folder,state)
    if path_count:
        print(f'BC7_PROGRESS processed={path_count} total={path_count} converted={count} elapsedSeconds={max(0,int(time.monotonic()-started))}',flush=True)
    print('BC7_03_CONVERT_PASS',count,total,folder)
if __name__=='__main__':main()
