using UnityEngine;
using AH16N.Airborne;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldMedical {
        internal const float BasketReach=1.8f;
        internal static bool Reachable(Person p,V basket){
            var d=p.point-basket;
            return d.sqrMagnitude<=BasketReach*BasketReach&&Abs(d.y)<=.55f&&Footing.Room(basket,.23f)&&
                   TerrainFit.Walkable(p.point,basket,.227f,1.10f);
        }
        // Called only by the host and only at the winch's regular search.
        // Native downed pilots have first claim on the single basket.
        internal static Case FindLitter(Aircraft a,RescueWinch winch,V basket){
            if(!AirNetwork.Authority||!a||!a.IsServer||!winch)return null;
            Case pick=null;float best=BasketReach*BasketReach;
            foreach(var c in cases){
                var p=c.patient;
                if(c.basket||c.helper!=null||!OnGround(p)||p.team.faction!=a.NetworkHQ||p.injury!=c)continue;
                var delta=p.point-basket;
                if(delta.sqrMagnitude>best||!Reachable(p,basket))continue;
                best=delta.sqrMagnitude;pick=c;
            }
            if(pick==null)return null;
            pick.basket=winch;
            pick.patient.medical|=Triage.Sling;
            return pick;
        }
        internal static void Lift(Case c,Aircraft a){
            c.Board(a,a.GlobalPosition());
            c.patient.medical|=Triage.Stable;
            Call(c.patient,Notice.Winch,Time.time);
        }
    }
    internal sealed partial class Person {
        internal void RideBasket(V center,Q rotation,float now,float seat){
            boots=center.ToGlobalPosition();facing=rotation;pace=0;
            var pose=new Posture {
                time=now+seed,pitch=24+11*(1-seat),lean=9,twist=-5,nod=19+Sin(now*2.6f+seed),look=13,
                footL=new V(-.112f,.002f,.609f),footR=new V(.133f,-.009f,.633f),
                rotL=Q.Euler(-41,-3,0),rotR=Q.Euler(-36,6,0),
                leftGoal=new V(-.29f,.118f,.221f),rightGoal=new V(.208f,.152f,.229f),
                leftFacing=Q.Euler(12,53,98),rightFacing=Q.Euler(28,-61,-76),
                release=1,brace=1,secure=1,trail=1
            };
            rig.FieldPose(ref pose,center,rotation,true,Flight.action.fieldSolves,true);
            SyncBody(center+rotation*V.up*.29f);
        }
        internal void LeaveBasket(V floor,V heading){
            boots=meeting=floor.ToGlobalPosition();pace=0;
            time=0;advancing=false;facing=Q.LookRotation(Flat(heading).normalized);
            Feet(boots.AsVector3(),facing,.107f,-.103f);
            SyncBody(floor+V.up*.645f);
            BeginCollapse(Time.time);
        }
    }
}
namespace AH16N {
    internal sealed partial class RescueWinch {
        Person nearPatient;
        bool patientPath;
        void FindMedicalMarker(V origin){
            nearPatient=null;patientPath=false;
            var flight=Flight.action;
            if(!flight||!air||!air.NetworkHQ)return;
            float best=BearingRange*BearingRange;
            // The observer already stores the latest friendly roster. Do
            // not query the game scene or expose unobserved enemy units.
            foreach(var p in flight.people){
                if(!FieldMedical.Wounded(p)||p.state!=State.Field||p.team?.faction!=air.NetworkHQ||
                   p.van!=null||p.on||p.ride||p.injury?.helper!=null||(p.medical&Triage.Sling)!=0)continue;
                var d=Person.Flat(p.point-origin);
                if(d.sqrMagnitude>best)continue;
                nearPatient=p;best=d.sqrMagnitude;
            }
        }
        FieldMedical.Case litter;
        GlobalPosition loadPoint,unloadPoint;
        Q loadFace;
        BoxCollider suspended;
        bool remoteLitter,handOff;
        float nextHandOff;
        const float StrapTime=2.32f;
        bool MedicalLoad=>litter!=null||remoteLitter;
        internal Transform MedicalFrame=>air?air.transform:null;
        internal uint MedicalId=>air?air.NetId:0;
        void BoardPatient(){
            if(rider!=null||litter!=null||cable.Wet||!cable.Down)return;
            litter=FieldMedical.FindLitter(air,this,cable.Base);
            if(litter==null)return;
            var p=litter.patient;
            loadPoint=p.boots;loadFace=p.facing;
            // Never leave a second collision shape hanging in the rotorcraft.
            // Restore only a collider we actually disabled.
            suspended=p.body.GetComponent<BoxCollider>();
            if(suspended&&suspended.enabled)suspended.enabled=false;else suspended=null;
            handOff=false;nextHandOff=0;
            Enter(Phase.Board);Notify("Securing casualty   /   Hold position");
        }
        bool GroundStop=>air&&air.rb&&air.IsLanded()&&air.radarAlt<1.25f&&
            air.rb.linearVelocity.sqrMagnitude<.16f&&air.transform.up.y>.977f;
        bool FindGround(out V ground){
            ground=default;
            if(!Flight.action||!air||!cableValid)return false;
            var start=cable.Base;var right=Person.Flat(air.transform.right).normalized;
            for(int i=0;i<3;i++){
                V attempt=start+right*(1.23f+.26f*i)+air.transform.forward*(i==0?0:i==1?.73f:-.73f);
                if(Footing.Ground(attempt,1.84f,out ground)&&Footing.Room(ground)&&
                   !Physics.Linecast(start+V.up*.28f,ground+V.up*.39f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)&&
                   TerrainFit.Free(ground,litter.patient,null,.97f))return true;
            }
            return false;
        }
        bool cableValid=>cable!=null&&box;
        void UpdatePatient(){
            var c=litter;var p=c.patient;
            if(c.basket!=this||!Flight.action||p.injury!=c||p.state!=State.Field||
               !p.body||p.body.disabled||p.health<=0||!p.rig.Exists||p.team?.faction!=air.NetworkHQ){
                ReleasePatient();Enter(Phase.Recall);return;
            }
            if(state==Phase.Board){
                if(timer<1.44f&&(slow>.19f||cable.Wet||cable.Gap>.46f||
                    (cable.Base-loadPoint.ToLocalPosition()).sqrMagnitude>2.29f*2.29f)){
                    ReleasePatient();nextSearch=Time.time+1;Enter(Phase.Lowering);return;
                }
                if(timer>=StrapTime){
                    FieldMedical.Lift(c,air);
                    Enter(Phase.Raise);Notify("Casualty secured   /   Winching in");
                }
                return;
            }
            if(state==Phase.Raise){
                if(cable.Paid<=RescueCable.Dock+.006f)Enter(Phase.Transfer);
                return;
            }
            // One physical litter, no imaginary passenger seat. The secured
            // patient and their mass stay with it all the way to the base.
            if(!GroundStop){handOff=false;return;}
            if(handOff){
                if((unloadPoint.ToLocalPosition()-cable.Base).sqrMagnitude>3.3f*3.3f){handOff=false;return;}
                if(timer>=StrapTime){
                    ReleasePatient(true);cable.Park();Enter(Phase.Docked);
                    Notify("Casualty ashore");
                }
                return;
            }
            if(Time.time<nextHandOff)return;
            nextHandOff=Time.time+.76f;
            if(!FieldMedical.AtHospital(air.NetworkHQ,cable.Base)||!FindGround(out var point))return;
            unloadPoint=point.ToGlobalPosition();handOff=true;timer=0;
        }
        internal void PlacePatient(Person p,float now){
            if(litter?.patient!=p||!cableValid||!air)return;
            float seat=state==Phase.Board?SmoothStep(0,1,timer/StrapTime):
                handOff?1-SmoothStep(0,1,timer/StrapTime):1;
            V point=box.TransformPoint(new V(0,.188f,-.196f));Q rotation=box.rotation;
            if(seat<1){
                V floor=(handOff?unloadPoint:loadPoint).ToLocalPosition();
                point=V.Lerp(floor+V.up*.208f,point,seat)+V.up*(.32f*Sin(PI*seat));
                rotation=Q.Slerp(handOff?air.transform.rotation:loadFace,rotation,seat);
            }
            p.RideBasket(point,rotation,now,seat);
        }
        internal void DetachCasualty(FieldMedical.Case c){
            if(litter!=c)return;
            ReleasePatient(false,true);
            Enter(Phase.Recall);
        }
        void ReleasePatient(bool delivered=false,bool cleanup=false){
            if(litter==null)return;
            var c=litter;var p=c.patient;
            if(suspended)suspended.enabled=true;
            suspended=null;weight=0;handOff=false;
            c.basket=null;p.medical&=unchecked((byte)~Triage.Sling);
            if(!delivered)c.CancelTransit();
            if(!cleanup&&Flight.action&&p.injury==c&&p.state==State.Field&&p.body&&!p.body.disabled&&p.rig.Exists){
                if(state==Phase.Board&&timer<1.44f)p.LeaveBasket(loadPoint.ToLocalPosition(),loadFace*V.forward);
                else if(delivered)p.LeaveBasket(unloadPoint.ToLocalPosition(),air.transform.forward);
                else if(air&&air.radarAlt<1.38f&&FindGround(out var floor))p.LeaveBasket(floor,air.transform.forward);
                else p.health=0;
            }
            litter=null;
        }
    }
}
