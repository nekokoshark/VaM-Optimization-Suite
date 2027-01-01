using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Valve.VR;
using C=OVRInput.Controller;
using B=OVRInput.Button;
using A=OVRInput.Axis1D;
using S=OVRInput.Axis2D;

namespace PicoVaM {
[BepInPlugin(Id,"PICO XR OVRInput Bridge","0.2.0")]
public sealed partial class Bridge : BaseUnityPlugin {
    const string Id="local.vam.pico.input";
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern uint GetModuleFileName(IntPtr module,StringBuilder path,uint size);
    static readonly uint Size=(uint)Marshal.SizeOf(typeof(VRControllerState_t));
    static Sample now,prev;
    static Bridge owner;
    static bool ready;
    static int frame=-1;
    static IntPtr pico;
    Harmony harmony;
    int next;
    internal static bool Allow(string flag,bool openvr,bool oculus,bool picoLoaded,bool steam){
        return flag=="1" && openvr && !oculus && picoLoaded && !steam;
    }
    void Awake(){
        if(Environment.GetEnvironmentVariable("VAM_PICO_INPUT")!="1"){enabled=false;return;}
        Logger.LogInfo("Waiting for PICO streaming runtime and VaM OpenComposite mode.");
    }
    static bool Mode(){
        var sc=SuperController.singleton;
        return sc!=null && sc.isOpenVR && !sc.isOVR;
    }
    static bool Loaded(){
        return pico!=IntPtr.Zero && GetModuleHandle("picostreaming-openxr.dll")==pico &&
            GetModuleHandle("vrclient_x64.dll")==IntPtr.Zero && GetModuleHandle("vrclient.dll")==IntPtr.Zero;
    }
    bool Identify(){
        if(!Mode()) return false;
        pico=GetModuleHandle("picostreaming-openxr.dll");
        if(!Loaded())return false;
        var buf=new StringBuilder(1024);
        if(GetModuleFileName(pico,buf,1024)==0)return false;
        string expected=Environment.GetEnvironmentVariable("ProgramFiles")+@"\PICO Streaming Service\openxr_runtime_pc\PicoStreamingXRRuntime\picostreaming-openxr.dll";
        var sc=SuperController.singleton;
        return Allow(Environment.GetEnvironmentVariable("VAM_PICO_INPUT"),sc.isOpenVR,sc.isOVR,
            String.Equals(buf.ToString(),expected,StringComparison.OrdinalIgnoreCase),!Loaded());
    }
    void Update(){
        try {
            if(harmony==null){
                if(Time.frameCount<next)return;
                next=Time.frameCount+90;
                if(!Identify())return;
                owner=this;
                harmony=new Harmony(Id);
                foreach(var item in Targets()) harmony.Patch(item.Key,new HarmonyMethod(item.Value));
                Logger.LogInfo("PICO verified. Installed 13 OVRInput adapters; no isOVR override.");
            }
            Refresh();
            Publish();
        }catch(Exception e){Fail(e);}
    }
    internal static System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<MethodInfo,MethodInfo>> Targets(){
        yield return Pair("GetLocalControllerPosition","Position",typeof(C));
        yield return Pair("GetLocalControllerRotation","Rotation",typeof(C));
        yield return Pair("GetControllerPositionTracked","Tracked",typeof(C));
        yield return Pair("GetControllerOrientationTracked","Tracked",typeof(C));
        yield return Pair("Get","Pressed",typeof(B),typeof(C));
        yield return Pair("GetDown","Down",typeof(B),typeof(C));
        yield return Pair("GetUp","Up",typeof(B),typeof(C));
        yield return Pair("Get","Axis",typeof(A),typeof(C));
        yield return Pair("Get","Stick",typeof(S),typeof(C));
        yield return Pair("IsControllerConnected","Connected",typeof(C));
        yield return Pair("GetConnectedControllers","Devices");
        yield return Pair("GetActiveController","Active");
        yield return Pair("SetControllerVibration","Vibrate",typeof(float),typeof(float),typeof(C));
    }
    static System.Collections.Generic.KeyValuePair<MethodInfo,MethodInfo> Pair(string name,string prefix,params Type[] args){
        var original=typeof(OVRInput).GetMethod(name,args);
        var patch=typeof(Bridge).GetMethod(prefix,BindingFlags.Static|BindingFlags.NonPublic);
        if(original==null || patch==null) throw new MissingMethodException(name);
        return new System.Collections.Generic.KeyValuePair<MethodInfo,MethodInfo>(original,patch);
    }
    static Hand Read(CVRSystem api,ETrackedControllerRole side){
        uint id=api.GetTrackedDeviceIndexForControllerRole(side);
        VRControllerState_t data=default(VRControllerState_t);
        if(id>=OpenVR.k_unMaxTrackedDeviceCount || !api.IsTrackedDeviceConnected(id) ||
            !api.GetControllerState(id,ref data,Size))return default(Hand);
        return Hand.Decode(id,data);
    }
    static void Refresh(){
        int f=Time.frameCount;
        if(f==frame)return;
        frame=f;
        ready=false;
        prev=now;now=default(Sample);
        if(!Mode() || !Loaded())return;
        var api=OpenVR.System;
        if(api==null)return;
        now=new Sample{l=Read(api,ETrackedControllerRole.LeftHand),r=Read(api,ETrackedControllerRole.RightHand)};
        ready=true;
        if(now.Connected!=prev.Connected)owner.Logger.LogInfo("Input devices: "+now.Connected);
    }
    static bool Handle(C mask){
        if(owner==null || Sample.Mask(mask)==0 || !Mode())return false;
        try{Refresh();return ready;}catch(Exception ex){owner.Fail(ex);return false;}
    }
    static bool Pressed(B virtualMask,C controllerMask,ref bool __result){
        if(!Handle(controllerMask))return true;
        __result=(now.Buttons(controllerMask)&virtualMask)!=0;return false;
    }
    static bool Down(B virtualMask,C controllerMask,ref bool __result){
        if(!Handle(controllerMask))return true;
        __result=Sample.Edge(prev,now,controllerMask,virtualMask);return false;
    }
    static bool Up(B virtualMask,C controllerMask,ref bool __result){
        if(!Handle(controllerMask))return true;
        __result=Sample.Edge(now,prev,controllerMask,virtualMask);return false;
    }
    static bool Axis(A virtualMask,C controllerMask,ref float __result){
        if(!Handle(controllerMask))return true;
        __result=now.Axis(controllerMask,virtualMask);return false;
    }
    static bool Stick(S virtualMask,C controllerMask,ref Vector2 __result){
        if(!Handle(controllerMask))return true;
        __result=now.Stick(controllerMask,virtualMask);return false;
    }
    static bool Connected(C controller,ref bool __result){
        if(!Handle(controller))return true;
        __result=controller==C.Active?now.Connected!=0:(now.Connected&controller)==controller;return false;
    }
    static bool Devices(ref C __result){
        if(!Handle(C.Touch))return true;
        __result=now.Connected;return false;
    }
    static bool Active(ref C __result){
        if(!Handle(C.Touch))return true;
        __result=now.Connected==0?C.None:C.Touch;return false;
    }
    static bool Vibrate(float frequency,float amplitude,C controllerMask){
        if(!Handle(controllerMask))return true;
        ushort us=Sample.Pulse(frequency,amplitude);
        if(us==0)return false;
        try{
            var api=OpenVR.System;
            C m=Sample.Mask(controllerMask);
            if(now.l.live && (m&C.LTouch)!=0)api.TriggerHapticPulse(now.l.id,0,us);
            if(now.r.live && (m&C.RTouch)!=0)api.TriggerHapticPulse(now.r.id,0,us);
        }catch(Exception ex){owner.Fail(ex);}
        return false;
    }
    void Fail(Exception e){Logger.LogError(e);enabled=false;Stop();}
    void OnDestroy(){if(harmony!=null)Stop();}
    void Stop(){
        ready=false;
        if(receivers.Count>0)Publish();
        owner=null;frame=-1;now=prev=default(Sample);
        if(harmony!=null){harmony.UnpatchAll(Id);harmony=null;}
    }
}
}

