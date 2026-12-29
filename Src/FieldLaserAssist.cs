using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        static Unit SurveyVehicle(RaycastHit hit){
            var u=HitUnit(hit);
            return u is GroundVehicle||u is Aircraft||u is Ship||
                u is Container&&u.definition&&u.definition.jsonKey==Transport.GuardId?u:null;
        }
        // The local optic samples a tiny area of the image. The centre ray
        // takes priority, including when a friendly crosses the sight.
        internal static Unit PickLaserVehicle(Person p,V eye,Q turn,bool narrow,bool diagonal,out V anchor){
            anchor=default;
            V forward=turn*V.forward;
            var hit=SurveyRay(p,eye,forward);
            float depth=hit.collider?hit.distance+.25f:LaserRange;
            float radius=Tan((narrow?.115f:.20f)*Deg2Rad);
            V side=turn*(diagonal?new V(.707107f,.707107f,0):V.right)*radius;
            V up=V.Cross(forward,side);
            for(int i=0;i<=4;i++){
                V direction=forward;
                if(i>0){
                    direction=(forward+(i==1?side:i==2?-side:i==3?up:-up)).normalized;
                    hit=SurveyRay(p,eye,direction);
                    if(hit.distance>depth)continue;
                }
                var u=SurveyVehicle(hit);
                if(!u)continue;
                if(!Identified(p.team.faction,u)||!VisibleHit(u,eye)){
                    if(i==0)return null;
                    continue;
                }
                anchor=LaserAnchor(u,hit.point,direction);
                return u;
            }
            return null;
        }
        internal static bool LaserPatchVisible(Person p,V eye,Unit u,V offset){
            return Identified(p.team.faction,u)&&offset.sqrMagnitude>.01f&&
                offset.sqrMagnitude<=LaserRange*LaserRange&&
                SurveyVehicle(SurveyRay(p,eye,offset.normalized))==u&&VisibleHit(u,eye);
        }
    }

    internal static partial class FieldControl {
        // One local optic. No target ID, aimpoint or lock is submitted to
        // the host. Trace still tests the exact ray from the soldier's eye.
        static Unit laserFollow;
        static V laserAnchor;
        static float laserProbeAt,laserYaw,laserPitch;
        static bool laserHeld,laserDiagonal;
        static void ResetLaserAssist(){
            laserFollow=null;laserProbeAt=0;laserHeld=laserDiagonal=false;
        }
        static void AssistLaser(float dt){
            if(input.item!=HandItem.Laser||!input.Has(FieldBits.Aim)||!input.Has(FieldBits.Fire)||
                aim<=.68f||!valid||read.wall||read.loading||read.running||read.joined||
                !FieldView.Lens||FieldView.Blocked||dt<=0){
                if(laserHeld)ResetLaserAssist();
                return;
            }
            float now=Time.time;
            // Never cancel a player's turn. Suppress pickup briefly between
            // mouse events, including at frame rates above the mouse poll rate.
            if(laserHeld&&(Abs(DeltaAngle(laserYaw,input.yaw))>.0005f||Abs(input.pitch-laserPitch)>.0005f)){
                laserFollow=null;laserProbeAt=now+.14f;
            }
            laserHeld=true;laserYaw=input.yaw;laserPitch=input.pitch;
            if(!laserFollow&&now<laserProbeAt)return;
            V eye=FieldView.Lens.transform.position;
            if(!laserFollow){
                laserProbeAt=now+.072f;
                laserFollow=FieldSignals.PickLaserVehicle(local,eye,input.Turn,laserZoom,laserDiagonal,out laserAnchor);
                laserDiagonal=!laserDiagonal;
                if(!laserFollow)return;
            }
            V delta=laserFollow.transform.TransformPoint(laserAnchor)-eye;
            float yaw=DeltaAngle(input.yaw,Atan2(delta.x,delta.z)*Rad2Deg);
            float pitch=-Atan2(delta.y,Sqrt(delta.x*delta.x+delta.z*delta.z))*Rad2Deg-input.pitch;
            float error=Sqrt(yaw*yaw+pitch*pitch);
            if(error>(laserZoom?.38f:.65f)||!FieldSignals.LaserPatchVisible(local,eye,laserFollow,delta)){
                laserFollow=null;laserProbeAt=now+.072f;
                return;
            }
            if(error<.0005f)return;
            float amount=Min(1-Exp(-26*dt),Min(.085f,(laserZoom?2.7f:4.6f)*dt)/error);
            laserYaw=input.yaw=Repeat(input.yaw+yaw*amount,360);
            laserPitch=input.pitch=Clamp(input.pitch+pitch*amount,-84,84);
        }
    }
}
