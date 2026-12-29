using UnityEngine;
using static UnityEngine.Mathf;
using Net=AH16N.Airborne.AirNetwork;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    internal sealed partial class RescueWinch {
        internal PilotDismounted visiblePilot;
        uint remoteStamp;
        float received,span;
        Vector3 startBox,endBox;
        Q startAtt,endAtt;
        internal bool FromPilot(int index,out string message){
            message="Check rescue station";
            if(!Live||!Net.RemotePilot(air)||index<0||index>=air.weaponStations.Count)return false;
            var station=air.weaponStations[index];
            if(station==null||!station.WeaponInfo||station.WeaponInfo.name!="AH16N_HoistInfo"||
               station.SafetyIsOn(air)||Time.time-lastFire<.28f)return false;
            var previous=state;
            HandleFire();message=state==previous?"Hold position":state==Phase.Lowering?"Basket lowering":"Basket returning";
            return state!=previous;
        }
        bool GuideCandidate(PilotDismounted pilot){
            if(!Net.Client)return RescuePilot.Eligible(air,pilot,out _);
            return pilot&&pilot.rb&&!pilot.disabled&&pilot.NetworkHQ==air.NetworkHQ&&pilot!=visiblePilot&&
                pilot.NetworkunitState!=Unit.UnitState.Returned&&pilot.animationState!=PilotDismounted.PilotState.dead&&
                (pilot.animationState==PilotDismounted.PilotState.landing||pilot.NetworkisKinematic);
        }
        internal void SendWinch(Net.Packet p){
            p.B((int)state);p.H(Saved);
            if(state==Phase.Docked)return;
            p.B((cable.Down?1:0)|(cable.Wet?2:0)|(slow>.1f?4:0)|(cable.Gap>.18f?8:0)|(litter!=null?16:0));
            p.Short(air.transform.InverseTransformPoint(box.position),800);p.Turn(Q.Inverse(air.transform.rotation)*box.rotation);
            p.H(RoundToInt(cable.Paid*1000));p.Short(cable.Velocity,125);p.Unit(cable.Draft);
            p.Short(cable.loadVector,4);p.H(RoundToInt(cable.loadBalance*100));
        }
        internal void CopyWinch(uint stamp,ref Net.Input p){
            Phase next=(Phase)p.B();int count=p.H();
            if(!p.ok||next>Phase.Recall){p.ok=false;return;}
            float now=Time.unscaledTime;
            if(next!=Phase.Docked){
                int bits=p.B();V local=p.Short(800);Q angle=p.Turn();
                float length=p.H()*.001f;V velocity=p.Short(125);float draft=p.Unit();
                V load=p.Short(4);float balance=(short)p.H()*.01f;
                if(!p.ok||length>24.01f||local.sqrMagnitude>32*32||bits>31){p.ok=false;return;}
                remoteLitter=(bits&16)!=0;
                bool cut=remoteStamp==0||state==Phase.Docked||now-received>.35f;
                startBox=cut?local:endBox;startAtt=cut?angle:endAtt;endBox=local;endAtt=angle;
                span=Clamp(now-received,.02f,.14f);
                cable.UpdateReplica(bits,length,velocity,draft,load,balance);
                slow=(bits&4)!=0?.2f:0;
            }else if(state!=Phase.Docked){cable.Park();Enter(Phase.Docked);}
            if(count>Saved){hold=Time.time+3;Notify("Pilot rescued");}
            else if(state!=next){
                if(next==Phase.Raise)Notify(remoteLitter?"Casualty secured   /   Winching in":"Pilot secured   /   Winching in");
                if(next==Phase.Docked&&state==Phase.Transfer&&remoteLitter)Notify("Casualty ashore");
                if(next==Phase.Docked&&state==Phase.Recall)Notify("Basket stowed");
            }
            if(next==Phase.Docked)remoteLitter=false;
            state=next;Saved=count;received=now;remoteStamp=stamp;
        }
        internal void ClearReplica(){
            remoteStamp=0;visiblePilot=null;remoteLitter=false;
            if(Equipped&&state!=Phase.Docked&&!air.IsServer){cable.Park();Enter(Phase.Docked);}
        }
        void RemoteForce(){
            if(state==Phase.Docked){
                if(air.LocalSim&&!air.rb.isKinematic)cable.StepDocked(Time.fixedDeltaTime);
                else cable.StopDocked();
            }else if(air.LocalSim&&!air.rb.isKinematic&&!air.disabled&&Time.unscaledTime-received<.2f)cable.ApplyReplicaLoad();
        }
        void ShowHoist(){
            if(state!=Phase.Docked&&(air.disabled||Time.unscaledTime-received>.55f))ClearReplica();
            if(state==Phase.Docked){cable.DrawDocked();return;}
            var t=Clamp01((Time.unscaledTime-received)/span);
            cable.DrawReplica(air.transform.TransformPoint(V.Lerp(startBox,endBox,t)),air.transform.rotation*Q.Slerp(startAtt,endAtt,t));
            if(wake==null&&cable.Draft>0)wake=new RescueWake();
            wake?.Update(box,cable.Draft,null,null,null,0);
        }
    }
    internal sealed partial class RescueCable {
        internal V loadVector;
        internal float loadBalance;
        internal void UpdateReplica(int flags,float len,V speed,float draft,V force,float balance){
            Down=(flags&1)!=0;Wet=(flags&2)!=0;Gap=(flags&8)!=0?1:0;
            Paid=Clamp(len,Dock,Limit);Draft=draft;velocity=speed;
            loadVector=V.ClampMagnitude(force,6000);loadBalance=Clamp(balance,-145,Tare);
            Tension=loadVector.magnitude;
        }
        internal void ApplyReplicaLoad(){
            var rb=aircraft.rb;
            rb.AddForceAtPosition(loadVector,V.Lerp(rb.worldCenterOfMass,head.position,.38f),ForceMode.Force);
            rb.AddForce(-Physics.gravity*loadBalance,ForceMode.Force);
        }
        internal void DrawReplica(V basePoint,Q turn){
            box.SetPositionAndRotation(basePoint,turn);
            rotation=turn;cg=(basePoint+turn*V.up*centre).ToGlobalPosition();
            wire.enabled=Paid>Dock+.001f;
            if(!wire.enabled)return;
            V span=head.InverseTransformPoint(basePoint+turn*V.up*Hook);
            V curve=Q.Inverse(head.rotation)*V.down*Min(.48f,Max(0,Paid-span.magnitude)*.46f);
            for(int i=0;i<wirePoints.Length;i++){
                float t=(float)i/(wirePoints.Length-1);
                wirePoints[i]=span*t+curve*(4*t*(1-t));
            }
            wire.SetPositions(wirePoints);
        }
    }
}
