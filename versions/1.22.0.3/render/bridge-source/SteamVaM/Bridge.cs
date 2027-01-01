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

namespace SteamVaM {
[BepInPlugin(Id,"SteamVR OVRInput Bridge","0.2.0")]
public sealed partial class Bridge : BaseUnityPlugin {
    const string Id="local.vam.steam.input";
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern uint GetModuleFileName(IntPtr module,StringBuilder path,uint size);
    static readonly uint Size=(uint)Marshal.SizeOf(typeof(VRControllerState_t));
    static Sample now,prev;
    static Bridge owner;
    static bool ready;
    static int frame=-1;
    static IntPtr client;
    Harmony harmony;
    int next;
    internal static bool Allow(string flag,bool openvr,bool oculus,bool picoLoaded,bool steam){
        return flag=="1" && openvr && !oculus && !picoLoaded && steam;
    }
    void Awake(){
        if(Environment.GetEnvironmentVariable("VAM_STEAM_INPUT")!="1"){enabled=false;return;}
        Logger.LogInfo("Waiting for native Valve runtime and VaM OpenVR mode.");
    }
    static bool Mode(){
        var sc=SuperController.singleton;
        return sc!=null && sc.isOpenVR && !sc.isOVR;
    }
    static bool Loaded(){
        return client!=IntPtr.Zero && GetModuleHandle("vrclient_x64.dll")==client &&
            GetModuleHandle("picostreaming-openxr.dll")==IntPtr.Zero;
    }
    static bool Matches(IntPtr module,string expected){
        if(module==IntPtr.Zero || String.IsNullOrEmpty(expected))return false;
        var path=new StringBuilder(2048);
        return GetModuleFileName(module,path,2048)>0 && String.Equals(path.ToString(),expected,StringComparison.OrdinalIgnoreCase);
    }
    bool Identify(){
        if(!Mode())return false;
        client=GetModuleHandle("vrclient_x64.dll");
        var sc=SuperController.singleton;
        bool valve=Matches(client,Environment.GetEnvironmentVariable("VAM_STEAM_CLIENT")) &&
            Matches(GetModuleHandle("openvr_api.dll"),Environment.GetEnvironmentVariable("VAM_STEAM_API"));
        return Allow(Environment.GetEnvironmentVariable("VAM_STEAM_INPUT"),sc.isOpenVR,sc.isOVR,
            GetModuleHandle("picostreaming-openxr.dll")!=IntPtr.Zero,valve);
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
                Logger.LogInfo("SteamVR verified. Installed 13 OVRInput adapters; no isOVR override.");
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
    static readonly int[] sticks=new int[64];
    static int StickIndex(CVRSystem api,uint id){
        if(sticks[id]!=0 && Time.frameCount%300!=0)return sticks[id]-1;
        int pad=-1;
        for(int i=0;i<5;i++){
            ETrackedPropertyError error=ETrackedPropertyError.TrackedProp_Success;
            int kind=api.GetInt32TrackedDeviceProperty(id,ETrackedDeviceProperty.Prop_Axis0Type_Int32+i,ref error);
            if(error!=ETrackedPropertyError.TrackedProp_Success)continue;
            if(kind==(int)EVRControllerAxisType.k_eControllerAxis_Joystick){sticks[id]=i+1;return i;}
            if(kind==(int)EVRControllerAxisType.k_eControllerAxis_TrackPad)pad=i;
        }
        sticks[id]=Math.Max(0,pad)+1;
        return sticks[id]-1;
    }
    static Hand Read(CVRSystem api,ETrackedControllerRole side){
        uint id=api.GetTrackedDeviceIndexForControllerRole(side);
        if(id>=OpenVR.k_unMaxTrackedDeviceCount || id>=sticks.Length || !api.IsTrackedDeviceConnected(id))return default(Hand);
        var data=default(VRControllerState_t);
        if(api.GetControllerState(id,ref data,Size))return Hand.Decode(id,data,StickIndex(api,id));
        // A SteamVR action manifest may leave legacy controller state unavailable.
        var sc=SuperController.singleton;
        var hand=side==ETrackedControllerRole.LeftHand?SteamVR_Input_Sources.LeftHand:SteamVR_Input_Sources.RightHand;
        Vector2 v=sc.freeMoveAction==null?Vector2.zero:sc.freeMoveAction.GetAxis(hand);
        return new Hand{live=true,id=id,x=v.x,y=v.y,
            one=sc.selectAction!=null && sc.selectAction.GetState(hand),
            two=sc.menuAction!=null && sc.menuAction.GetState(hand),
            trigger=sc.UIInteractAction!=null && sc.UIInteractAction.GetState(hand)?1f:0f,
            grip=sc.grabValAction!=null?Mathf.Clamp01(sc.grabValAction.GetAxis(hand)):0f};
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
            if(now.l.live && (m&C.LTouch)!=0)Pulse(api,now.l.id,SteamVR_Input_Sources.LeftHand,us,frequency,amplitude);
            if(now.r.live && (m&C.RTouch)!=0)Pulse(api,now.r.id,SteamVR_Input_Sources.RightHand,us,frequency,amplitude);
        }catch(Exception ex){owner.Fail(ex);}
        return false;
    }
    static void Pulse(CVRSystem api,uint id,SteamVR_Input_Sources hand,ushort us,float hz,float amount){
        var h=SuperController.singleton.hapticAction;
        if(h!=null && h.GetActive(hand))h.Execute(0,0.03f,Mathf.Clamp01(hz)*320,Mathf.Clamp01(amount),hand);
        else api.TriggerHapticPulse(id,0,us);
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

