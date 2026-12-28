using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal const int MaxTargets=32;
        internal sealed partial class Peer {
            internal readonly List<Unit> targets=new List<Unit>(MaxTargets);
        }
        // 4 epoch + 5 command + 32*4 contacts + 2 counts + 192*4 senders
        // = 907 bytes at maximum selection. No coordinates from the guest.
        internal static bool IssueGroup(List<Unit> targets,HashSet<Team> teams,List<GroundVehicle> cars,bool fire){
            if(!CanSend||targets.Count<1||targets.Count>MaxTargets||
                teams.Count+cars.Count<1||teams.Count+cars.Count>MaxOrder)return false;
            var p=Request(Command.Group);p.B(fire?1:0);p.B(targets.Count);
            foreach(var u in targets)p.Id(u);
            WriteList(p,teams,cars);Submit(p);return true;
        }
        static bool GroupRequest(Peer g,Player player,ref Input p,out string note){
            note="Select available friendly units";
            if(!player||!g.side||player.HQ!=g.side)return false;
            int mode=p.B(),count=p.B();
            if(!p.ok||mode>1||count<1||count>MaxTargets||p.Left<count*4+2)return false;
            g.targets.Clear();
            for(int i=0;i<count;i++){
                var u=Entity<Unit>(p.U());
                if(u&&!g.targets.Contains(u))g.targets.Add(u);
            }
            if(!ReadList(g,ref p)||g.chosen.Count+g.orderCars.Count==0)return false;
            if(!Flight.action)Flight.NewMap();
            return Flight.action&&Flight.action.GroupOrder(g.targets,g.chosen,g.orderCars,g.side,mode==1,player,out note);
        }
    }

    internal sealed partial class Flight {
        readonly HashSet<Truck> groupRides=new HashSet<Truck>();
        readonly List<Unit> marks=new List<Unit>(AirNetwork.MaxTargets);
        readonly V[] groundMarks=new V[AirNetwork.MaxTargets];

        // Called only when a marked contact is lost. Never change the
        // destination or run a new path search to switch fire.
        internal static Unit NextMark(Unit[] volley,int start,FactionHQ side){
            if(volley==null)return null;
            for(int n=1;n<=volley.Length;n++){
                var u=volley[(start+n)%volley.Length];
                if(u&&u.isActiveAndEnabled&&!u.disabled&&u.NetworkHQ&&u.NetworkHQ!=side&&
                   u.NetworkHQ.faction&&!FactionHelper.EmptyOrNoFactionOrNeutral(u.NetworkHQ.faction.factionName)&&
                   side.GetTrackingData(u.persistentID)!=null)return u;
            }
            return null;
        }

        internal bool GroupOrder(List<Unit> targets,HashSet<Team> teams,List<GroundVehicle> cars,
                                 FactionHQ side,bool fire,Player requester,out string note){
            note="Contact unavailable";
            if(!side||targets.Count>AirNetwork.MaxTargets||AirNetwork.Client)return false;
            // Only the host's own plot is authoritative. A target lost while
            // the order was in transit does not invalidate the others.
            marks.Clear();
            int grounded=0;
            V sum=default;
            foreach(var u in targets){
                if(!u||!u.isActiveAndEnabled||u.disabled||!u.NetworkHQ||u.NetworkHQ==side||
                   !u.NetworkHQ.faction||FactionHelper.EmptyOrNoFactionOrNeutral(u.NetworkHQ.faction.factionName)||
                   marks.Contains(u))continue;
                var track=side.GetTrackingData(u.persistentID);
                if(track==null||!(u is GroundVehicle||u is Aircraft||u is Ship&&Sentry.CanEngage(u)||
                   u is Building structure&&Candidate.Weapon(structure)!=null))continue;
                marks.Add(u);
                if(!fire&&!Goal.FireFromHere(side,u)){
                    var at=track.GetPosition().ToLocalPosition();
                    groundMarks[grounded++]=at;sum+=at;
                }
            }
            if(marks.Count==0)return false;
            bool park=grounded==0;
            var plan=new Goal{task=Directive.Attack,shared=true,priority=park,directFire=fire,fixedPoint=!park};
            if(!park){
                // Anchor on the actual plotted ground contact nearest the
                // centroid, avoiding a midpoint over water or empty terrain.
                V mean=sum*(1f/grounded);
                int nearest=0;float best=float.MaxValue;
                for(int i=0;i<grounded;i++){
                    var d=groundMarks[i]-mean;d.y=0;
                    if(d.sqrMagnitude<best){best=d.sqrMagnitude;nearest=i;}
                }
                plan.marker=groundMarks[nearest].ToGlobalPosition();
                foreach(var t in teams)if(t.truck!=null)foreach(var other in t.truck.row){
                    if(other==null||other==t||!ConsolePage.Alive(other)||teams.Contains(other))continue;
                    note="Select all riders to drive";return false;
                }
            }
            // Split fire by team and driver. A loaded truck has a single
            // driver even if several fireteams are riding in it.
            int used=0,accepted=0,drivers=0,total=teams.Count+cars.Count;
            groupRides.Clear();
            if(marks.Count>1){plan.volley=marks.ToArray();plan.spacing=total;}
            foreach(var t in teams){
                if(t==null||t.faction!=side||!ConsolePage.Alive(t)||park&&(t.truck!=null||!t.Released))continue;
                if(t.truck!=null&&!groupRides.Add(t.truck))continue;
                plan.offset=used;plan.target=marks[used%marks.Count];
                if(!t.Task(plan))continue;
                used++;accepted++;
                if(t.truck!=null)foreach(var rider in t.truck.row)
                    if(rider!=null&&rider!=t&&teams.Contains(rider)&&ConsolePage.Alive(rider))accepted++;
            }
            groupRides.Clear();
            BeginGroupDrive();
            foreach(var car in cars){
                plan.offset=used;plan.target=marks[used%marks.Count];
                if(!DirectVehicle(car,side,plan,drivers,requester:requester))continue;
                drivers++;accepted++;
                if(marked.ContainsKey(car))used++;
            }
            int contacts=marks.Count;
            marks.Clear();
            note=accepted>0?(fire?"FIRE":"ATTACK")+"  "+accepted+"/"+total+"  ·  "+contacts+(contacts==1?" contact":" contacts"):
                park?"No firing unit available":"No eligible unit or route";
            return accepted>0;
        }
    }

    internal sealed partial class ConsolePage {
        internal void IssueGroup(List<Unit> targets){
            if(!Visible||!Any||!Flight.action||!GameManager.GetLocalHQ(out var hq)||hq!=side||
               pending!=Directive.Attack&&pending!=Directive.Fire)return;
            bool fire=pending==Directive.Fire;
            string note;bool ok;
            if(AirNetwork.Client){
                ok=AirNetwork.IssueGroup(targets,chosen,vehicles,fire);
                note=ok?"Order sent":"Check selection and connection";
            }else ok=Flight.action.GroupOrder(targets,chosen,vehicles,side,fire,null,out note);
            Cancel();Show(note,!ok);
        }
    }
}
