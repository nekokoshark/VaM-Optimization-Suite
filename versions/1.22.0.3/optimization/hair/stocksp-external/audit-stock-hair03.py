"""Offline, local-install-only VaM 03 native hair shader audit.

Generate CPU-validated blue-sanitizer candidates for the exact native
HairOptSinglePass stereo Base variants only. Never install, register, or
accept additional lights. Full stage tuples, source hashes and original
pass states are included for a separate render-target/coverage fixture.
No game or D3D device is created.
"""
from __future__ import annotations
import argparse
import ctypes as C
import hashlib
import json
import re
import struct
import sys
from pathlib import Path

def sha(b): return hashlib.sha256(b).hexdigest()
def fnv(b):
    h=14695981039346656037
    for x in b: h=((h^x)*1099511628211)&0xffffffffffffffff
    return f"{h:016x}"

def main():
    ap=argparse.ArgumentParser()
    ap.add_argument("--game-root",type=Path,required=True)
    ap.add_argument("--unitypy-deps",type=Path,required=True)
    ap.add_argument("--dxbc-module",type=Path,required=True)
    ap.add_argument("--out",type=Path,required=True)
    a=ap.parse_args()
    a.out.mkdir()
    sys.dont_write_bytecode=True
    sys.path.insert(0,str(a.unitypy_deps))
    sys.path.insert(0,str(a.dxbc_module))
    import UnityPy
    from UnityPy.helpers import CompressionHelper
    from dxbc import chunks,instructions,pack_chunks,pack_program,op,dest,scalar,vec
    d3d=C.WinDLL("d3dcompiler_47.dll")
    def blob_bytes(b):
        vt=C.cast(b,C.POINTER(C.POINTER(C.c_void_p))).contents
        p=C.WINFUNCTYPE(C.c_void_p,C.c_void_p)(vt[3])(b)
        n=C.WINFUNCTYPE(C.c_size_t,C.c_void_p)(vt[4])(b)
        r=C.string_at(p,n)
        C.WINFUNCTYPE(C.c_ulong,C.c_void_p)(vt[2])(b)
        return r
    def disassemble(raw):
        f=d3d.D3DDisassemble
        f.argtypes=(C.c_void_p,C.c_size_t,C.c_uint,C.c_char_p,C.POINTER(C.c_void_p))
        f.restype=C.c_long
        out=C.c_void_p()
        hr=f(C.create_string_buffer(raw),len(raw),0,None,C.byref(out))
        if hr<0: raise ValueError(hex(hr&0xffffffff))
        return blob_bytes(out).rstrip(b'\0').decode()
    def program(raw):
        ch=chunks(raw)
        tag,code=next((t,b) for t,b in ch if t in (b'SHEX',b'SHDR'))
        head,ops=instructions(code)
        lines=[l.strip() for l in disassemble(raw).splitlines() if l.strip() and not l.strip().startswith('//')]
        if len(lines)!=len(ops)+1: raise ValueError("Unexpected instruction count")
        return ch,tag,head,ops,lines[0],lines[1:]
    def patch(raw):
        ch,tag,head,ops,stage,lines=program(raw)
        assert stage=='ps_5_0'
        assert [l for l in lines if l.startswith('dcl_output')]==['dcl_output o0.xyzw']
        assert not any(re.search(r'\bdcl_unordered|\boDepth\b|\boMask\b|\boStencilRef\b|forceEarlyDepthStencil|\bdiscard\b|\bretc\b|\bcall\b|\bfcall\b|\binterface_call\b',l,re.I) for l in lines)
        assert lines.count('ret')==1 and lines[-1]=='ret'
        assert lines[-2]=='mov o0.w, l(1.000000)'
        target=len(lines)-3
        assert re.match(r'^(mad|mul|mov|add) o0.xyz,',lines[target])
        assert all(not re.search(r'\bo\d+\b',l) or i in (target,target+1) or l=='dcl_output o0.xyzw' for i,l in enumerate(lines))
        ti=[i for i,l in enumerate(lines) if l.startswith('dcl_temps ')]
        assert len(ti)<=1
        n=int(lines[ti[0]].split()[1]) if ti else 0
        rgb=ops[target].copy();tok=rgb[1]
        assert (tok>>12)&255==2 and (tok>>20)&3==1 and (tok&0xf0)==0x70 and not(tok&0x80000000) and rgb[2]==0
        rgb[1]=(tok&~(255<<12));rgb[2]=n
        insert=[rgb,op(1,dest(n,8),scalar(n,2),[0x4001,0x7f800000]),
            op(32,dest(n,8),scalar(n,3),[0x4001,0x7f800000]),
            op(55,dest(n,4),scalar(n,3),[0x4001,0],scalar(n,2)),
            op(54,dest(0,7,2),vec(n,0x24))]
        expect=[lines[target].replace('o0.xyz',f'r{n}.xyz',1),
            f'and r{n}.w, r{n}.z, l(0x7f800000)',f'ieq r{n}.w, r{n}.w, l(0x7f800000)',
            f'movc r{n}.z, r{n}.w, l(0), r{n}.z',f'mov o0.xyz, r{n}.xyzx']
        new=[]; expected_lines=[]
        for i,(o,l) in enumerate(zip(ops,lines)):
            if i==target:
                new.extend(insert);expected_lines.extend(expect)
            elif ti and i==ti[0]:
                assert o[0]&2047==104 and len(o)==2 and o[1]==n
                new.append([o[0],n+1]);expected_lines.append(f'dcl_temps {n+1}')
            else:
                new.append(o);expected_lines.append(l)
                if not ti and l=='dcl_output o0.xyzw':
                    new.append([0x02000068,1]);expected_lines.append('dcl_temps 1')
        revised=pack_chunks([(t,pack_program(head,new) if t==tag else b) for t,b in ch])
        c2,t2,h2,o2,st2,l2=program(revised)
        assert st2==stage and t2==tag and h2[0]==head[0] and o2==new and l2==expected_lines
        assert [(t,b) for t,b in c2 if t!=tag]==[(t,b) for t,b in ch if t!=tag]
        return revised

    def blobs(t):
        assert t['platforms']==[4] and t['offsets']==[0]
        d=CompressionHelper.decompress_lz4(bytes(t['compressedBlob']),t['decompressedLengths'][0])
        n=struct.unpack_from('<I',d)[0]
        result=[]
        for i in range(n):
            off,sz=struct.unpack_from('<II',d,4+i*8)
            b=d[off:off+sz]
            p=b.find(b'DXBC')
            if p<0: result.append(None);continue
            length=struct.unpack_from('<I',b,p+24)[0]
            assert length>32 and p+length<=len(b)
            result.append(b[p:p+length])
        return result

    expected={
        'GPUTools/MeshedVR/Hair':('globalgamemanagers.assets',72,'92287b03b5ef9f7b75accd8fc96e63f394528c81c007ab218240cbdbd4b1f5c1'),
        'GPUTools/MeshedVR/HairOpt':('resources.assets',290,'c45e8bf236d7ed20b71f36b1ed2d3c2c1e9b5621208e8c140104cb7933e0558e'),
        'GPUTools/MeshedVR/HairOptSinglePass':('resources.assets',303,'2b402670675a649e019ff7dc08d39d87ca989f29281566913f39f13290fab8ba'),
    }
    report={'status':'CPU_ONLY_NOT_RUNTIME_ADMITTED','shaders':[],'candidatePS':[]}
    patched={}
    exact_stages={}
    exact_tuples=[]
    for name,(asset,pid,expected_sha) in expected.items():
        obj=next(o for o in UnityPy.load(str(a.game_root/'VaM_Data'/asset)).objects if o.path_id==pid and o.type.name=='Shader')
        assert sha(obj.get_raw_data())==expected_sha
        t=obj.read_typetree();assert t['m_ParsedForm']['m_Name']==name
        b=blobs(t)
        sh={'name':name,'pathId':pid,'sourceSha256':expected_sha,'passes':[]}
        for p in t['m_ParsedForm']['m_SubShaders'][0]['m_Passes']:
            st=p['m_State'];tags=dict(st['m_Tags']['tags']);mode=tags.get('LIGHTMODE')
            pr={'mode':mode,'queue':tags.get('QUEUE'),'zWrite':st['zWrite']['val'],'zTest':st['zTest']['val'],
                'cull':st['culling']['val'],'srcBlend':st['rtBlend0']['srcBlend']['val'],'dstBlend':st['rtBlend0']['destBlend']['val'],
                'alphaToMask':st['alphaToMask']['val'],'variants':[]}
            sh['passes'].append(pr)
            if mode not in ('FORWARDBASE','FORWARDADD'): continue
            names={i:s for s,i in p['m_NameIndices']}
            stages={}
            for key in ('progVertex','progHull','progDomain','progGeometry','progFragment'):
                stage={}
                for v in p[key]['m_SubPrograms']:
                    keywords=tuple(sorted(names[i] for i in v['m_KeywordIndices']))
                    if 'UNITY_SINGLE_PASS_STEREO' not in keywords or 'STEREO_CUBEMAP_RENDER_ON' in keywords: continue
                    ix=v['m_BlobIndex'];raw=b[ix]
                    if raw is None: continue
                    stage.setdefault(keywords,[]).append({'blob':ix,'sha256':sha(raw),'fnv64':fnv(raw),
                        'buffers':[(names[z['m_NameIndex']],z['m_Index']) for z in v['m_BufferParams']],
                        'cbBindings':[(names[z['m_NameIndex']],z['m_Index']) for z in v['m_ConstantBufferBindings']],
                        'cbVectors':{names[c['m_NameIndex']]:[(names[z['m_NameIndex']],z['m_Index'],z.get('m_Dim')) for z in c.get('m_VectorParams',[])] for c in v['m_ConstantBuffers']}})
                stages[key]=stage
            for kw,items in stages['progFragment'].items():
                # Unity 2018 metadata may contain multiple hardware tiers;
                # all exact tuples are retained, never invent a stage mapping.
                var={'keywords':kw,'stages':{k:stages[k].get(kw,[]) for k in stages}}
                pr['variants'].append(var)
                for item in items:
                    asm=[l.strip() for l in disassemble(b[item['blob']]).splitlines() if l.strip() and not l.strip().startswith('//')]
                    item['outputs']=[l for l in asm if 'o0.' in l or 'oDepth' in l or 'discard' in l]
                    if name=='GPUTools/MeshedVR/HairOptSinglePass' and mode=='FORWARDBASE':
                        assert pr['zWrite']==1 and pr['zTest']==4 and pr['srcBlend']==1 and pr['dstBlend']==0 and pr['alphaToMask']==0
                        assert all(var['stages'].values()) and all(('_Particles',2) in z['buffers'] for z in var['stages']['progDomain'])
                        h=item['sha256'];raw=b[item['blob']]
                        if h not in patched:
                            revised=patch(raw)
                            # Store exact local derivatives only in the user's
                            # isolated candidate directory, never ship assets.
                            (a.out/(h+'.blue.dxbc')).write_bytes(revised)
                            patched[h]={'sourceSha256':h,'sourceFNV64':fnv(raw),'patchedSha256':sha(revised),'patchedFNV64':fnv(revised),'sourceBlob':item['blob'],'role':'Base candidate only; no runtime permission'}
                        item['candidatePatch']=patched[h]['patchedSha256']
                if name=='GPUTools/MeshedVR/HairOptSinglePass' and mode=='FORWARDBASE':
                    ids=[]
                    for i,key in enumerate(('progVertex','progHull','progDomain','progGeometry','progFragment')):
                        variants=var['stages'][key]
                        assert len(variants)==1
                        raw=b[variants[0]['blob']]
                        ident=(i,sha(raw))
                        if ident not in exact_stages: exact_stages[ident]=(len(exact_stages),raw)
                        ids.append(exact_stages[ident][0])
                    tuple_row=(tuple(ids),2,'SHADOWS_SCREEN' in kw)
                    if tuple_row not in exact_tuples: exact_tuples.append(tuple_row)
        report['shaders'].append(sh)
    report['candidatePS']=list(patched.values())
    # Replace-only table format for the existing isolated late-segment probe;
    # do not merge into production, enable runtime or loosen exact matching.
    def arr(name,data):
        return "static const unsigned char "+name+"[]={"+",".join(str(x) for x in data)+"};\n"
    head="#pragma once\n#include <cstddef>\n#include <cstdint>\nstruct OphNativeBytecode{unsigned stage;const unsigned char*bytes;std::size_t size;uint64_t fnv;};\nstruct OphStereoTuple{unsigned ids[5],particleSlot;bool screen;const char*label;};\n"
    stage_rows=[]
    for (stage,h),(i,raw) in exact_stages.items():
        name=f"Stock03Stage{i}";head+=arr(name,raw)
        stage_rows.append(f"{{{stage},{name},sizeof({name}),0x{fnv(raw)}ull}}")
    head+="static const OphNativeBytecode OphStereoStages[]={"+",".join(stage_rows)+"};\n"
    head+="static const OphStereoTuple OphStereoTuples[]={"+",".join("{{"+",".join(map(str,ids))+"},"+str(slot)+","+str(screen).lower()+',"Stock03/HairOptSinglePass"}' for ids,slot,screen in exact_tuples)+"};\n"
    assert len(exact_tuples)==2
    (a.out/'OphStereoExactBytes.h').write_text(head,encoding='utf-8')
    bh="#pragma once\n#include <cstddef>\n#include <cstdint>\nstruct OphBluePair{const char*name;const unsigned char*original;std::size_t originalSize;const unsigned char*sanitized;std::size_t sanitizedSize;uint64_t fnv;};\n"
    rows=[]
    for i,(h,r) in enumerate(patched.items()):
        raw=exact_stages[(4,h)][1]
        revised=(a.out/(h+'.blue.dxbc')).read_bytes()
        n0=f"Stock03OrigPS{i}";n1=f"Stock03BluePS{i}"
        bh+=arr(n0,raw)+arr(n1,revised)
        rows.append(f'{{"Stock03-{h[:16]}",{n0},sizeof({n0}),{n1},sizeof({n1}),0x{fnv(raw)}ull}}')
    bh+="static const OphBluePair OphBluePairs[]={"+",".join(rows)+"};\n"
    (a.out/'OphBlueSanitizedPS.h').write_text(bh,encoding='utf-8')
    # Local data only. Stages, blue sanitizer pairs, and fixed exact tuple table.
    packed=bytearray(b"SP03DAT1"+struct.pack("<II",len(exact_stages),len(patched)))
    for (stage,h),(i,raw) in exact_stages.items():
        packed+=struct.pack("<IIQ",stage,len(raw),int(fnv(raw),16))+raw
    for h,r in patched.items():
        raw=exact_stages[(4,h)][1];revised=(a.out/(h+'.blue.dxbc')).read_bytes()
        packed+=struct.pack("<IIQ",len(raw),len(revised),int(fnv(raw),16))+raw+revised
    (a.out/'StockSP.data').write_bytes(packed)
    print("STOCK03_LOCAL_DATA",sha(packed),len(packed))
    report['tupleCount']=len(exact_tuples)
    report['uniqueStageCount']=len(exact_stages)
    assert patched
    (a.out/'manifest.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print('CPU_ONLY_PASS',len(patched),'exact Base PS candidates; no GPU/native admission')
if __name__=='__main__': main()

