using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // Only the local pilot can issue this order. No search on touchdown
        // or update. The button and trigger share the actual boarding checks.
        internal static Aircraft MyLift(FactionHQ faction){
            if(!Ready||!faction||!GameManager.GetLocalAircraft(out var a)||!a||a.Player==null||
               a.NetworkHQ!=faction||!a.IsServer&&!AirNetwork.Client||!a.LocalSim||a.disabled||!a.rb)return null;
            var cabin=Cabin.Find(a);
            if(cabin==Cabin.Ibis||cabin==Cabin.Tarantula)return a;
            return LittleOwl.IsBird(a)&&a.TryGetComponent<Transport>(out var owl)&&owl.squad?a:null;
        }

        static float CallRange(Team team,Aircraft a,bool nearby){
            if(team==null||team.faction!=a.NetworkHQ||team.truck!=null||team.inbound!=null||
               team.recall||team.rendezvous||team.order==Instruction.Recall||team.order==Instruction.Ride)
                return float.PositiveInfinity;
            float best=float.PositiveInfinity;
            var at=a.transform.position;
            foreach(var p in team.members){
                if(p==null||p.state==State.Gone)continue;
                if(p.on||p.ride||p.van!=null||!p.body||p.body.disabled||p.collect!=null||p.state!=State.Field)
                    return float.PositiveInfinity;
                var delta=p.point-at;
                float sq=delta.sqrMagnitude;
                if(nearby&&(sq>125*125||Abs(delta.y)>10))return float.PositiveInfinity;
                best=Min(best,sq);
            }
            return best;
        }
        internal static bool CallRiders(Aircraft a,HashSet<Team> selected,out string note){
            note="Select your troop helicopter";
            if(!a||a!=MyLift(a.NetworkHQ))return false;
            if(AirNetwork.Client)return AirNetwork.AskBoard(a,selected,out note);
            return BoardPilot(a,selected,out note);
        }
        internal static bool BoardPilot(Aircraft a,HashSet<Team> selected,out string note){
            note="Select your troop helicopter";
            if(!AirNetwork.Authority||!a||!a.IsServer||a.disabled||!a.rb||a.Player==null)return false;
            bool auto=selected==null;
            if(!auto&&selected.Count==0){note="Select a team first";return false;}
            int free=OpenAirSeats(a,out bool parked);
            if(!parked){note="Land level and come to a stop";return false;}
            var d=LiftDeck(a);
            if(free<=0){
                note=d&&d.Receiving?"Already boarding":d&&AirRoom(a,d)<1?"No free seats":"Check cabin and cargo";
                return false;
            }
            var f=Flight.action;
            note=auto?"No free teams within 100 m":"Check selected teams and range";
            if(!f)return false;
            // Snapshot before booking. A split can append a remnant to groups.
            // The same team cannot consume a second ticket during this command.
            var near=new List<(Team group,float sq)>(8);
            foreach(var g in f.groups){
                if(!auto&&!selected.Contains(g))continue;
                float sq=CallRange(g,a,auto);
                if(sq<float.PositiveInfinity&&(!auto||sq<=100*100)){
                    if(FieldMedical.ForPickup(g)){
                        if(auto)sq-=11000;
                        foreach(var p in g.members)
                            if(FieldMedical.Wounded(p)&&!FieldMedical.Ready(p))note="Stabilize wounded before boarding";
                    }
                    near.Add((g,sq));
                }
            }
            near.Sort((x,y)=>x.sq!=y.sq?x.sq.CompareTo(y.sq):x.group.id.CompareTo(y.group.id));
            int booked=0,teams=0;
            // Prefer intact teams. Only use the last seats for a partial team
            // after every smaller party has had a chance. Booking keeps crews together.
            for(int pass=0;pass<2&&free>0;pass++){
                foreach(var row in near){
                    var g=row.group;
                    if(g.recall||(g.LiveSeats()>free)!=(pass==1))continue;
                    if(!MayBoard(g,a,out var bay,out var rack))continue;
                    int before=rack?rack.reserved:0;
                    if(!LoadChosen(g,a,bay,rack,false))continue;
                    d=rack?rack:LiftDeck(a);
                    int n=d?d.reserved-before:0;
                    if(n<=0)continue;
                    if(d.owl)d.owl.ExplicitPickup();
                    booked+=n;teams++;
                    free=AirRoom(a,d);
                    if(free<=0)break;
                }
            }
            if(booked==0)return false;
            note="Boarding "+booked+" · "+teams+(teams==1?" team":" teams");
            if(!auto&&teams<selected.Count)note+=" · "+(selected.Count-teams)+" skipped";
            return true;
        }

        // Fire is polled while held. Once a pickup has started this same press
        // cannot become a dismount when the first rider reaches their seat.
        static int pilotStationId,pressFrame=-100;
        static double pressTime;
        static bool boardingPress;
        static bool PickupPress(Aircraft a,WeaponStation station,Deck d){
            if(station==null||station.Weapons.Count==0)return false;
            var weapon=station.Weapons[0];
            if(!(weapon is MountedTroops)&&!(weapon is UnitCargo))return false;
            if(!Ready||!a||a.Player==null||!GameManager.IsLocalAircraft(a)||a.disabled||!weapon)return false;
            if(weapon is MountedTroops){
                if(!LittleOwl.IsBird(a)||!a.TryGetComponent<Transport>(out var t)||!t.squad||t.team!=weapon)return false;
                d=t.squad;
            }else{
                var c=Cabin.Find(a);
                if(c!=Cabin.Ibis&&c!=Cabin.Tarantula)return false;
                if(!d&&BayOf(a)!=weapon)return false;
            }
            int id=weapon.GetInstanceID(),frame=Time.frameCount;
            double now=Time.unscaledTimeAsDouble;
            bool first=id!=pilotStationId||(frame-pressFrame>2&&now-pressTime>=.05);
            pilotStationId=id;pressFrame=frame;pressTime=now;
            if(!first)return boardingPress;
            boardingPress=false;
            if(d){
                if(d.aboard!=0||!d.live||d.disposed||d.queued>0||d.inTransit>0||
                   !d.owl&&(d.order!=Instruction.Dispatch||d.returning||!d.bay||
                   physical(d.bay).Count!=1||Occupied(d.bay)))return false;
            }else{
                var bay=(UnitCargo)weapon;
                if(bay.currentMass>.01f||physical(bay).Count!=0||bay.GetCargoDefinitions().Count!=0||Occupied(bay))return false;
            }
            if(station.SafetyIsOn(a))return false;
            boardingPress=true;
            CallRiders(a,null,out var note);
            AircraftActionsReport.i?.ReportText(note,2.4f);
            return true;
        }
    }
}
namespace AH16N {
    internal sealed partial class Transport {
        // Do not silently add an unselected original team to a manual pickup.
        internal void ExplicitPickup(){canCollect=false;}
    }
}
