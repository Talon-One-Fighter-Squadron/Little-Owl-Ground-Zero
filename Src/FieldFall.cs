using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldControl {
        // Presentation only. EndLocal has already dropped the driver's ticket.
        // Keep the last eye pose in world coordinates, independent of the
        // dismount's ragdoll, which can disappear before the next render.
        static Person casualty;
        internal static bool Falling=>casualty!=null;
        static GlobalPosition fallOrigin;
        static Q fallRotation;
        static V fallTravel;
        static float fallTime,fallDrop,fallSide,fallDuration,fallZoom,fallPitch;
        static bool Downed(Person p)=>p!=null&&(p.health<=0||FieldMedical.Wounded(p)||
            p.state==State.Field&&p.body&&p.body.disabled);

        static bool BeginFall(Person p){
            var cam=FieldView.Lens;
            if(!FieldView.Active||!cam||view==null||!AirNetwork.Playing||DynamicMap.mapMaximized||
                !Local||p.team==null||!p.team.faction||Local.HQ!=p.team.faction)return false;
            var eye=cam.transform.position;
            var floor=new GlobalPosition(visual).ToLocalPosition();
            float height=eye.y-floor.y;
            if(height<.14f||height>2.45f)return false;
            fallOrigin=eye.ToGlobalPosition();
            fallRotation=cam.transform.rotation;
            fallZoom=cam.fieldOfView;
            fallPitch=DeltaAngle(0,fallRotation.eulerAngles.x);
            var side=Q.Euler(0,input.yaw,0)*V.right;
            var drift=read.velocity;drift.y=0;
            float bias=V.Dot(drift,side)+viewLean*1.5f;
            fallSide=Abs(bias)>.15f?Sign(bias):((p.id&1)==0?1:-1);
            float length=Clamp01(height/1.55f);
            var travel=side*(fallSide*.32f*length)+V.ClampMagnitude(drift*.125f,.42f)*length;
            // Check the shoulder path and sample the landing surface once.
            // Do not advance the camera around cover or under the terrain.
            float n=travel.magnitude;
            if(n>.001f){
                var dir=travel/n;
                var gap=FieldMotor.Clearance(p,eye,floor+V.up*.17f,.105f,dir,n+.015f);
                travel=dir*Clamp(gap-.015f,0,n);
            }
            fallTravel=travel;
            float ground=FieldMotor.Ray(p,eye+travel,V.down,height+.32f,out var hit);
            if(!hit.collider)ground=height;
            fallDrop=Max(0,Min(height+.28f,ground)-.173f);
            fallDuration=.13f+Sqrt(2*fallDrop/9.81f);
            fallTime=0;
            hud?.Dispose();hud=null;
            casualty=p;
            return true;
        }
        static float EaseFall(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
        internal static void FallFrame(){
            if(!FieldView.Active||!FieldView.Lens||!AirNetwork.Playing||!Local||
               DynamicMap.mapMaximized||!FieldView.Blocked&&FieldKeys.Down(FieldKey.Exit)){
                FinishFall();return;
            }
            fallTime+=Min(.08f,Time.deltaTime);
            float t=fallTime;
            if(t>=1.76f){FinishFall();return;}
            float k=Clamp01((t-.084f)/(fallDuration-.084f));
            float hit=Max(0,t-fallDuration);
            float jolt=Sin(hit*29)*Exp(-hit*14);
            float sink=fallDrop*(.045f*EaseFall(0,.21f,t)+.955f*k*k);
            float lean=EaseFall(.035f,fallDuration+.06f,t);
            float settle=EaseFall(fallDuration,fallDuration+.36f,t);
            var eye=fallOrigin.ToLocalPosition()+fallTravel*EaseFall(.01f,fallDuration+.12f,t)
                +V.up*(.043f*jolt-sink);
            float nod=6*EaseFall(0,.092f,t)-6*EaseFall(.092f,.26f,t);
            var turn=fallRotation*Q.Euler(nod+(4-fallPitch)*lean-3.4f*jolt-3*settle,
                fallSide*(7*lean+1.5f*settle),-fallSide*(64*lean+3*jolt-4*settle));
            FieldView.Pose(eye,turn,Lerp(fallZoom,FieldView.fieldOfView.Value,EaseFall(0,.24f,t)));
            view?.Slump(eye,turn,t,fallSide);
        }
        static void FinishFall(){
            if(!Falling)return;
            var last=casualty;casualty=null;
            try{StopView();}finally{FieldView.Release(last);}
        }
    }
    internal sealed partial class FieldArms {
        internal void Slump(V eye,Q turn,float t,float side){
            RestOptic();
            if(!root||!root.gameObject.activeSelf)return;
            if(t>=.42f){root.gameObject.SetActive(false);return;}
            // Keep both gloves registered to their actual item on the way down.
            float u=Smooth(.01f,.41f,t);
            float roll=Smooth(.025f,.31f,t);
            if(active==HandItem.Weapon&&Prism(kit))FocusGlass(0);
            var slide=new V(-side*.132f*u,-.47f*u,.067f*roll);
            root.SetPositionAndRotation(eye+turn*slide,turn*Q.Euler(34*u,-side*14*roll,side*24*roll));
        }
    }
}
