using NuclearOption.Jobs;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class LandingRoutes {
        // Score just the opening arc. A blind U-turn can put the outside wheels
        // over a cut in the road long before the normal route diverges.
        // A short pull-off sometimes gets routed right back to the road node.
        // Require a continuous dry wheel track and clear body envelope before
        // asking the game's driver to omit the intermediate waypoints.
        // Limit the long, three-track check to one vehicle per rendered
        // frame, even when a whole column receives the same attack order.
        static int lastApproachFrame=-1;
        internal static bool ApproachSlot(){
            int now=Time.frameCount;
            if(lastApproachFrame==now)return false;
            lastApproachFrame=now;
            return true;
        }
        internal static bool ClearApproach(V here,V end,bool flagRun=false){
            V axis=Flat(end-here);
            float length=axis.magnitude;
            if(length<12||length>(flagRun?230:82)||Deck(here)!=null||Deck(end)!=null)return false;
            V flank=new V(axis.z,0,-axis.x);flank*=1.83f/length;
            if(!LandAt(here,out V last,.94f)||flagRun&&FieldBarricade.AcrossLane(last,end))return false;
            int count=CeilToInt(length/(flagRun?3.85f:2.42f));
            float rise=length/count*(flagRun?.14f:.348f)+.095f;
            for(int i=1;i<=count;i++){
                V at=here+axis*((float)i/count);
                if(!LandAt(at,out V center,.909f)||Abs(center.y-last.y)>rise||
                   !LandAt(at+flank,out V l,.909f)||!LandAt(at-flank,out V r,.909f)||
                   Abs(l.y-center.y)>.56f||Abs(r.y-center.y)>.56f||
                   Physics.CheckCapsule((flagRun?last:center)+V.up*1.77f,center+V.up*2.13f,1.48f,
                       PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return false;
                last=center;
            }
            return true;
        }
        static float ArcRisk(V at,V ahead,V across,float side,float radius){
            V previous=at;
            float hazard=0;
            for(int j=1;j<=10;j++){
                float u=j*(PI/10f);
                V center=at+ahead*(Sin(u)*radius)+across*(side*(1-Cos(u))*radius);
                if(!LandAt(center,out var ground,.58f))return 10;
                float d=Flat(ground-previous).magnitude;
                float grade=Abs(ground.y-previous.y)/Max(.5f,d);
                V outer=center+(ahead*Sin(u)-across*(side*Cos(u)))*1.76f;
                if(!LandAt(outer,out var flank,.58f))return 10;
                hazard=Max(hazard,Max(grade,Abs(ground.y-flank.y)/1.76f));
                previous=ground;
            }
            return hazard;
        }
        internal static int TurningSide(V position,V forward,V goal,float length){
            V facing=Flat(forward).normalized,offset=Flat(goal-position);
            if(offset.sqrMagnitude<38*38||V.Dot(facing,offset.normalized)>-.68f||
               !LandAt(position,out var start,.911f)||Abs(position.y-start.y)>4||Deck(position)!=null)return 0;
            V right=new V(facing.z,0,-facing.x);
            float radius=Clamp(length*1.78f,10.9f,16.5f);
            float left=ArcRisk(start,facing,right,-1,radius),r=ArcRisk(start,facing,right,1,radius);
            if(Max(left,r)<.418f||Min(left,r)>.449f||Abs(left-r)<.179f)return 0;
            return left<r?-1:1;
        }
    }

    internal sealed partial class Truck {
        internal int openingSide;
        internal void ShapeTurn(ref GroundVehicleFields fields){
            if(openingSide==0||!advancing||braking>=0||!mount||mount.GetHoldPosition()||
               Time.time-roadStart>5f||Flat(mount.GetDestination()-dest).sqrMagnitude>1||
               mount.NetworkHQ!=side||driver!=null&&driver.IsOnBridge()){
                openingSide=0;
                return;
            }
            if(!fields.steeringInfoNullable.HasValue||fields.reverseTimer>0)return;
            var path=fields.steeringInfoNullable.Value;
            V forward=Flat(root.forward).normalized;
            // The first native steer point may be the lane under the wheels.
            // Judge completion against the new leg and keep its chosen side until
            // the destination is ahead. Native obstacle and speed brakes still apply.
            float alignment=V.Dot(forward,Flat(dest.ToLocalPosition()-root.position).normalized);
            if(alignment>.21f){openingSide=0;return;}
            // Leave obstacle avoidance, braking, route and player command ownership with the game.
            V right=new V(forward.z,0,-forward.x);
            if(V.Dot(Flat(path.steerVector).normalized,right)*openingSide<.27f)
                fields.steeringInfoNullable=new SteeringInfo(right*openingSide,90);
        }
    }
}
