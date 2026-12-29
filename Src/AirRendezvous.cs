using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Team {
        // A later player order clears the link in BeginOrder. A second helicopter
        // cannot silently poach this team while the first one is inbound.
        internal SortiePilot rendezvous;
    }

    internal sealed partial class SortiePilot {
        readonly struct Call {
            internal readonly Team team;
            readonly Goal prior;
            readonly Instruction order;
            readonly FootDetail script;
            readonly bool guard;
            internal readonly bool concealed;
            internal Call(Team g){
                team=g;prior=g.goal;order=g.order;script=g.script;guard=g.guardPost;
                // Every stationary mission spawn starts on guard. A parked
                // fireteam in the open is not necessarily concealing itself.
                concealed=guard&&script!=null&&script.conditional;
                if(!concealed)foreach(var p in g.members){
                    if(p==null||p.state!=State.Field)continue;
                    if(p.Sheltered||p.DirectLow>.64f){concealed=true;break;}
                }
            }
            internal void Restore(){
                team.rendezvous=null;
                if(!Flight.action||!AirCargo.Ready||team.LiveSeats()==0||team.truck!=null||team.recall||team.inbound!=null)return;
                team.BeginOrder(order,null,prior);
                team.script=script;team.guardPost=guard;
            }
        }
        List<Call> calls;
        int pickupPad;
        // One pass per order. Reuse the map flight's distance and seat checks.
        // Do not create seats, reserve anyone aboard, or open the ramp in flight.
        void CallTeams(HashSet<Team> selected){
            var f=Flight.action;
            if(!f||!collectingFlight||!automatic&&(selected==null||selected.Count==0))return;
            int room=AirCargo.AirRoom(air,seats);
            if(room<=0)return;
            pickupPad=survey.tested;
            var near=new List<(Team group,float sq)>(8);
            foreach(var g in f.groups){
                if(g.rendezvous||!automatic&&!selected.Contains(g))continue;
                float sq=PickupDistance(g);
                if(!(sq<=100*100))continue;
                if(FieldMedical.ForPickup(g)){
                    if(automatic)WatchAid(g,sq);
                    continue;
                }
                near.Add((g,sq));
            }
            near.Sort((x,y)=>x.sq.CompareTo(y.sq));
            int tries=0;
            foreach(var item in near){
                if(room<=0||tries>=24)break;
                var g=item.group;
                int n=g.LiveSeats();
                if(n==0||n>room)continue;
                tries++;
                if(!WaitingPoint(g,out var point))continue;
                var entry=new Call(g);
                if(!g.Send(Instruction.Advance,null,new Goal{task=Directive.Move,fixedPoint=true,marker=point}))continue;
                // Actual orders, including a new movement or hold, override this call.
                g.rendezvous=this;
                if(calls==null)calls=new List<Call>(6);
                calls.Add(entry);
                room-=n;
            }
        }
        bool WaitingPoint(Team g,out GlobalPosition point){
            point=default;
            V midpoint=survey.site.ToLocalPosition();
            V side=V.zero;
            foreach(var p in g.members)if(p!=null&&p.state!=State.Gone)side+=Person.Flat(p.point-midpoint);
            if(side.sqrMagnitude<.25f)side=V.right;
            side.Normalize();
            var cabin=Cabin.Find(air);
            float distance=cabin==Cabin.Tarantula?24:cabin==Cabin.Ibis?19:14;
            // The near edge of the circle avoids sending walkers across the pad.
            // Check a small fan on that side only. Wait for normal ground pickup
            // when no safe place exists, including narrow or multi-level roofs.
            for(int i=0;i<5;i++){
                float turn=i==0?0:((i+1)/2)*(i%2==0?-1:1)*.56f;
                V bearing=side*Cos(turn)+new V(-side.z,0,side.x)*Sin(turn);
                // The pilot checks an axis-aligned box. Clear its corners too.
                V target=midpoint+bearing*(distance/Max(Abs(bearing.x),Abs(bearing.z)));
                if(!Footing.Ground(target,survey.elevated?.72f:4.2f,out var ground)||
                   !TerrainFit.Place(ground,.52f,1.83f))continue;
                point=ground.ToGlobalPosition();
                bool free=true;
                if(calls!=null)foreach(var other in calls){
                    if(other.team!=g&&other.team.rendezvous==this&&Person.Flat(other.team.goal.marker-point).sqrMagnitude<7*7){free=false;break;}
                }
                if(free)return true;
            }
            return false;
        }
        void ShiftCalls(){
            pickupPad=survey.tested;
            foreach(var call in calls){
                var g=call.team;
                if(g.rendezvous!=this)continue;
                if(WaitingPoint(g,out var point)){
                    g.BeginOrder(Instruction.Advance,null,new Goal{task=Directive.Move,fixedPoint=true,marker=point});
                    g.rendezvous=this;
                }else call.Restore();
            }
        }
        void EndCalls(){
            guidance?.Stop();
            guidance=null;
            aidSignals=null;
            if(calls==null)return;
            foreach(var call in calls)if(call.team.rendezvous==this)call.Restore();
            calls=null;
        }
        bool CalledElsewhere(Team g){
            if(g.rendezvous)return g.rendezvous!=this;
            if(calls!=null)foreach(var call in calls)if(call.team==g)return true;
            return false;
        }
    }
}
