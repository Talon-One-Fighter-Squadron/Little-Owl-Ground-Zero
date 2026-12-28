using UnityEngine;
using static UnityEngine.Mathf;
using Net=AH16N.Airborne.AirNetwork;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    internal sealed partial class RescuePilot {
        // Native pilot remains the single mission identity. The observer only
        // retargets its visible skeleton. Host retains physics and capture.
        bool priorAnimation,posed;
        Q[] previousPose,nextPose;
        V fromRoot,toRoot,fromPelvis,toPelvis;
        Q fromHome,toHome,fromAxis,toAxis;
        float sampled,period,fadeA,fadeB;
        internal void SendPose(Net.Packet m,Transform frame){
            int n=bones.Length;
            if(n>220||m.Space<26+4*n){m.U(0);return;}
            m.Id(p);m.B(n);m.Unit(cabinFade);
            m.Short(frame.InverseTransformPoint(p.transform.position),750);
            m.Turn(Q.Inverse(frame.rotation)*p.transform.rotation);
            m.Short(frame.InverseTransformPoint(hip.position),750);
            m.Turn(Q.Inverse(frame.rotation)*hip.rotation);
            for(int j=0;j<n;j++)m.Turn(bones[j].localRotation);
        }
        internal static RescuePilot Visual(Aircraft aircraft,PilotDismounted body){
            var copy=new RescuePilot(aircraft,body,false,1,body.transform.position);
            if(!copy.hip||copy.bones==null||copy.bones.Length>220)return null;
            copy.priorAnimation=copy.anim&&copy.anim.enabled;
            copy.previousPose=new Q[copy.bones.Length];copy.nextPose=new Q[copy.bones.Length];
            return copy;
        }
        internal void CopyPose(ref Net.Input data){
            int count=data.B();
            if(count!=bones.Length||data.Left!=21+4*count)return;
            fromRoot=toRoot;fromHome=toHome;fromPelvis=toPelvis;fromAxis=toAxis;fadeA=fadeB;
            fadeB=data.Unit();toRoot=data.Short(750);toHome=data.Turn();toPelvis=data.Short(750);toAxis=data.Turn();
            var swap=previousPose;previousPose=nextPose;nextPose=swap;
            for(int i=0;i<count;i++)nextPose[i]=data.Turn();
            if(!data.Done)return;
            float now=Time.unscaledTime;
            if(!posed||now-sampled>.35f){
                fromRoot=toRoot;fromHome=toHome;fromPelvis=toPelvis;fromAxis=toAxis;fadeA=fadeB;
                System.Array.Copy(nextPose,previousPose,count);
            }
            if(anim)anim.enabled=false;
            period=Clamp(now-sampled,.02f,.14f);sampled=now;posed=true;
        }
        internal bool DrawCopy(Transform frame){
            if(!p||!hip||p.disabled||p.animationState==PilotDismounted.PilotState.dead)return false;
            if(!posed)return true;
            float t=Clamp01((Time.unscaledTime-sampled)/period);
            p.transform.SetPositionAndRotation(frame.TransformPoint(V.Lerp(fromRoot,toRoot,t)),frame.rotation*Q.Slerp(fromHome,toHome,t));
            for(int i=0;i<bones.Length;i++)bones[i].localRotation=Q.Lerp(previousPose[i],nextPose[i],t);
            hip.SetPositionAndRotation(frame.TransformPoint(V.Lerp(fromPelvis,toPelvis,t)),frame.rotation*Q.Slerp(fromAxis,toAxis,t));
            SetCabinFade(Lerp(fadeA,fadeB,t));
            return true;
        }
        internal void EndCopy(){
            ClearCabinFade();
            if(!p||!hip||!posed)return;
            RestoreBones();
            if(anim)anim.enabled=priorAnimation;
        }
    }
}
