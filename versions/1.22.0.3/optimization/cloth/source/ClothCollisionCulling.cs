using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BepInEx.Logging;
using HarmonyLib;
using SimpleJSON;
using UnityEngine;
using GPUTools.Cloth.Scripts;
using GPUTools.Cloth.Scripts.Runtime.Physics;
using GPUTools.Common.Scripts.PL.Abstract;
using GPUTools.Common.Scripts.PL.Tools;
using GPUTools.Physics.Scripts.Types.Dynamic;

namespace VaM.Performance
{
    internal sealed class ClothCollisionCulling:IDisposable
    {
        private sealed class Entry
        {
            internal ClothSettings Settings;
            internal ClothPhysicsWorld World;
            internal KernelBase Kernel;
            internal ComputeShader Original,Candidate;
            internal int Id;
            internal bool Line;
        }
        private sealed class Slot
        {
            internal ComputeBuffer Source,Bounds;
            internal int Count;
            internal bool Line;
            internal long Epoch=-1;
        }
        private sealed class ProbeReceipt{internal WeakReference World;internal int Particles,Spheres,Lines;}
        private sealed class ReferenceComparer:IEqualityComparer<ComputeBuffer>
        {
            public bool Equals(ComputeBuffer a,ComputeBuffer b){return ReferenceEquals(a,b);}
            public int GetHashCode(ComputeBuffer a){return RuntimeHelpers.GetHashCode(a);}
        }
        private const string Owner="vam.performance.cloth.collision.culling";
        private const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private static ClothCollisionCulling current;
        private static readonly FieldInfo WorldField=typeof(ClothPhysics).GetField("world",Fields);
        private static readonly FieldInfo SphereField=typeof(ClothPhysicsWorld).GetField("sphereCollisionKernel",Fields);
        private static readonly FieldInfo LineField=typeof(ClothPhysicsWorld).GetField("lineSphereCollisionKernel",Fields);
        private static readonly FieldInfo IdField=typeof(KernelBase).GetField("KernelId",Fields);
        private static readonly PropertyInfo ShaderProperty=typeof(KernelBase).GetProperty("Shader",Fields);
        private static readonly Func<KernelBase,ComputeShader> ReadShader=(Func<KernelBase,ComputeShader>)Delegate.CreateDelegate(typeof(Func<KernelBase,ComputeShader>),ShaderProperty.GetGetMethod(true));
        private static readonly Action<KernelBase,ComputeShader> WriteShader=(Action<KernelBase,ComputeShader>)Delegate.CreateDelegate(typeof(Action<KernelBase,ComputeShader>),ShaderProperty.GetSetMethod(true));
        private readonly ManualLogSource log;
        private readonly Dictionary<KernelBase,Entry> entries=new Dictionary<KernelBase,Entry>();
        private readonly Dictionary<ComputeBuffer,Slot> slots=new Dictionary<ComputeBuffer,Slot>(new ReferenceComparer());
        private readonly List<KernelBase> removed=new List<KernelBase>();
        private readonly List<ComputeBuffer> retired=new List<ComputeBuffer>();
        private readonly List<ProbeReceipt> verified=new List<ProbeReceipt>();
        private AssetBundle bundle;
        private ComputeShader sphere,line,builder;
        private int sphereId,lineId,buildSphereId,buildLineId;
        private Harmony harmony;
        private bool enabled,faulted;
        private float nextScan;
        private long epoch,buildCount,reuseCount,probeCount;
        internal ClothCollisionCulling(ManualLogSource logger){log=logger;}
        internal bool Enabled{get{return enabled&&!faulted;}}
        internal int Targets{get{return entries.Count;}}
        internal int OwnedBuffers{get{return slots.Count;}}
        internal string Status(){return "clothCollision="+Enabled+" clothTargets="+Targets+" clothOwnedBounds="+OwnedBuffers+" clothBuilds="+buildCount+" clothReuses="+reuseCount+" clothProbes="+probeCount+" clothFaulted="+faulted;}

        internal void SetEnabled(bool value)
        {
            if(!value){enabled=false;Stop();faulted=false;return;}
            if(Enabled)return;
            enabled=true;faulted=false;
            try
            {
                Load();current=this;
                harmony=new Harmony(Owner);
                harmony.Patch(typeof(KernelBase).GetMethod("Dispatch"),prefix:new HarmonyMethod(typeof(ClothCollisionCulling).GetMethod("Before")));
                MethodInfo update=typeof(GPUCollidersManager).GetMethod("ComputeColliders",Fields);
                if(update==null)throw new MissingMethodException("GPUCollidersManager","ComputeColliders");
                harmony.Patch(update,postfix:new HarmonyMethod(typeof(ClothCollisionCulling).GetMethod("ShapesWritten")));
                Scan();nextScan=Time.realtimeSinceStartup+1;
                log.LogInfo("VAM_CLOTH_CULLING_ENABLED "+Status());
            }
            catch(Exception ex){Fail(ex);}
        }
        private void Load()
        {
            string path=Path.Combine(BepInEx.Paths.PluginPath,"Aery.Cloth03/ClothBlocks03.local.assetbundle");
            if(!File.Exists(path))throw new FileNotFoundException("Run the local exact03 shader generator before enabling Cloth03",path);
            byte[] data=File.ReadAllBytes(path);
            using(var digest=System.Security.Cryptography.SHA256.Create())
            {
                string sha=BitConverter.ToString(digest.ComputeHash(data)).Replace("-","").ToLowerInvariant();
                if(sha!="3958ffd53cb65eb9b1ba8a152d2b93a0e266eea1e13f9c9f6cb2acd7279a65ea")throw new InvalidDataException("Locally generated Cloth03 bundle hash differs");
            }
            bundle=AssetBundle.LoadFromMemory(data);
            if(bundle==null)throw new InvalidOperationException("Cloth bundle load failed");
            sphere=bundle.LoadAsset<ComputeShader>("clothblocks_sphere.compute");line=bundle.LoadAsset<ComputeShader>("clothblocks_line.compute");builder=bundle.LoadAsset<ComputeShader>("clothblocks_build.compute");
            if(sphere==null||line==null||builder==null)throw new InvalidOperationException("Cloth compute asset missing");
            sphereId=sphere.FindKernel("CSParticleSphereCollision");lineId=line.FindKernel("CSParticleLineSphereCollision");buildSphereId=builder.FindKernel("BuildS");buildLineId=builder.FindKernel("BuildL");
        }
        public static void ShapesWritten(){ClothCollisionCulling c=current;if(c!=null&&c.Enabled)c.epoch++;}
        public static void Before(KernelBase __instance)
        {
            ClothCollisionCulling c=current;Entry entry;
            if(c==null||!c.Enabled||!c.entries.TryGetValue(__instance,out entry))return;
            try
            {
                if(!ReferenceEquals(ReadShader(entry.Kernel),entry.Candidate)){c.Remove(entry.Kernel);return;}
                ComputeBuffer source=c.Source(entry);
                if(source==null||!source.IsValid()||source.count<32){c.Remove(entry.Kernel);return;}
                c.BindBounds(entry,source,false);
            }
            catch(Exception ex){c.Fail(ex);}
        }
        private ComputeBuffer Source(Entry entry)
        {
            if(entry.Line){GpuBuffer<GPUTools.Physics.Scripts.Types.Shapes.GPLineSphereWithDelta> b=entry.World.ProcessedLineSpheres;return b==null?null:b.ComputeBuffer;}
            GpuBuffer<GPUTools.Physics.Scripts.Types.Shapes.GPSphereWithDelta> s=entry.World.ProcessedSpheres;return s==null?null:s.ComputeBuffer;
        }
        private bool Tracked(Entry entry,ComputeBuffer source)
        {
            if(epoch==0)return false;
            if(entry.Line){var b=GPUCollidersManager.processedLineSpheresBuffer;return b!=null&&ReferenceEquals(b.ComputeBuffer,source);}
            var s=GPUCollidersManager.processedSpheresBuffer;return s!=null&&ReferenceEquals(s.ComputeBuffer,source);
        }
        private void BindBounds(Entry entry,ComputeBuffer source,bool force)
        {
            int count=source.count;Slot slot;
            if(!slots.TryGetValue(source,out slot))
            {
                if(slots.Count>=64)throw new InvalidOperationException("Cloth bounds source limit reached");
                slot=new Slot{Source=source,Count=count,Line=entry.Line,Bounds=new ComputeBuffer(Math.Max(1,(count+15)/16),32)};slots.Add(source,slot);
            }
            if(slot.Line!=entry.Line||slot.Count!=count)throw new InvalidOperationException("Cloth source layout changed in-place");
            if(force||CullingRules.ShouldBuild(slot.Epoch,epoch,slot.Count,count,Tracked(entry,source)))
            {
                int id=entry.Line?buildLineId:buildSphereId;
                builder.SetInt("count",count);builder.SetBuffer(id,entry.Line?"lines":"spheres",source);builder.SetBuffer(id,"bounds",slot.Bounds);
                builder.Dispatch(id,(count+1023)/1024,1,1);slot.Epoch=epoch;buildCount++;
            }
            else reuseCount++;
            entry.Candidate.SetBuffer(entry.Id,"clothBlockBounds",slot.Bounds);
        }
        private void Dispatch(Entry entry,ComputeShader shader,ComputeBuffer particles)
        {
            ComputeBuffer source=Source(entry);ClothPhysicsWorld world=entry.World;
            shader.SetInt("particlesLength",particles.count);shader.SetInt(entry.Line?"processedLineSpheresLength":"processedSpheresLength",source.count);
            shader.SetFloat("friction",world.Friction.Value);shader.SetFloat("staticFriction",world.StaticFriction.Value);shader.SetFloat("collisionPower",world.CollisionPower.Value);
            shader.SetBuffer(entry.Id,"particles",particles);shader.SetBuffer(entry.Id,entry.Line?"processedLineSpheres":"processedSpheres",source);
            shader.Dispatch(entry.Id,(particles.count+255)/256,1,1);
        }
        private static byte[] Bytes(GPParticle[] data)
        {
            byte[] bytes=new byte[checked(data.Length*116)];GCHandle pin=GCHandle.Alloc(data,GCHandleType.Pinned);
            try{Marshal.Copy(pin.AddrOfPinnedObject(),bytes,0,bytes.Length);}finally{pin.Free();}return bytes;
        }
        private void Probe(Entry a,Entry b)
        {
            int count=a.World.Particles.Count;if(count<=0||count>262144)throw new InvalidOperationException("Cloth probe exceeds bound");
            for(int i=verified.Count-1;i>=0;i--){ProbeReceipt previous=verified[i];object owner=previous.World.Target;if(owner==null){verified.RemoveAt(i);continue;}if(ReferenceEquals(owner,a.World)&&previous.Particles==count&&previous.Spheres==Source(a).count&&previous.Lines==Source(b).count)return;}
            GPParticle[] original=new GPParticle[count],x=new GPParticle[count],y=new GPParticle[count];a.World.Particles.ComputeBuffer.GetData(original);
            ComputeBuffer left=null,right=null;
            try
            {
                left=new ComputeBuffer(count,116);right=new ComputeBuffer(count,116);left.SetData(original);right.SetData(original);
                BindBounds(a,Source(a),true);BindBounds(b,Source(b),true);
                Dispatch(a,a.Original,left);Dispatch(b,b.Original,left);Dispatch(a,a.Candidate,right);Dispatch(b,b.Candidate,right);
                left.GetData(x);right.GetData(y);byte[] bx=Bytes(x),by=Bytes(y);
                for(int i=0;i<bx.Length;i++)if(bx[i]!=by[i])throw new InvalidOperationException("Cloth native probe differs at byte "+i);
                for(int i=verified.Count-1;i>=0;i--)if(ReferenceEquals(verified[i].World.Target,a.World))verified.RemoveAt(i);
                if(verified.Count>=64)verified.RemoveAt(0);verified.Add(new ProbeReceipt{World=new WeakReference(a.World),Particles=count,Spheres=Source(a).count,Lines=Source(b).count});
                probeCount++;
            }
            finally
            {
                if(left!=null)left.Release();if(right!=null)right.Release();
                foreach(Entry e in new[]{a,b}){e.Original.SetBuffer(e.Id,"particles",e.World.Particles.ComputeBuffer);e.Original.SetBuffer(e.Id,e.Line?"processedLineSpheres":"processedSpheres",Source(e));}
            }
        }
        private Entry Make(ClothSettings settings,ClothPhysicsWorld world,bool isLine)
        {
            KernelBase kernel=(isLine?LineField:SphereField).GetValue(world) as KernelBase;
            if(kernel==null||entries.ContainsKey(kernel))return null;
            ComputeShader original=ReadShader(kernel);int id=(int)IdField.GetValue(kernel);
            var wrapper=isLine?world.ProcessedLineSpheres.ComputeBuffer:world.ProcessedSpheres.ComputeBuffer;
            if(original==null||wrapper==null||!wrapper.IsValid()||!CullingRules.Compatible(original.name,isLine?"ParticleLineSphereCollision":"ParticleSphereCollision",id,isLine?lineId:sphereId,wrapper.count))return null;
            return new Entry{Settings=settings,World=world,Kernel=kernel,Original=original,Candidate=isLine?line:sphere,Id=id,Line=isLine};
        }
        private void Scan()
        {
            removed.Clear();foreach(var pair in entries){Entry e=pair.Value;if(e.Settings==null||!e.Settings.enabled||e.World.Particles==null||e.World.Particles.ComputeBuffer==null||!e.World.Particles.ComputeBuffer.IsValid())removed.Add(pair.Key);}
            foreach(KernelBase key in removed)Remove(key);removed.Clear();
            foreach(ClothSettings settings in UnityEngine.Object.FindObjectsOfType<ClothSettings>())
            {
                if(!settings.enabled||settings.builder==null||settings.builder.physics==null||settings.Runtime==null)continue;
                ClothPhysicsWorld world=WorldField.GetValue(settings.builder.physics) as ClothPhysicsWorld;
                if(world==null||world.Particles==null||world.ProcessedSpheres==null||world.ProcessedLineSpheres==null)continue;
                Entry a=Make(settings,world,false),b=Make(settings,world,true);
                if(a==null||b==null)continue;
                Probe(a,b);entries.Add(a.Kernel,a);entries.Add(b.Kernel,b);WriteShader(a.Kernel,a.Candidate);WriteShader(b.Kernel,b.Candidate);
            }
            RetireSlots();
        }
        private void Remove(KernelBase key)
        {
            Entry e;if(!entries.TryGetValue(key,out e))return;
            if(CullingRules.CanRestore(ReadShader(e.Kernel),e.Candidate))WriteShader(e.Kernel,e.Original);
            entries.Remove(key);
        }
        private void RetireSlots()
        {
            retired.Clear();foreach(var pair in slots){bool used=false;foreach(Entry e in entries.Values)if(ReferenceEquals(Source(e),pair.Key)){used=true;break;}if(!used)retired.Add(pair.Key);}
            foreach(ComputeBuffer key in retired){slots[key].Bounds.Release();slots.Remove(key);}retired.Clear();
        }
        internal void Tick()
        {
            if(!Enabled)return;
            try
            {
                if(SuperController.singleton==null||SuperController.singleton.isLoading){ClearEntries();nextScan=0;return;}
                if(Time.realtimeSinceStartup>=nextScan){Scan();nextScan=Time.realtimeSinceStartup+1;}
            }
            catch(Exception ex){Fail(ex);}
        }
        private void ClearEntries()
        {
            foreach(Entry entry in entries.Values)if(CullingRules.CanRestore(ReadShader(entry.Kernel),entry.Candidate))WriteShader(entry.Kernel,entry.Original);
            entries.Clear();foreach(Slot slot in slots.Values)slot.Bounds.Release();slots.Clear();removed.Clear();retired.Clear();
        }
        private void Stop()
        {
            if(ReferenceEquals(current,this))current=null;
            if(harmony!=null){harmony.UnpatchAll(Owner);harmony=null;}
            try{ClearEntries();}
            finally{if(bundle!=null){bundle.Unload(true);bundle=null;}sphere=line=builder=null;epoch=0;}
            log.LogInfo("VAM_CLOTH_CULLING_DISABLED originalPathRestored=1 ownedBuffers="+OwnedBuffers);
        }
        private void Fail(Exception error){enabled=false;faulted=true;Stop();log.LogError("VAM_CLOTH_CULLING_FAILED "+error);}
        public void Dispose(){enabled=false;Stop();}
    }
}

