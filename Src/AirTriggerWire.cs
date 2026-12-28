using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal static bool RemotePilot(Aircraft a)=>Host&&a&&a.IsServer&&a.Player!=null&&!GameManager.IsLocalAircraft(a);
        internal static void Press(Aircraft a,WeaponStation station,bool select,bool all){
            if(!CanSend||!a||station==null||!a.weaponManager||!GameManager.IsLocalAircraft(a))return;
            var list=a.weaponManager.GetTargetList();
            var p=Request(select?Command.Select:Command.Fire);
            p.Id(a);p.B(station.Number);p.B(all?1:0);
            p.Id(list!=null&&list.Count!=0?list[0]:null);
            Submit(p);
        }
        static partial void FireOrder(Peer g,Aircraft a,Command kind,ref Input p,ref bool ok,ref string note){
            int index=p.B(),all=p.B();uint mark=p.U();
            if(!p.Done||index>=a.weaponStations.Count||all>1||all!=0&&kind!=Command.Fire||!a.weaponManager)return;
            var station=a.weaponStations[index];
            var d=AirCargo.LiftDeck(a);
            note="Check the troop station";
            if(!d||d.plane!=a||!d.live||d.disposed||station==null||station.Number!=index||
                d.station==null||!d.floor||d.floor.IsDetached()||d.floor.hitPoints<=0)return;
            bool owl=d.owl;
            if(owl?!d.owl.team||!station.Weapons.Contains(d.owl.team):
                !station.Cargo||!d.bay||!station.Weapons.Contains(d.bay))return;
            if(kind==Command.Fire&&station.SafetyIsOn(a)){note="Station safety on";return;}
            if(all==1){
                if(owl||!d.ActivePress)return;
                ok=d.SendAll();note=ok?d.status:"No pending teams";
                return;
            }
            var u=Entity<Unit>(mark);
            if(u&&(u.disabled||u.NetworkHQ==g.side||g.side.GetTrackingData(u.persistentID)==null))u=null;
            var goal=Goal.Mark(a,u);
            if(owl){
                if(kind!=Command.Fire)return;
                ok=d.owl.HostRelease(goal,out note);
                return;
            }
            if(kind==Command.Select)d.ChooseOrder(goal);
            else d.StartPress(goal);
            ok=true;note=d.status;
        }
    }
    internal sealed partial class Deck {
        // Polls from the local weapon manager become a single reliable edge
        // and one optional long press. No per-frame input messages.
        bool longPress;
        internal void PilotTrigger(WeaponStation current){
            int frame=Time.frameCount;
            bool start=!held||Released(frame);
            lastFrame=frame;lastPoll=Time.unscaledTimeAsDouble;
            if(start){
                pressed=Time.time;held=true;longPress=false;
                AirNetwork.Press(plane,current,false,false);
            }else if(!longPress&&!owl&&Time.time-pressed>.56f&&order==Instruction.Dispatch&&queued>0&&!stopped){
                longPress=true;AirNetwork.Press(plane,current,false,true);
            }
        }
        internal bool ActivePress=>Time.time-pressed>=.32f&&Time.time-pressed<4f;
        internal void StartPress(Goal mark){
            pressed=Time.time;allRequested=false;
            PilotCommand(mark);
        }
    }
}

namespace AH16N {
    internal sealed partial class Transport {
        Airborne.Goal? reportedGoal;
        internal bool HostRelease(Airborne.Goal goal,out string note){
            if(PickingUp||Time.time<lockout&&Status=="ABOARD"){
                note="Boarding · wait for dismount ready";return false;
            }
            if(active||stowing||!Active||team.ammo<=0||Time.time<lockout){note=Status;return false;}
            reportedGoal=goal;Request();
            note=Status;
            if(active||stowing)return true;
            reportedGoal=null;return false;
        }
        void RemoteOwl(){
            UpdateBench();SetContacts(true);
            if(!squad||!squad.mirrored){
                for(int k=0;k<8;k++){
                    var person=riders[k];
                    if(person==null||!person.Exists)continue;
                    person.Sit(k,transform,Time.time);person.Render();
                }
            }
            if(GameManager.IsLocalAircraft(air))DrawCue();
        }
        internal bool RemoteAirframe=>Airborne.AirNetwork.RemotePilot(air);
        // Only the owning client simulates the skids. Verify both physical
        // supports on the host too. No client-provided landing flag is used.
        float nextGuestSupport;
        bool onGuestGround;
        internal bool RestingOnGround(){
            if(!RemoteAirframe||!air.IsLanded()||air.radarAlt>1.25f)return false;
            if(Time.time<nextGuestSupport)return onGuestGround;
            nextGuestSupport=Time.time+.1f;
            return onGuestGround=SupportedGuest(air);
        }
        internal static bool SupportedGuest(Aircraft air){
            if(!air.rb||!air.IsLanded()||air.transform.up.y<.98f||air.radarAlt>1.25f)return false;
            var basis=air.transform;
            for(int i=0;i<4;i++){
                var at=basis.TransformPoint(new V((i&1)==0?-.86f:.86f,0,i<2?.79f:-.8f));
                if(!Support(at,1.66f,out var q,out _)||q.y<=WaterManager.GetPositionOnWater(q).y+.03f||
                    Mathf.Abs(basis.InverseTransformPoint(q).y+1f)>.44f)return false;
            }
            return true;
        }
    }
}
