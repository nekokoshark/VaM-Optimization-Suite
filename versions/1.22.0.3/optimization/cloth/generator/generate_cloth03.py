"""Generate the cloth candidate exclusively from a user's exact official 03 files."""
from __future__ import annotations
import argparse
from copy import deepcopy, copy
import hashlib
import json
from pathlib import Path
import UnityPy
from cloth_patch import patch
from compile_bounds import compile_shader

RESOURCE_SHA = "ccc19915d1a55e43ed70af1e08ba01e4ec2eff49e821fb3303f9dfac1f973333"
TEMPLATE_SHA = "b4030459e3b6858e59a4df557ac5b159e5cb23f0c4edceb69c8c846ca1bd9c86"
EXPECTED = {
    "sphere": ("ParticleSphereCollision", "83829f15507adacdd68ef2f89526ca017dd271cfd72b071df697c0f854b07e90",
               "0222014c4dfb3f2d718e7fbf3774058bf620a0a60d0e0cdfb4ff3044da63d3fc", "4bf6b5053454873dec56911fcd9d77e9f2f4017e0251f7127fb462a4ddf5eeea"),
    "line": ("ParticleLineSphereCollision", "e62fb83158469b6722129ef85b71401061cbd829ba90fe482991bf8ae26b7297",
             "d86bc6e632036bd8918c0033aaae94abc10b89f496f792d903449ec3597b7133", "d5c09ffccc6d989c2f6ec96b539123e6527d7cd0a7ff73cffefdf220e29b6299"),
}
def sha(data: bytes) -> str: return hashlib.sha256(data).hexdigest()
def expect(data: bytes, digest: str, desc: str) -> None:
    if sha(data) != digest: raise ValueError(f"{desc}: exact hash differs")
def canonical(tree) -> bytes: return json.dumps(tree, sort_keys=True).encode()
def main() -> None:
    if UnityPy.__version__ != '1.25.4': raise ValueError('UnityPy 1.25.4 required for exact reproduction')
    parser=argparse.ArgumentParser()
    parser.add_argument("--game-root",type=Path,required=True)
    parser.add_argument("--output",type=Path,required=True)
    args=parser.parse_args()
    resource=args.game_root/"VaM_Data/resources.assets"
    template=args.game_root/"VaM_Data/StreamingAssets/z_sha"
    # The template is from the user's own stock game, not a third-party assetbundle.
    expect(resource.read_bytes(),RESOURCE_SHA,"official stock compute resources")
    expect(template.read_bytes(),TEMPLATE_SHA,"official stock serialization host")
    if args.output.exists() or not args.output.parent.is_dir():raise ValueError("use an unused output in an existing directory")
    if args.output.resolve().is_relative_to(args.game_root.resolve()):raise ValueError("generate outside the original game root first")
    sources={}
    for obj in UnityPy.load(str(resource)).objects:
        if obj.type.name=="ComputeShader":
            tree=obj.read_typetree()
            if tree["m_Name"] in {v[0] for v in EXPECTED.values()}:
                if tree["m_Name"] in sources:raise ValueError("duplicate stock compute")
                sources[tree["m_Name"]]=tree
    trees=[]
    for label,(name,treehash,oldhash,newhash) in EXPECTED.items():
        original=sources[name];expect(canonical(original),treehash,name+" tree")
        tree=deepcopy(original);tree["m_Name"]="ClothBlocks_"+label
        variant=tree["variants"][0]
        if len(tree["variants"])!=1 or len(variant["kernels"])!=1:raise ValueError("stock kernel shape differs")
        kernel=variant["kernels"][0];raw=bytes(kernel["code"])
        expect(raw,oldhash,name+" input")
        new=patch(raw,label=="line");expect(new,newhash,name+" output")
        kernel["code"]=list(new)
        kernel["outBuffers"].append({"name":"clothBlockBounds","generatedName":"<noninit>","bindPoint":2})
        trees.append(tree)
    tree=deepcopy(sources["ParticleSphereCollision"])
    tree["m_Name"]="ClothBlocks_build";variant=tree["variants"][0]
    example=deepcopy(variant["kernels"][0]);variant["kernels"]=[]
    for entry,buff in (("BuildS","spheres"),("BuildL","lines")):
        kernel=deepcopy(example)
        kernel.update(name=entry,code=list(compile_shader(entry)),threadGroupSize=[64,1,1],
          cbs=[{"name":"Parameters","generatedName":"<noninit>","bindPoint":0}],
          outBuffers=[{"name":buff,"generatedName":"<noninit>","bindPoint":1},
                      {"name":"bounds","generatedName":"<noninit>","bindPoint":2}])
        variant["kernels"].append(kernel)
    variant["constantBuffers"]=[{"name":"Parameters","byteSize":16,"params":[{"name":"count","type":5,"offset":0,"arraySize":0,"rowCount":1,"colCount":1}]}]
    trees.append(tree)
    env=UnityPy.load(str(template))
    comps=sorted((o for o in env.objects if o.type.name=="ComputeShader"),key=lambda o:o.path_id)
    bundle=next(o for o in env.objects if o.type.name=="AssetBundle")
    if len(comps)!=2:raise ValueError("expected two local stock compute objects")
    serial=comps[0].assets_file
    if any(o.assets_file is not serial for o in [*comps,bundle]):raise ValueError("unexpected serialization layout")
    third=copy(comps[0]);third.path_id=3
    if third.path_id in [o.path_id for o in [*comps,bundle]]:raise ValueError("local candidate ID collision")
    comps.append(third)
    containers=[];preload=[]
    for o,t in zip(comps,trees):
        o.save_typetree(t)
        pointer={"m_FileID":0,"m_PathID":o.path_id}
        containers.append((t["m_Name"].lower()+".compute",{"preloadIndex":len(preload),"preloadSize":1,"asset":pointer}))
        preload.append(pointer)
    identity=sha(canonical(trees))
    info=bundle.read_typetree();info["m_Name"]=info["m_AssetBundleName"]="cloth03_blocks_"+identity[:16]
    info["m_Container"]=containers;info["m_PreloadTable"]=preload;info["m_Dependencies"]=[]
    bundle.save_typetree(info)
    # Drop every other original stock object and metadata dependency. Only the
    # three locally generated compute trees and the new container record remain.
    types=[comps[0].serialized_type,bundle.serialized_type]
    serial.types=types
    for o in comps:o.type_id=0
    bundle.type_id=1
    serial.objects={o.path_id:o for o in [*comps,bundle]};serial.externals=[];serial.script_types=[]
    serial.name="CAB-"+identity[:32]
    archive=next(iter(env.files.values()));archive.files={serial.name:serial}
    data=archive.save(packer="lz4")
    # Validate reopened objects before returning any candidate bytes.
    reopened=list(UnityPy.load(data).objects)
    actual={o.read_typetree()["m_Name"]:o.read_typetree() for o in reopened if o.type.name=="ComputeShader"}
    if len(reopened)!=4 or len(actual)!=3 or any(actual[t["m_Name"]]!=t for t in trees):
        raise ValueError("local generator roundtrip differs")
    expect(resource.read_bytes(),RESOURCE_SHA,"resource unchanged");expect(template.read_bytes(),TEMPLATE_SHA,"template unchanged")
    expect(data,'3958ffd53cb65eb9b1ba8a152d2b93a0e266eea1e13f9c9f6cb2acd7279a65ea','locally generated candidate')
    args.output.write_bytes(data)
    print(json.dumps({"status":"PASS","generatedLocalOnly":True,"objects":4,"sha256":sha(data),"bytes":len(data),"computeTreeHashes":{t["m_Name"]:sha(canonical(t)) for t in trees}},indent=2))
if __name__=="__main__":main()

