using System;
using Valve.VR;
using UnityEngine;
using C=OVRInput.Controller;
using B=OVRInput.Button;
using A=OVRInput.Axis1D;
using S=OVRInput.Axis2D;

namespace SteamVaM {
internal struct Hand {
    internal bool live,one,two,click;
    internal float trigger,grip,x,y;
    internal uint id;
    static float Clip(float f,float min) {
        return float.IsNaN(f)||float.IsInfinity(f)?0:Math.Min(1,Math.Max(min,f));
    }
    internal static Hand Decode(uint id,VRControllerState_t s,int axis=0) {
        // Prefer the advertised joystick; fall back to the legacy trackpad.
        if(axis<0||axis>4)axis=0;
        var stick=axis==1?s.rAxis1:axis==2?s.rAxis2:axis==3?s.rAxis3:axis==4?s.rAxis4:s.rAxis0;
        ulong b=s.ulButtonPressed;
        Hand h=new Hand {id=id,live=true,one=(b&128)!=0,two=(b&2)!=0,
            click=(b&(1UL<<(32+axis)))!=0,trigger=axis==1?0:Clip(s.rAxis1.x,0),grip=axis==2?0:Clip(s.rAxis2.x,0),
            x=Clip(stick.x,-1),y=Clip(stick.y,-1)};
        if(h.grip==0 && (b&4)!=0) h.grip=1;
        if(axis!=1 && h.trigger==0 && (b&(1UL<<33))!=0) h.trigger=1;
        return h;
    }
    internal B Buttons(bool second,bool xy) {
        if(!live) return 0;
        B b=0;
        if(one) b|=xy?B.Three:B.One;
        if(two) b|=xy?B.Four:B.Two;
        if(click) b|=second?B.SecondaryThumbstick:B.PrimaryThumbstick;
        if(trigger>=0.5f) b|=second?B.SecondaryIndexTrigger:B.PrimaryIndexTrigger;
        if(grip>=0.5f) b|=second?B.SecondaryHandTrigger:B.PrimaryHandTrigger;
        if(x>0.5f) b|=second?B.SecondaryThumbstickRight:B.PrimaryThumbstickRight;
        if(x< -0.5f) b|=second?B.SecondaryThumbstickLeft:B.PrimaryThumbstickLeft;
        if(y>0.5f) b|=second?B.SecondaryThumbstickUp:B.PrimaryThumbstickUp;
        if(y< -0.5f) b|=second?B.SecondaryThumbstickDown:B.PrimaryThumbstickDown;
        return b;
    }
}
internal struct Sample {
    internal Hand l,r;
    internal C Connected {get{return (l.live?C.LTouch:0)|(r.live?C.RTouch:0);}}
    internal static C Mask(C c) {
        return (c&C.Active)!=0 ? C.Touch : c&C.Touch;
    }
    internal B Buttons(C c) {
        switch(Mask(c)){
            case C.Touch:return l.Buttons(false,true)|r.Buttons(true,false);
            case C.LTouch:return l.Buttons(false,false);
            case C.RTouch:return r.Buttons(false,false);
            default:return 0;
        }
    }
    internal float Axis(C c,A mask) {
        C m=Mask(c);
        Hand p=m==C.RTouch?r:l;
        float v=0;
        if(m!=0 && p.live) {
            if((mask&A.PrimaryIndexTrigger)!=0) v=p.trigger;
            if((mask&A.PrimaryHandTrigger)!=0) v=Math.Max(v,p.grip);
        }
        if(m==C.Touch && r.live) {
            if((mask&A.SecondaryIndexTrigger)!=0) v=Math.Max(v,r.trigger);
            if((mask&A.SecondaryHandTrigger)!=0) v=Math.Max(v,r.grip);
        }
        return v;
    }
    internal Vector2 Stick(C c,S mask) {
        C m=Mask(c);
        Hand p=m==C.RTouch?r:l;
        if((mask&S.PrimaryThumbstick)==0 || !p.live) p=default(Hand);
        if(m==C.Touch && (mask&S.SecondaryThumbstick)!=0 && r.live && r.x*r.x+r.y*r.y>p.x*p.x+p.y*p.y) p=r;
        return m==0?default(Vector2):new Vector2(p.x,p.y);
    }
    internal static ushort Pulse(float frequency,float amplitude) {
        if(!(frequency>0) || !(amplitude>0) || float.IsInfinity(amplitude)) return 0;
        return (ushort)Math.Max(1,(int)(Math.Min(amplitude,1f)*3999));
    }
    internal static bool Edge(Sample a,Sample b,C c,B mask) {
        return (a.Buttons(c)&mask)==0 && (b.Buttons(c)&mask)!=0;
    }
}
}
