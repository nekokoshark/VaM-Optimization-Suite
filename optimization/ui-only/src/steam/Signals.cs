using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using C=OVRInput.Controller;
namespace SteamVaM {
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
    internal static bool Curls(float[] curls,int side,float[] dst){
        if(curls==null || curls.Length<5)return false;
        for(int i=0;i<5;i++)if(float.IsNaN(curls[i])||float.IsInfinity(curls[i]))return false;
        for(int i=0;i<5;i++)dst[side*5+i]=Math.Max(0,Math.Min(1,curls[i]));
        return true;
    }
    void Skeleton(Valve.VR.SteamVR_Action_Skeleton action,int side){
        if(action!=null && action.active && action.deviceIsConnected && action.poseIsValid && Curls(action.fingerCurls,side,values))
            values[10+side]=1;
    }
    readonly float[] values=new float[12];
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
                    if(script.GetType().Name!="SteamSignals")continue;
                    JSONStorableFloat[] fields=new JSONStorableFloat[12];
                    bool valid=true;
                    for(int i=0;i<12;i++){
                        fields[i]=script.GetFloatJSONParam(Names[i]);
                        if(fields[i]==null){valid=false;break;}
                    }
                    if(valid)receivers.Add(fields);
                }
            }
            if(receivers.Count==0)return;
            Array.Clear(values,0,12);
            if(ready){
                Skeleton(Valve.VR.SteamVR_Actions.default_SkeletonLeftHand,0);
                Skeleton(Valve.VR.SteamVR_Actions.default_SkeletonRightHand,1);
            }
            for(int j=receivers.Count-1;j>=0;j--){
                var fields=receivers[j];
                if(fields[0].storable==null || !fields[0].storable.isActiveAndEnabled){receivers.RemoveAt(j);continue;}
                for(int i=0;i<12;i++)fields[i].valNoCallback=values[i];
            }
        }catch(Exception ex){signalError=true;Logger.LogError(ex);}
    }
    static readonly string[] Names={"Curl.L.Thumb","Curl.L.Index","Curl.L.Middle","Curl.L.Ring","Curl.L.Little","Curl.R.Thumb","Curl.R.Index","Curl.R.Middle","Curl.R.Ring","Curl.R.Little","Valid.HandL","Valid.HandR"};
}
}
