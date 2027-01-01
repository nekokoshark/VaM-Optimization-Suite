using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using C=OVRInput.Controller;
namespace PicoVaM {
public sealed partial class Bridge {
    static Transform Mount(C controller){
        var sc=SuperController.singleton;
        if(sc.ViveRig==null)return null;
        if(controller==C.LTouch && now.l.live)return sc.viveCenterHandLeft;
        if(controller==C.RTouch && now.r.live)return sc.viveCenterHandRight;
        return null;
    }
    static bool Tracked(C controllerType,ref bool __result){
        if(!Handle(controllerType))return true;
        var t=Mount(controllerType);
        __result=t!=null && t.gameObject.activeInHierarchy;
        return false;
    }
    static bool Position(C controllerType,ref Vector3 __result){
        if(!Handle(controllerType))return true;
        var t=Mount(controllerType);
        __result=t!=null && t.gameObject.activeInHierarchy?SuperController.singleton.ViveRig.InverseTransformPoint(t.position):Vector3.zero;
        return false;
    }
    static bool Rotation(C controllerType,ref Quaternion __result){
        if(!Handle(controllerType))return true;
        var t=Mount(controllerType);
        __result=t!=null && t.gameObject.activeInHierarchy?Quaternion.Inverse(SuperController.singleton.ViveRig.rotation)*t.rotation:Quaternion.identity;
        return false;
    }
    [DllImport("kernel32.dll",ExactSpelling=true,CharSet=CharSet.Ansi)]
    static extern IntPtr GetProcAddress(IntPtr module,string name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int ReadSignals([Out,MarshalAs(UnmanagedType.LPArray,SizeConst=87)]float[] dest,int length);
    ReadSignals read;
    IntPtr module;
    readonly float[] values=new float[87];
    readonly List<JSONStorableFloat[]> receivers=new List<JSONStorableFloat[]>();
    int scanAt;
    bool signalError;
    void Publish(){
        if(signalError)return;
        try {
            if(Time.frameCount>=scanAt){
                scanAt=Time.frameCount+150;
                receivers.Clear();
                foreach(MVRScript script in UnityEngine.Object.FindObjectsOfType(typeof(MVRScript))){
                    if(script.GetType().Name!="PicoSignals")continue;
                    JSONStorableFloat[] fields=new JSONStorableFloat[87];
                    bool valid=true;
                    for(int i=0;i<87;i++){
                        fields[i]=script.GetFloatJSONParam(Names[i]);
                        if(fields[i]==null){valid=false;break;}
                    }
                    if(valid)receivers.Add(fields);
                }
                var h=GetModuleHandle("PicoSignals.dll");
                if(h!=module){
                    read=null;module=h;
                    if(h!=IntPtr.Zero){
                        var p=GetProcAddress(h,"PicoRead");
                        if(p!=IntPtr.Zero)read=(ReadSignals)Marshal.GetDelegateForFunctionPointer(p,typeof(ReadSignals));
                    }
                    Logger.LogInfo("PICO tracking layer attached: "+(read!=null));
                }
            }
            if(receivers.Count==0)return;
            if(!ready || read==null || GetModuleHandle("PicoSignals.dll")!=module || read(values,87)!=1)Array.Clear(values,0,87);
            for(int j=receivers.Count-1;j>=0;j--){
                var fields=receivers[j];
                if(fields[0].storable==null || !fields[0].storable.isActiveAndEnabled){receivers.RemoveAt(j);continue;}
                for(int i=0;i<87;i++)fields[i].valNoCallback=values[i];
            }
        }catch(Exception ex){signalError=true;Logger.LogError(ex);}
    }
    static readonly string[] Names={"Face.BROW_LOWERER_L",
"Face.BROW_LOWERER_R",
"Face.CHEEK_PUFF_L",
"Face.CHEEK_PUFF_R",
"Face.CHEEK_RAISER_L",
"Face.CHEEK_RAISER_R",
"Face.CHEEK_SUCK_L",
"Face.CHEEK_SUCK_R",
"Face.CHIN_RAISER_B",
"Face.CHIN_RAISER_T",
"Face.DIMPLER_L",
"Face.DIMPLER_R",
"Face.EYES_CLOSED_L",
"Face.EYES_CLOSED_R",
"Face.EYES_LOOK_DOWN_L",
"Face.EYES_LOOK_DOWN_R",
"Face.EYES_LOOK_LEFT_L",
"Face.EYES_LOOK_LEFT_R",
"Face.EYES_LOOK_RIGHT_L",
"Face.EYES_LOOK_RIGHT_R",
"Face.EYES_LOOK_UP_L",
"Face.EYES_LOOK_UP_R",
"Face.INNER_BROW_RAISER_L",
"Face.INNER_BROW_RAISER_R",
"Face.JAW_DROP",
"Face.JAW_SIDEWAYS_LEFT",
"Face.JAW_SIDEWAYS_RIGHT",
"Face.JAW_THRUST",
"Face.LID_TIGHTENER_L",
"Face.LID_TIGHTENER_R",
"Face.LIP_CORNER_DEPRESSOR_L",
"Face.LIP_CORNER_DEPRESSOR_R",
"Face.LIP_CORNER_PULLER_L",
"Face.LIP_CORNER_PULLER_R",
"Face.LIP_FUNNELER_LB",
"Face.LIP_FUNNELER_LT",
"Face.LIP_FUNNELER_RB",
"Face.LIP_FUNNELER_RT",
"Face.LIP_PRESSOR_L",
"Face.LIP_PRESSOR_R",
"Face.LIP_PUCKER_L",
"Face.LIP_PUCKER_R",
"Face.LIP_STRETCHER_L",
"Face.LIP_STRETCHER_R",
"Face.LIP_SUCK_LB",
"Face.LIP_SUCK_LT",
"Face.LIP_SUCK_RB",
"Face.LIP_SUCK_RT",
"Face.LIP_TIGHTENER_L",
"Face.LIP_TIGHTENER_R",
"Face.LIPS_TOWARD",
"Face.LOWER_LIP_DEPRESSOR_L",
"Face.LOWER_LIP_DEPRESSOR_R",
"Face.MOUTH_LEFT",
"Face.MOUTH_RIGHT",
"Face.NOSE_WRINKLER_L",
"Face.NOSE_WRINKLER_R",
"Face.OUTER_BROW_RAISER_L",
"Face.OUTER_BROW_RAISER_R",
"Face.UPPER_LID_RAISER_L",
"Face.UPPER_LID_RAISER_R",
"Face.UPPER_LIP_RAISER_L",
"Face.UPPER_LIP_RAISER_R",
"Curl.L.Thumb",
"Curl.L.Index",
"Curl.L.Middle",
"Curl.L.Ring",
"Curl.L.Little",
"Curl.R.Thumb",
"Curl.R.Index",
"Curl.R.Middle",
"Curl.R.Ring",
"Curl.R.Little",
"Gaze.L.X",
"Gaze.L.Y",
"Gaze.L.Z",
"Gaze.R.X",
"Gaze.R.Y",
"Gaze.R.Z",
"Valid.HandL",
"Valid.HandR",
"Valid.GazeL",
"Valid.GazeR",
"Valid.Face",
"Enabled.Hand",
"Enabled.Gaze",
"Enabled.Face"};
}
}
