using NuclearOption.Networking;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    // The wheel sends one request. A moving rally point is maintained on
    // the server, using the soldier's real foot position, never a client pose.
    internal static class FieldOrders {
        internal enum Order:byte { Hold, Follow, Move, Attack, Defend }
        static uint owner;
        static ushort pending;
        static bool waiting,accepted;
        static float until;
        static string message;

        internal static bool Issue(Order order,V localPoint,out string note){
            var p=FieldControl.local;
            var who=FieldControl.Local;
            owner=FieldControl.OrderToken;
            waiting=false;message=null;
            note="Squad unavailable";
            if(order>Order.Defend||!AirNetwork.Playing||!who||owner==0||p?.team==null||
               !p.directControlled||!FieldControl.Eligible(p,who.HQ))return false;
            var global=order>=Order.Move?localPoint.ToGlobalPosition().AsVector3():V.zero;
            if(AirNetwork.Client){
                if(!AirNetwork.CanSend)return false;
                pending=AirNetwork.SendSquad(owner,p.team.id,order,global);
                waiting=true;note="Order sent";
                return true;
            }
            bool ok=AirNetwork.ApplySquad(null,who,owner,p.team.id,order,global,out note);
            Report(note,ok);
            return ok;
        }
        static void Report(string note,bool ok){
            message=note;accepted=ok;until=Time.unscaledTime+2.5f;
        }
        internal static bool Receipt(ushort stamp,bool ok,string note){
            if(!waiting||stamp!=pending)return false;
            waiting=false;
            if(owner==FieldControl.OrderToken)Report(note,ok);
            return true;
        }
        internal static bool Feedback(out string note,out bool ok){
            note=message;ok=accepted;
            return note!=null&&owner==FieldControl.OrderToken&&owner!=0&&Time.unscaledTime<until;
        }
    }

    internal static partial class FieldControl {
        internal static uint OrderToken=>ticket;
        internal static Person OrderLeader(Player who,AirNetwork.Peer peer,uint token,int squad){
            if(!AirNetwork.Authority||!who||!who.HQ||!EligiblePlayer(who)||!Flight.action)return null;
            var d=Find(who);
            if(d==null||d.token!=token||d.peer!=peer||token==0||
               peer!=null&&(!peer.ready||peer.side!=who.HQ||Time.unscaledTime-d.touched>2))return null;
            var p=d.soldier;
            if(!Eligible(p,who.HQ)||!p.directControlled||!p.ReadyToDrive)return null;
            var groups=Flight.action.groups;
            if(squad<0||squad>=groups.Count||p.team!=groups[squad]||p.team.id!=squad||p.team.truck!=null)return null;
            foreach(var member in p.team.members)if(member==p)return p;
            return null;
        }
    }

    internal static partial class AirNetwork {
        internal static ushort SendSquad(uint token,int group,FieldOrders.Order order,V global){
            var p=Request(Command.Squad);
            p.U(token);p.U((uint)group);p.B((int)order);
            if(order>=FieldOrders.Order.Move)p.At(global);
            Submit(p);return ticket;
        }
        static bool SquadRequest(Peer peer,Player who,ref Input p,out string note){
            uint token=p.U();int group=(int)p.U();var order=(FieldOrders.Order)p.B();
            var at=order>=FieldOrders.Order.Move?p.At():V.zero;
            note="Invalid squad order";
            return p.Done&&ApplySquad(peer,who,token,group,order,at,out note);
        }
        internal static bool ApplySquad(Peer peer,Player who,uint token,int group,FieldOrders.Order order,V global,out string note){
            note="Squad unavailable";
            var leader=FieldControl.OrderLeader(who,peer,token,group);
            if(leader==null||order>FieldOrders.Order.Defend)return false;
            var team=leader.team;
            if(!team.HasSquadMate()&&!(team.Following&&order==FieldOrders.Order.Hold)){
                note="No AI squadmates available";return false;
            }
            var plan=new Goal{footOrder=true};
            if(order>=FieldOrders.Order.Move){
                // The wheel casts 400 m. Allow a few strides between the
                // client's frame and this authoritative position sample.
                if((global-leader.boots.AsVector3()).sqrMagnitude>408f*408f){note="Point beyond 400 m";return false;}
                if(!Ground(global,out plan.marker)){note="Select dry ground";return false;}
                if((plan.marker-leader.boots).sqrMagnitude>408f*408f){note="Point beyond 400 m";return false;}
                plan.fixedPoint=true;
            }
            switch(order){
                case FieldOrders.Order.Hold:plan.task=Directive.Hold;note="Squad holding";break;
                case FieldOrders.Order.Follow:
                    plan.task=Directive.Move;plan.fixedPoint=true;plan.marker=leader.boots;
                    note="Squad following";break;
                case FieldOrders.Order.Move:plan.task=Directive.Move;note="Squad moving";break;
                case FieldOrders.Order.Attack:
                    // Area orders stay valid with no actor or radar track.
                    plan.task=Directive.Attack;plan.areaAttack=true;note="Squad attacking area";break;
                default:plan.task=Directive.Defend;note="Squad defending";break;
            }
            if(!team.Task(plan)){note="Order unavailable";return false;}
            if(order==FieldOrders.Order.Follow)team.StartFollowing(leader);
            return true;
        }
    }

    internal sealed partial class Team {
        Person footLeader;
        V fileHeading;
        GlobalPosition headingSample;
        int footRoster,leftSlot,rightSlot;
        float footStart;
        bool travelled;
        internal bool remoteFollowing;
        internal bool Following=>footLeader!=null||remoteFollowing;
        internal bool HasSquadMate(){
            foreach(var p in members)
                if(FieldEligible(p)&&p.team==this&&!p.directControlled&&!FieldMedical.Wounded(p))return true;
            return false;
        }
        internal void StartFollowing(Person p){
            footLeader=p;deploymentSlot=V.zero;
            fileHeading=Person.Flat(p.pace>.3f?p.travelDir:p.direction).normalized;
            if(fileHeading.sqrMagnitude<.5f)fileHeading=V.forward;
            headingSample=p.boots;footRoster=0;travelled=false;footStart=Time.time;
        }
        internal void StopFollowing(Person p){
            if(footLeader!=p)return;
            footLeader=null;
            if(order==Instruction.Advance&&goal.footOrder&&goal.task==Directive.Move&&truck==null)
                BeginOrder(Instruction.Hold,null,new Goal{footOrder=true});
        }
        // Sample actual displacement instead of the rifle direction. In
        // particular a stationary free look must not move the whole squad.
        void FollowStep(){
            var p=footLeader;
            if(p.team!=this||!p.directControlled||!FieldControl.Eligible(p,faction)||!HasSquadMate()){
                StopFollowing(p);return;
            }
            goal.marker=p.boots;
            var travel=Person.Flat(p.boots-headingSample);
            if(travel.sqrMagnitude<.16f*.16f)return;
            headingSample=p.boots;
            if(!travelled){
                travelled=true;fileHeading=travel.normalized;footRoster=0;
            }else{
                float turn=V.SignedAngle(fileHeading,travel,V.up);
                fileHeading=Quaternion.AngleAxis(Mathf.Clamp(turn,-57,57),V.up)*fileHeading;
            }
        }
        // Pick the outside members once, keeping their side even if the
        // squad threads a doorway or the player turns through a corner.
        void FollowRanks(){
            int mask=0;
            for(int i=0;i<members.Length;i++){
                var p=members[i];
                if(p!=footLeader&&FieldEligible(p)&&!p.directControlled&&!FieldMedical.Wounded(p))mask|=1<<i;
            }
            if(mask==footRoster)return;
            footRoster=mask;leftSlot=rightSlot=-1;
            V across=new V(fileHeading.z,0,-fileHeading.x);
            float low=float.PositiveInfinity,high=float.NegativeInfinity;
            for(int i=0;i<members.Length;i++){
                if((mask&(1<<i))==0)continue;
                float x=V.Dot(members[i].boots-footLeader.boots,across);
                if(x<low){leftSlot=i;low=x;}
                if(x>=high){rightSlot=i;high=x;}
            }
            if(leftSlot==rightSlot){
                if(low>0)leftSlot=-1;else rightSlot=-1;
            }
        }
        void FollowPlace(Person p,int slot,float now,bool catching){
            // Account for the normal braking distance while running. Even
            // at a sprint no destination moves past the player's shoulders.
            var origin=footLeader.point;
            V across=new V(fileHeading.z,0,-fileHeading.x);
            int side=slot==leftSlot?-1:slot==rightSlot?1:0;
            float lead=Mathf.Min(1.7f,footLeader.pace*.39f);
            V post=origin+across*(2.62f*side)-fileHeading*((side==0?5.2f:2.55f)-lead);
            // If the ground narrows, shorten that rank to a separate place
            // in single file. Never send a wing through a wall for its slot.
            if(!Footing.Leg(origin,post,out var dest,.33f)||!Footing.Room(dest,.33f)){
                float gap=side<0?1.3f:side>0?2.6f:3.9f;
                if(!Footing.Leg(origin,origin-fileHeading*gap,out dest)){
                    // Let the personal solver round the corner behind the
                    // player, retaining its route and crowd checks.
                    dest=origin;
                }
            }
            V delta=Person.Flat(dest-p.point);
            float along=V.Dot(delta,fileHeading);
            if(along<0&&(!travelled&&now-footStart<.4f||footLeader.pace>.78f)){
                // Let the leader overtake someone already ahead of their
                // place. Open a lateral lane instead of running back at them.
                dest-=fileHeading*along;
                delta=Person.Flat(dest-p.point);
            }
            if(delta.sqrMagnitude<.43f*.43f&&!p.Passing(now)){
                p.WatchPost(now);return;
            }
            p.Travel(dest,now,catching,false,moving);
        }
    }
}
