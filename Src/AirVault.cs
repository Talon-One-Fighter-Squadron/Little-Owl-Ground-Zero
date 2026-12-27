using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    // Never create a link across moving vehicles, railings over water, tall
    // parapets, or obstacles without a safe area on the far side.
    internal struct Ledge {
        internal V lip,leave;
        internal float length,height,depth,slant;
        internal static bool See(V at,V axis,float length,out Ledge edge){
            edge=default;
            const QueryTriggerInteraction skip=QueryTriggerInteraction.Ignore;
            int walls=PhysicsLayers.StaticsMask;
            V stem=at+V.up*.236f;
            if(!Physics.Raycast(stem,axis,out var h,length,walls,skip)||h.rigidbody||
               V.Dot(h.normal,axis)>-.821f||h.distance<.294f)return false;
            // Judge a lip against its own approach. A low fence on a slope
            // can look too tall or too short from the start of a long leg.
            float run=h.distance;
            if(run>3.12f){
                float trim=run-1.46f;
                if(!Footing.Leg(at,at+axis*trim,out var near))return false;
                at=near;
                length-=trim;
                if(!Physics.Raycast(at+V.up*.236f,axis,out var face,length,walls,skip)||
                    face.collider!=h.collider||V.Dot(face.normal,axis)>-.821f||
                    Abs(face.distance-1.46f)>.14f)return false;
                h=face;
            }
            V crown=at+axis*(h.distance+.053f)+V.up*.922f;
            if(!Physics.Raycast(crown,V.down,out var v,.713f,walls,skip)||v.collider!=h.collider||v.normal.y<.957f)return false;
            if(!Physics.Raycast(h.point+axis*.674f,-axis,out var rear,.618f,walls,skip)||rear.collider!=h.collider)return false;
            float depth=.674f-rear.distance;
            if(depth>.525f||h.distance+depth+.61f>length)return false;
            V beyond=at+axis*(h.distance+depth+.723f);
            if(!Footing.Ground(beyond,.271f,out beyond)||Abs(beyond.y-at.y)>.171f||!Footing.Room(beyond,.405f))return false;
            float rise=v.point.y-at.y;
            if(rise<.234f||rise>.783f||v.point.y-beyond.y>.83f)return false;
            V floor=v.point-V.up*(rise)-axis*.053f;
            V side=new V(axis.z,0,-axis.x);
            // Probe along the obstacle face. A perpendicular offset relative to
            // the runner misses one end of a narrow wall on diagonal approaches.
            float slant=-V.Dot(h.normal,side)/V.Dot(h.normal,axis);
            V across=side+axis*slant;
            for(int i=-1;i<=1;i+=2){
                if(!Physics.Raycast(crown+across*(i*.298f),V.down,out var cap,.713f,walls,skip)||cap.collider!=h.collider||
                   Abs(cap.point.y-v.point.y)>.065f||cap.normal.y<.93f)return false;
                if(!Footing.Ground(beyond+side*(i*.21f),.242f,out var sole)||Abs(sole.y-beyond.y)>.107f)return false;
            }
            if(!Footing.Sweep(floor+V.up*(rise+.024f)-axis*.57f,axis,1.28f+depth,.394f,out _)||
               !Footing.Room(floor-axis*.49f,.31f))return false;
            if(h.distance>1.05f&&!Footing.Leg(at,floor-axis*.581f,out _))return false;
            edge.lip=v.point;edge.slant=slant;edge.leave=beyond;edge.length=run;
            edge.depth=depth;edge.height=rise;
            return true;
        }
    }

    internal sealed partial class Person {
        internal bool vaulting;
        internal int vaults;
        internal float phaseOver;
        float approachOver,overDuration,fromStand,exitHeight,aboveWall,faceAt,backAt,slopeAt;
        V lowLeft,lowRight;
        Q baseYaw;
        GlobalPosition takeoff,landing,palm;
        internal bool VaultReady=>!vaulting&&state==State.Field&&crew==null&&
            !Raising&&!Sheltered&&!stores.changing&&collect==null&&!stationKeeping&&
            !Follows&&optics<.001f&&fear<.55f&&knee<.04f&&team.order==Instruction.Advance;
        internal bool Over(V foot,V line,float routeLength,out V hop){
            hop=foot;
            if(!VaultReady||!Ledge.See(foot,line,routeLength,out var edge))return false;
            approachOver=Time.time+1.25f;
            // Stop short of an obstructed landing lane. Recheck occupancy
            // and the edge from the actual planted foot before committing.
            hop=edge.leave+line*.53f;
            return true;
        }
        bool TakeStep(V start,float paceNext){
            if(approachOver<=0||Time.time>approachOver||!VaultReady||paceNext<.2f)return false;
            V dir=direction;
            if(V.Dot(Flat(meeting-boots),dir)<.91f||!Ledge.See(start,dir,2.92f,out var edge)||edge.length>.758f)return false;
            if(!TerrainFit.Free(edge.leave,this,null,.92f)){pace=0;return false;}
            takeoff=boots;landing=edge.leave.ToGlobalPosition();baseYaw=facing;
            palm=(edge.lip-(new V(dir.z,0,-dir.x)+dir*edge.slant)*.244f).ToGlobalPosition();
            fromStand=WalkHeight(paceNext,tuck);
            aboveWall=edge.height;exitHeight=edge.leave.y-start.y;
            slopeAt=edge.slant;faceAt=edge.length;backAt=edge.length+edge.depth;
            rig.FillPose();
            lowLeft=rig.AirBone(9)+V.up*fromStand;
            lowRight=rig.AirBone(15)+V.up*fromStand;
            // Choose the next two contact points once. Keep both sole pivots
            // when handing the weight back to ordinary walking.
            Feet(landing.AsVector3(),baseYaw,.106f,.061f);
            overDuration=.755f+.268f*edge.height+.093f*edge.depth+.059f*Sin(seed);
            phaseOver=0;vaulting=true;approachOver=0;
            pace=stepCheck=0;
            way?.Clear();
            Unwatch();
            return true;
        }
        void Vault(float now,float dt){
            phaseOver=Min(1,phaseOver+dt/overDuration);
            float u=phaseOver;
            V stride=landing-takeoff;
            V progress=Flat(stride)*Lerp(u,E(.07f,.94f,u),.246f);
            float pitchIn=E(0,.249f,u)*(1-E(.519f,.951f,u));
            float crouch=Sin(PI*E(.61f,.993f,u));
            float gather=Sin(PI*E(0,.273f,u));
            float arch=Sin(PI*E(.025f,.94f,u));
            float floor=exitHeight*E(.45f,.88f,u);
            float stand=Lerp(fromStand,.763f,u)+(.123f+aboveWall*.55f)*arch-.102f*gather-.106f*crouch;
            V origin=takeoff.ToLocalPosition();
            V core=progress+V.up*(stand+floor);
            var chest=Q.AngleAxis(7.5f*pitchIn,V.up);
            facing=baseYaw*chest;
            Q toPose=Q.Inverse(facing);
            bool support=aboveWall>.485f;
            float load=support?E(0,.202f,u)*(1-E(.31f,.536f,u)):0;
            // Lift the glove just before the torso extends beyond its reach.
            float brace=support?E(0,.202f,u)*(1-E(.277f,.475f,u)):0;
            var palmRotation=Q.Euler(37,-12,13);
            var touch=palm.ToLocalPosition()-origin+V.up*.043f;
            float pitch=4+(support?47:28)*pitchIn+10*crouch;
            float twist=-18*pitchIn,lean=(support?13:5)*pitchIn;
            if(load>.001f){
                V shoulder=Rider.VaultShoulder(Q.Euler(pitch,twist,lean));
                V delta=toPose*(touch-core)+palmRotation*new V(-.032f,-.010f,-.061f)-shoulder;
                float reach=Sqrt(Max(.03f,.536f*.536f-delta.x*delta.x-delta.z*delta.z));
                // The hips yield to the planted palm during the push. The
                // hand never lengthens itself to reach a lower obstacle.
                core.y-=Min(.176f,Max(0,-delta.y-reach))*load;
            }
            V Boot(bool left){
                float l=left?E(.183f,.814f,u):E(.08f,.712f,u);
                Sole sole=left?leftBoot:rightBoot;
                V end=sole.pos-takeoff.AsVector3()+sole.roll*sole.facing*V.up*.103f;
                V location=V.Lerp(left?lowLeft:lowRight,Q.Inverse(baseYaw)*end,l);
                float high=left?E(.137f,.371f,u)*(1-E(.617f,.85f,u)):E(.023f,.271f,u)*(1-E(.522f,.754f,u));
                // Oblique approaches put one boot over the lip earlier. Ease
                // up before the toe reaches the face and hold through the heel.
                V first=left?lowLeft:lowRight;
                float near=faceAt+slopeAt*location.x-.069f*Abs(slopeAt);
                float enter=E(Min(first.z,near-.49f),Max(first.z+.052f,near-.244f),location.z);
                float far=backAt+slopeAt*location.x+.076f*Abs(slopeAt);
                float clear=E(far+.219f,far+.592f,location.z);
                high=Max(high,enter*(1-clear));
                location.x+=high*(left?.033f:.105f);
                location.y+=high*(aboveWall+.119f-exitHeight*l);
                return toPose*(baseYaw*location-core);
            }
            var pose=new Posture{
                time=now+seed,footL=Boot(true),footR=Boot(false),
                rotL=Q.Slerp(Q.Euler(24*arch,-8,0),toPose*leftBoot.roll*leftBoot.facing,E(.782f,.93f,u)),
                rotR=Q.Slerp(Q.Euler(-9*arch,10,0),toPose*rightBoot.roll*rightBoot.facing,E(.677f,.81f,u)),
                pitch=pitch,twist=twist,lean=lean,
                look=13*pitchIn,nod=-23*pitchIn+6*crouch,
                trail=1,secure=E(0,.184f,u)*(1-E(.648f,1,u)),brace=brace,
                openLeft=.33f*brace,leftFacing=palmRotation,
                leftGoal=toPose*(touch-core)
            };
            boots=(origin+progress+V.up*floor).ToGlobalPosition();
            rig.Place(origin+core,facing);
            rig.AirPose(ref pose);
            SyncBody(origin+core);
            if(u>=.73f&&u-dt/overDuration<.73f)Foley(Noise.Dirt1,.424f,16,true);
            if(u>=1){
                vaults++;vaulting=false;facing=baseYaw;boots=landing;
                pace=1.56f;stepCheck=0;checkWalk=now+1.54f;
                lastWalk=boots;tuck=.094f;
                team.nextPlan=Min(team.nextPlan,now+.05f);
            }
        }
    }
}
