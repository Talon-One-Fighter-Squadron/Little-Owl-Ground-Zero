using System.Collections.Generic;
using UnityEngine;
using NuclearOption.Jobs;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // Native units stay in charge of pathfinding, suspension and steering.
        // Jobs are refreshed on the main thread before physics scheduling.
        // Nuclear Option refreshes the steer point after the general job
        // fields. Intervene only on new inputs, before native obstacle avoidance.
        static void TurnLane(GroundVehicle __instance,PtrAllocation<GroundVehicleFields> ___JobFields){
            var f=Flight.action;
            if(ReferenceEquals(f,null)||f.turns.Count==0||!f.turns.TryGetValue(__instance,out var turn)||
               !___JobFields.IsCreated||__instance.disabled||!__instance.IsServer)return;
            ref var fields=ref ___JobFields.Ref();
            if(fields.monoBehaviourEnabled)turn.ShapeTurn(ref fields);
        }
        static void YieldLane(GroundVehicle __instance,PtrAllocation<GroundVehicleFields> ___JobFields){
            var f=Flight.action;
            if(ReferenceEquals(f,null)||f.slow.Count==0||!f.slow.TryGetValue(__instance,out var cap)||
               !___JobFields.IsCreated||__instance.disabled||!__instance.IsServer)return;
            ref var fields=ref ___JobFields.Ref();
            if(!fields.monoBehaviourEnabled)return;
            if(cap < -1f){
                // A cruising pace is not a pedestrian obstruction. Keep
                // stock recovery and reverse available in an empty lane.
                fields.speedLimit=Min(fields.speedLimit,-cap);
                return;
            }
            
            // Do not let the native "stuck" recovery reverse into the last
            // person leaving the rear hatch, even on a crowded turnaround.
            fields.stuckTimer=0;fields.reverseTimer=0;
            if(cap>=0)fields.speedLimit=Min(fields.speedLimit,cap);
            if(cap==0){
                fields.speedLimit=-200;
                fields.inputs.throttle=0;fields.inputs.brake=1;
            }
        }
    }

    internal sealed partial class Person {
        float hullUntil,hullGap;
        GlobalPosition hullCheck;
        V hullNormal,hullAlong;
        internal void PassHull(float now,float side,float end,float x,float z,V right,V front){
            float room=Max(side,end);
            if(hullUntil>now+.16f&&room>hullGap)return;
            hullGap=room;hullUntil=now+.175f;hullCheck=sample;
            hullNormal=Flat(side>=end?right*Sign(x):front*Sign(z)).normalized;
            V sideStep=side>=end?front:right;
            float toward=V.Dot(meeting-sample,sideStep);
            hullAlong=Flat(sideStep*(Abs(toward)>.44f?Sign(toward):side>=end?Sign(z):Sign(x))).normalized;
        }
        // A turn has inertia. Protect the displacement during the turn too, including
        // the last coasting footfall before the soldier stops beside a corner.
        void GlideAroundHull(ref V step){
            if(van!=null)return;
            float inward=-V.Dot(step,hullNormal);
            if(inward<=0)return;
            float room=hullGap+V.Dot(boots-hullCheck,hullNormal);
            float w=1-E(-.17f,.64f,room);
            if(w<=0)return;
            V glide=step+hullNormal*inward;
            float along=V.Dot(glide,hullAlong);
            if(Abs(along)<.24f)glide=hullAlong;
            else glide.Normalize();
            step=V.Lerp(step,glide,w).normalized;
        }
        void ClearHull(ref V heading,ref float speed){
            if(speed<.02f||van!=null)return;
            float toward=-V.Dot(heading,hullNormal);
            if(toward<=.025f)return;
            float room=hullGap+V.Dot(boots-hullCheck,hullNormal);
            float weight=E(.025f,.38f,toward)*(1-E(.17f,1.42f,room));
            if(weight<=0)return;
            heading=V.Lerp(heading,hullAlong+hullNormal*Clamp(.42f-room,0,.68f),weight).normalized;
            speed=Min(speed,Lerp(2.08f,4.57f,1-weight));
        }
    }

    internal sealed partial class Flight {
        internal readonly Dictionary<GroundVehicle,float> slow=new Dictionary<GroundVehicle,float>(8);
        internal readonly Dictionary<GroundVehicle,Truck> turns=new Dictionary<GroundVehicle,Truck>(4);
        float nextCrossing;
        void Crossings(float now){
            if(requests.Count+trucks.Count+supports.Count+escorts.Count+directions.Count+hulls.Count==0){
                if(slow.Count!=0)slow.Clear();
                if(turns.Count!=0)turns.Clear();
                return;
            }
            if(now<nextCrossing)return;
            nextCrossing=now+.103f;
            slow.Clear();
            if(hulls.Count!=0)CheckHulls(now);
            if(directions.Count>0)CheckDirections(now);
            foreach(var call in requests)if(call.Active)Yield(call.vehicle,now);
            turns.Clear();
            foreach(var truck in trucks)if(truck.Trip){
                Yield(truck.mount,now);
                if(truck.openingSide!=0&&truck.mount)turns[truck.mount]=truck;
            }
            foreach(var escort in supports)if(escort.moving)Yield(escort.vehicle,now);
            foreach(var escort in escorts){
                if(escort.Driving)Yield(escort.vehicle,now,escort.Cruise);
            }
        }
        void Yield(GroundVehicle v,float now,float cruise=float.PositiveInfinity){
            if(!v||v.disabled||!v.rb||!v.IsServer||v.GetHoldPosition()||!v.NetworkHQ)return;
            var rot=v.transform.rotation;
            var forward=rot*V.forward;var right=rot*V.right;
            var center=v.GlobalPosition();var velocity=v.rb.linearVelocity;
            float speed=Max(0,V.Dot(velocity,forward));
            float width=Clamp(v.definition.width*.5f,1.44f,2.26f)+.85f;
            float nose=Clamp(v.definition.length*.5f,3.84f,6.82f);
            // Predict one reaction interval plus a conservative stopping
            // envelope. Near the bumper always respect current occupancy.
            float ahead=nose+Max(15f,speed*(.88f+speed*.227f)+5.15f);
            float cap=float.PositiveInfinity;
            bool rear=false;
            var friendly=v.NetworkHQ;
            var up=rot*V.up;
            // For a fast vehicle the swept strip may be over 100 m long.
            // Bound work by the actual roster instead of visiting the empty
            // cells of a large square. Stationary mounts don't run this pass.
            for(int i=0;i<people.Count;i++){
                var s=people[i];
                if(!s.capturing||s.on||!ReferenceEquals(s.team.faction,friendly))continue;
                var d=s.sample-center;
                if(Abs(d.x)>ahead+6||Abs(d.z)>ahead+6)continue;
                float z=V.Dot(d,forward);
                if(z < -nose-4f||z>ahead||Abs(V.Dot(d,up))>3.95f+.16f*Abs(z))continue;
                float x=V.Dot(d,right);
                float gap=z-nose;
                // A soldier turning across a stationary vehicle may otherwise
                // clip a front corner even though the driver has yielded.
                if(Abs(x)<width+2.1f&&Abs(z)<nose+2.2f&&speed<3.25f&&
                   s.state==State.Field&&s.van==null&&Abs(V.Dot(d,up))<2.85f)
                    s.PassHull(now,Abs(x)-width,Abs(z)-nose-.85f,x,z,right,forward);
                float seconds=Clamp(gap/Max(speed,3.6f),.19f,2.4f);
                float shifted=x+V.Dot(s.direction,right)*s.pace*seconds;
                if(Abs(x)>width&&Abs(shifted)>width&&x*shifted>0){
                    // Allow for a soldier on the shoulder stepping out
                    // between scans. Cap the approach, not the whole road.
                    float side=Min(Abs(x),Abs(shifted))-width;
                    if(z>=0&&side<4.7f){
                        float prudent=Max(3.8f+side*1.1f,Sqrt(Max(0,4.26f*gap+7f))-1.92f);
                        cap=Min(cap,prudent*3.6f);
                    }
                    continue;
                }
                if(z<0){
                    rear=true;
                    continue;
                }
                float clear=gap-(nose>4.5f?4.73f:width>2.58f?4.43f:3.62f);
                float limit=clear<=0?0:Max(0,Sqrt(4.28f*clear+4.2f)-2.05f);
                if(limit<.89f)limit=0;
                cap=Min(cap,limit*3.6f);
                if(gap<10f&&speed<4.5f&&Abs(x)<width&&s.pace<.51f)
                    MakeRoom(s,x,right,width,now);
            }
            if(!float.IsInfinity(cap))slow[v]=Min(cap,cruise);
            else if(rear)slow[v]=float.IsInfinity(cruise)?-1:cruise;
            else if(!float.IsInfinity(cruise))slow[v]=-cruise;
        }
        static void MakeRoom(Person p,float x,V right,float width,float now){
            if(p.state!=State.Field||p.van!=null||p.stationKeeping||p.Shifting(now)||p.RaisingOrder||
                p.collect!=null||p.vaulting||p.Sheltered||p.stores.changing||p.crew!=null&&p.crew.Busy)return;
            float side=Abs(x)>.14f?Sign(x):(p.id%2==0?1:-1);
            var to=p.point+right*side*(width+.98f-Abs(x));
            if(!Footing.Leg(p.point,to,out var step,.28f)||!TerrainFit.Free(step,p,null,.91f))return;
            p.meeting=step.ToGlobalPosition();p.seekUntil=now+2.47f;
            p.advancing=true;p.marchSpeed=2.68f;
        }
    }
}
