using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        // A disabled escort stops issuing commands, but its chassis still blocks
        // the exit. Keep the footprint tied to the physical unit, not its AI.
        readonly List<GroundVehicle> hulls=new List<GroundVehicle>(4);
        internal void NoticeHull(GroundVehicle car){
            if(car&&!hulls.Contains(car))hulls.Add(car);
        }
        void CheckHulls(float now){
            for(int i=hulls.Count-1;i>=0;i--){
                GroundVehicle v=hulls[i];
                if(!v||!v.gameObject.activeInHierarchy){hulls.RemoveAt(i);continue;}
                if(v.rb&&v.rb.linearVelocity.sqrMagnitude>12.25f)continue;
                var at=v.GlobalPosition();
                var q=v.transform.rotation;
                V forward=Flat(q*V.forward);
                if(forward.sqrMagnitude<.25f)forward=V.forward;
                else forward.Normalize();
                V right=new V(forward.z,0,-forward.x);
                float half=Max(1.42f,v.definition.width*.5f+.91f);
                float end=Max(2.52f,v.definition.length*.5f+.96f);
                float radius=Max(half,end)+12.4f;
                var near=space.Near(at,radius);
                while(near.Take(out var s)){
                    if(s.state!=State.Field||s.van!=null||s.ride||s.on)continue;
                    V delta=s.sample-at;
                    if(Abs(delta.y)>4.1f||delta.sqrMagnitude>radius*radius)continue;
                    float x=V.Dot(delta,right),z=V.Dot(delta,forward);
                    if(Abs(x)<half+2.5f&&Abs(z)<end+2.5f)
                        s.PassHull(now,Abs(x)-half,Abs(z)-end,x,z,right,forward);
                    s.AroundCargo(v,now,delta,right,forward,half,end);
                }
            }
        }
    }

    internal sealed partial class Person {
        GroundVehicle flanking;
        V through;
        float flankSign,flankUntil;
        GlobalPosition outside;
        internal bool Passing(float now)=>flankUntil>now&&team.order==Instruction.Advance&&
            !ride&&van==null&&!stationKeeping&&!Sheltered&&!Shifting(now)&&
            !RaisingOrder&&collect==null&&!vaulting;
        // The formation slot can be inside the vehicle, or on its opposite side.
        // Choose a shoulder in objective space before reaching the first corner.
        // Preserve it even when the driver turns or a neighbouring file catches up.
        internal void AroundCargo(GroundVehicle car,float now,V delta,V right,V forward,float half,float end){
            if(team.order!=Instruction.Advance||!team.moving||team.distanceLeft<6||
               team.rallyCrew||team.push.sqrMagnitude<.8f||!movedClear)return;
            bool same=flankUntil>now;
            if(same&&!ReferenceEquals(flanking,car))return;
            if(same&&V.Dot(through,team.push)<.46f){flankUntil=0;return;}
            V axis=same?through:team.push;
            V lateral=new V(axis.z,0,-axis.x);
            float c=Abs(V.Dot(axis,forward)),s=Abs(V.Dot(axis,right));
            float extent=end*c+half*s;
            float width=half*c+end*s;
            float along=V.Dot(delta,axis),x=V.Dot(delta,lateral);
            if(along>extent+1.65f||along < -extent-9.8f||Abs(x)>width+(same?3.75f:1.74f)){
                if(same)flankUntil=0;
                return;
            }
            if(!same){
                if(along>extent||-along>team.distanceLeft+2.5f)return;
                flankSign=Abs(x)>.38f?Sign(x):((id&1)==0?1:-1);
                flanking=car;through=axis;
            }
            float room=width+.92f+.47f*(id%4);
            float stride=Abs(x)>width+.23f||along>extent?Max(3.2f,extent+3.35f-along):
                Max(.16f,-extent-.48f-along);
            outside=sample+axis*Min(8.8f,stride)+lateral*(room*flankSign-x);
            flankUntil=now+.37f;
        }
    }
}
