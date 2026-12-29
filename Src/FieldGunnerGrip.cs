using System;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using U=UnityEngine.Object;

namespace AH16N.Airborne {
    internal static partial class FieldGunner {
        static readonly V spade=new V(0,.04f,-.331f);
        static V RightHand=>spade+V.right*.059f;
        static Q RightWrist=>Q.Euler(0,7,0);

        // Points are measured in the elevation joint's frame. The housing is
        // rigid on both fits. Follow the rear face, staying outside the receiver.
        struct Beat {
            internal readonly float time;
            internal readonly V at,angles;
            internal V tangent;
            internal Beat(float t,float x,float y,float z,float pitch,float yaw,float roll){
                time=t;at=new V(x,y,z);angles=new V(pitch,yaw,roll);tangent=V.zero;
            }
        }
        static float Slope(float a,float b)=>a*b<=0?0:2*a*b/(a+b);
        static Beat[] Reach(){
            var track=new[]{
                new Beat(0,-.059f,.040f,-.331f,0,-7,0),
                // Peel away outside the spade and lift to the retaining catch.
                new Beat(.032f,-.070f,.057f,-.335f,-4,-10,-8),
                new Beat(.077f,-.122f,.143f,-.310f,0,6,-13),
                new Beat(.111f,-.157f,.145f,-.225f,4,9,-15),
                new Beat(.160f,-.171f,.184f,-.095f,9,21,-40),
                new Beat(.195f,-.158f,.193f,-.095f,8,10,-18),
                new Beat(.217f,-.160f,.185f,-.098f,10,12,-24),
                // Draw back inside the window sill, then press the feed home.
                new Beat(.270f,-.192f,.158f,-.181f,14,20,-32),
                new Beat(.344f,-.195f,.096f,-.219f,26,15,-45),
                new Beat(.403f,-.172f,.082f,-.241f,32,10,-32),
                new Beat(.450f,-.177f,.065f,-.228f,24,16,-21),
                new Beat(.516f,-.199f,.093f,-.212f,14,19,-30),
                new Beat(.595f,-.205f,.116f,-.169f,10,24,-39),
                new Beat(.659f,-.176f,.180f,-.111f,9,22,-43),
                // Seat firmly, check tension, then lock and regrip.
                new Beat(.681f,-.171f,.184f,-.095f,9,21,-40),
                new Beat(.705f,-.173f,.182f,-.104f,10,23,-44),
                new Beat(.741f,-.169f,.186f,-.095f,9,19,-39),
                new Beat(.781f,-.158f,.193f,-.095f,8,10,-18),
                new Beat(.826f,-.170f,.173f,-.115f,12,21,-34),
                new Beat(.851f,-.171f,.179f,-.095f,9,21,-40),
                new Beat(.903f,-.157f,.145f,-.225f,4,9,-15),
                new Beat(.931f,-.122f,.143f,-.310f,0,6,-13),
                new Beat(.972f,-.064f,.050f,-.332f,-2,-7,-4),
                new Beat(1,-.059f,.040f,-.331f,0,-7,0)
            };
            for(int i=1;i<track.Length-1;i++){
                V a=(track[i].at-track[i-1].at)/(track[i].time-track[i-1].time);
                V b=(track[i+1].at-track[i].at)/(track[i+1].time-track[i].time);
                track[i].tangent=new V(Slope(a.x,b.x),Slope(a.y,b.y),Slope(a.z,b.z));
            }
            return track;
        }
        static class Loading {
            internal static readonly Beat[] path=Reach();
        }
        // Both the exterior IK and local hands follow the gun's reload timer.
        // The remaining fraction counts down. Sample between physics ticks.
        static float Feed(Seat s){
            float remaining=s.gun.GetReloadProgress();
            if(remaining<=0)return 0;
            float seconds=reload(s.gun);
            float sub=Time.fixedDeltaTime-(float)(Time.timeAsDouble-Time.fixedTimeAsDouble);
            return Clamp01(1-remaining-(seconds>0?Max(0,sub)*remaining/seconds:0));
        }
        static float Fade(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
        // Release the spade, take the catch, loosen to reposition, then
        // press and settle the fingers individually around the grip.
        static float Fingers(float t){
            if(t<=0||t>=1)return 0;
            return .96f*Fade(.006f,.089f,t)-.64f*Fade(.136f,.191f,t)
                 +.42f*Fade(.234f,.346f,t)-.52f*Fade(.380f,.451f,t)
                 +.70f*Fade(.470f,.610f,t)-.54f*Fade(.676f,.740f,t)
                 +.48f*Fade(.789f,.855f,t)-.86f*Fade(.904f,.997f,t);
        }
        static void GripAt(float time,out V at,out Q facing){
            if(time<=0||time>=1){
                at=new V(-.059f,.04f,-.331f);facing=Q.Euler(0,-7,0);return;
            }
            var path=Loading.path;
            int i=0,hi=path.Length-1;
            while(hi-i>1){
                int middle=(i+hi)>>1;
                if(path[middle].time<=time)i=middle;else hi=middle;
            }
            ref readonly var a=ref path[i];
            ref readonly var b=ref path[hi];
            float span=b.time-a.time,u=(time-a.time)/span,e=u*u*(3-2*u);
            at=V.LerpUnclamped(a.at,b.at,e)+span*u*(1-u)*((1-u)*a.tangent-u*b.tangent);
            float open=Fingers(time);
            float brace=Fade(.053f,.155f,time)-Fade(.222f,.328f,time)
                       +Fade(.503f,.651f,time)-Fade(.855f,.936f,time);
            var angles=V.LerpUnclamped(a.angles,b.angles,e);
            angles.y-=open*22+brace*34;
            angles.x-=open*11;
            // The extended fingers add reach. Roll the wrist back and lay
            // the pads against the tilted face, clear of the receiver.
            at+=new V(.033f*brace,.010f*open,-.040f*open-.010f*brace);
            facing=Q.Euler(angles);
        }
        // In barrel space the spade grips are fixed. Parent the close detail
        // to the same frame to avoid a frame of lag on a moving aircraft.
        sealed class NearHands {
            Transform root,left,right,armL,armR;
            Mesh sleeve;
            JavelinHands.WindowHand fingers;
            Material cloth;
            Texture2D weave;
            float last=-1;
            internal void Build(Seat s){
                root=new GameObject("INF / Spade grips").transform;
                root.SetParent(s.barrel,false);
                right=Gear.Glove(root,false);
                if(!right)throw new InvalidOperationException("Window grip unavailable");
                left=new GameObject("Left / feed hand",typeof(MeshFilter),typeof(MeshRenderer)).transform;
                left.SetParent(root,false);
                fingers=new JavelinHands.WindowHand(left.GetComponent<MeshFilter>());
                left.GetComponent<MeshRenderer>().sharedMaterial=right.GetComponentInChildren<Renderer>(true).sharedMaterial;
                sleeve=FieldArms.Sleeve();
                weave=FieldArms.Fabric(Rider.IsPala(s.air));
                cloth=new Material(left.GetComponentInChildren<Renderer>(true).sharedMaterial){name="Ibis flight sleeves"};
                cloth.SetTexture("_BaseMap",weave);cloth.SetFloat("_Smoothness",.17f);
                Transform Cuff(string label){
                    var t=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                    t.SetParent(root,false);
                    t.GetComponent<MeshFilter>().sharedMesh=sleeve;
                    t.GetComponent<MeshRenderer>().sharedMaterial=cloth;
                    return t;
                }
                armL=Cuff("Left cuff");armR=Cuff("Right cuff");
                foreach(var l in root.GetComponentsInChildren<LODGroup>(true))l.ForceLOD(0);
                foreach(var r in root.GetComponentsInChildren<Renderer>(true)){
                    r.gameObject.layer=PhysicsLayers.Default;
                    r.shadowCastingMode=ShadowCastingMode.Off;r.allowOcclusionWhenDynamic=false;
                    r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                }
                Set(right,armR,1,RightHand,RightWrist);
                Pose(s);
            }
            static void Set(Transform glove,Transform cuff,int side,V grip,Q rotation){
                glove.SetLocalPositionAndRotation(grip,rotation);
                V wrist=grip+rotation*new V(side*.032f,-.010f,-.061f);
                V elbow=new V(side*.252f,-.158f,-.635f);
                if(side<0){
                    float reach=SmoothStep(0,1,InverseLerp(-.331f,-.095f,grip.z));
                    elbow+=reach*new V(-.023f,.133f,.220f);
                    elbow.y+=Min(0,grip.y-.04f)*.68f;
                }
                V fore=wrist-elbow;
                cuff.SetLocalPositionAndRotation(wrist,Q.LookRotation(fore,V.up));
                cuff.localScale=new V(1,1,fore.magnitude);
            }
            internal void Pose(Seat s){
                if(!root)return;
                float time=Feed(s);
                if(time==last)return;
                last=time;
                GripAt(time,out var grip,out var wrist);
                Set(left,armL,-1,grip,wrist);
                fingers.Flex(Fingers(time));
            }
            internal void Destroy(){
                if(root){root.gameObject.SetActive(false);U.Destroy(root.gameObject);}
                fingers?.Release();
                if(sleeve)U.Destroy(sleeve);
                if(cloth)U.Destroy(cloth);
                if(weave)U.Destroy(weave);
            }
        }
    }
}
