using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.FieldBits;
using Note=AH16N.Airborne.FieldControl.Msg;

namespace AH16N.Airborne {
    // One per occupied position. No personal controller or physics body is
    // attached to the hundreds of AI in a normal game.
    internal sealed class FieldMotor {
        internal FieldBits pressed;
        internal V velocity;
        internal float sightNext,stepCheck,toolAt,tubeFire,showUntil,unsling,lower;
        internal bool tubeLatch,floor,close,sprinting,usingTool,heldTool,placing;
        internal float careAt,headCheck,headRoom;
        float leanRate;
        const float LeanRange=.245f;
        internal const float TubeWalk=1.27f;
        internal static V Eye(V ground,V right,float height,float lean)=>
            ground+V.up*(height-.029f*lean*lean)+right*(LeanRange*lean);
        // Exact critically damped step. Keep momentum through a reversal,
        // but cancel it when a physical stop cuts the travel short.
        internal float EaseLean(float current,float goal,float dt){
            if(current==goal&&leanRate==0)return current;
            const float spring=22f;
            float distance=current-goal,decay=Exp(-spring*dt);
            float momentum=leanRate+spring*distance;
            float next=goal+(distance+momentum*dt)*decay;
            leanRate=(leanRate-spring*momentum*dt)*decay;
            if(Abs(next-goal)<.0006f&&Abs(leanRate)<.018f){leanRate=0;return goal;}
            return Clamp(next,-1,1);
        }
        internal float StepLean(Person p,V foot,V right,float height,float current,float goal,float dt){
            float wanted=EaseLean(current,goal,dt);
            if(wanted==0)return 0;
            float safe=Lean(p,foot,right,height,wanted);
            if(Abs(safe-wanted)>.00001f)leanRate=0;
            return safe;
        }
        internal void ClearLean()=>leanRate=0;
        internal byte aid;
        internal HandItem item;
        internal Note note;
        internal Contact tracked;
        internal static float Height(float knee,float low)=>Lerp(1.494f-.41f*knee,.351f,low);
        internal void Tell(Note text,float seconds=.76f){note=text;showUntil=Time.time+seconds;}
        internal void Write(Person p,AirNetwork.Packet w,bool triggerBlocked=false){
            w.At(p.boots.AsVector3());w.Small(velocity,16);w.Unit(p.knee);w.Unit(p.DirectLow);w.Delta(p.lean,127);
            w.B((int)(triggerBlocked?Note.ReleaseTrigger:Time.time<showUntil?note:Note.None));
            // No gun heat gauge while holding the medical kit. Reuse its
            // byte for treatment, and return to actual heat on changing kit.
            float care=item==HandItem.Aid?FieldMedical.Progress(p):-1;
            w.B((close?1:0)|(sprinting?2:0)|(p.stores.changing?4:0)|(p.Deployed?8:0)|(p.stationKeeping?16:0)|(care>=0?32:0)|(p.DirectLock?64:0)|(p.selectedTube!=null?128:0));
            // Use the idle magazine phase slot for the remaining exchange time.
            float left=p.TubeUntil-Time.time;
            w.Unit(p.stores.changing?p.stores.progress:left<=0?0:Ceil(left*255f/Person.TubeCycle(p.launcher))/255f);
            w.Unit(care>=0?care:p.stores.heat);
            // A crew at the carriage has no shoulder launcher out. Reuse
            // its lift byte so the owner's arms follow the real setup clock.
            w.Unit(p.role==Job.Cannon&&p.stationKeeping&&p.crew!=null?p.crew.elapsed:p.pull);
            // Magazines hold up to 75. Preserve the reload kind for a client
            // that first sees the exchange after the magazine is out.
            w.B(p.stores.Filled|(p.stores.changing&&p.stores.spent?128:0));w.H(p.stores.Total);w.H(p.stores.shots);w.B(p.remainingTubes);w.H(p.tubeSent);
            // A free rifle never uses a fixed mount heading. Reuse that
            // slot for the near-cover pose without another message or ray.
            if(p.selectedTube!=null&&!p.Deployed)w.U(p.selectedTube.unit.NetId);
            else w.F(p.Deployed?p.crew.heading.eulerAngles.y:lower);
        }
        static readonly RaycastHit[] hits=new RaycastHit[12];
        // Both ends of the capsule are above the floor. Height changes are
        // checked separately. Ignore the owner's native hitboxes, never walls.
        internal static float Clearance(Person p,V from,V to,float radius,V axis,float length){
            int n=Physics.CapsuleCastNonAlloc(from,to,radius,axis,hits,length,Person.ray,QueryTriggerInteraction.Ignore);
            float limit=n==hits.Length?0:length;
            for(int i=0;i<n;i++){
                var h=hits[i];hits[i]=default;
                if(!Person.Hits(h,p.body))limit=Min(limit,h.distance);
            }
            return limit;
        }
        internal static float Ray(Person p,V from,V axis,float length,out RaycastHit closest){
            int n=Physics.RaycastNonAlloc(from,axis,hits,length,Person.ray,QueryTriggerInteraction.Ignore);
            closest=default;
            float limit=n==hits.Length?0:length;
            for(int i=0;i<n;i++){
                var h=hits[i];hits[i]=default;
                if(h.distance<limit&&!Person.Hits(h,p.body)){closest=h;limit=h.distance;}
            }
            return limit;
        }
        internal static float Lean(Person p,V ground,V right,float height,float lean){
            if(lean==0)return 0;
            V start=ground+V.up*height;
            float reach=Abs(lean)*LeanRange;
            float room=Clearance(p,start,start-V.up*.15f,.136f,right*Sign(lean),reach+.018f);
            return room>=reach+.018f?lean:Sign(lean)*Max(0,room-.018f)/LeanRange;
        }
        internal static float Rate(Person p,FootIntent c,bool fast){
            float carry=p.role==Job.Cannon?.68f:p.role==Job.Gunner?.75f:p.remainingTubes>0?.86f:p.role==Job.Automatic?.93f:1;
            float top=c.Has(Prone)?.67f:c.Has(Kneel)?1.77f:fast?5.45f:c.Has(Walk|Aim)?1.55f:3.18f;
            return top*carry*(c.axis.z<0?.75f:1);
        }
    }

    internal sealed partial class Person {
        internal float DirectLow=>prone;
        internal bool ReadyToDrive=>!vaulting&&!ride&&van==null&&collect==null&&
            (!stationKeeping||crew!=null&&crew.gun==this&&crew.Live&&!crew.Walk)&&
            (directControlled||!FieldMedical.Busy(this));
        internal void AcquireDirect(FieldMotor m){
            directControlled=true;
            rig.FlushVisual();visualDebt=coastDebt=0;
            Unwatch();StandDown();LeaveShelter(Time.time);LeavePost();
            seekUntil=0;advancing=false;freeAfter=0;
            m.velocity=travelDir*pace;
        }
        internal void ReleaseDirect(){
            if(!directControlled)return;
            team?.StopFollowing(this);
            FieldStand.Release(this);
            directControlled=false;
            FieldSignals.Act(this,0,V.zero,false,out _);
            if(assisting!=null){
                FieldMedical.Act(this,1,false,out _);FieldMedical.Act(this,2,false,out _);
            }
            if(state!=State.Field)return;
            StandDown();LeavePost();
            // The wheel left this player's movement alone. Discard the
            // AI waypoint from before possession when returning to the file.
            if(team!=null&&team.goal.footOrder&&!stationKeeping&&!ride&&van==null)meeting=boots;
            wantShoulder=false;observe=false;freeAfter=0;lean=0;seekUntil=0;
            pace=0;way?.Clear();stepCheck=0;
            if(team!=null)team.nextPlan=0;
        }
        bool StepDirect(V shift,float height,bool low){
            float step=shift.magnitude;
            if(step<.00001f)return false;
            var here=point;var axis=shift/step;
            float radius=low?.161f:.245f;
            V a=here+V.up*(low?.315f:.484f),b=here+V.up*Max(height+.112f-radius,a.y-here.y);
            float distanceFree=FieldMotor.Clearance(this,a,b,radius,axis,step+.016f);
            step=Min(step,distanceFree-.016f);
            if(step<=.00001f)return false;
            var to=here+axis*step;
            if(!Transport.Support(to+V.up*.37f,.83f,out var floor,out var normal)||normal.y<.68f||
                Abs(floor.y-here.y)>(low?.085f:.215f)+step*.77f||floor.y<=Datum.LocalSeaY+.016f)return false;
            if(floor.y-here.y>.04f&&FieldMotor.Clearance(this,b,b,radius,V.up,floor.y-here.y)<floor.y-here.y)return false;
            boots=floor.ToGlobalPosition();distance+=step;
            return true;
        }
        void WalkDirect(FieldMotor m,FootIntent c,float now,float dt){
            facing=Q.Euler(0,c.yaw,0);
            bool proneKey=c.Has(FieldBits.Prone)&&pull<.06f;
            if(proneKey&&now>=m.stepCheck){
                m.floor=RoomBelow(direction,true,true);m.stepCheck=now+.135f;
                if(m.floor)lieYaw=facing;
                else m.Tell(Note.Floor,.24f);
            }
            if(!proneKey)m.stepCheck=0;
            bool low=proneKey&&m.floor;
            bool crouch=c.Has(Kneel)||proneKey||FieldMedical.Busy(this);
            // Do not let the eye or weapon rise through a low overhang. A
            // stationary soldier at full height never pays for this sweep.
            if(!low&&(prone>.01f||!crouch&&knee>.01f)){
                if(now>=m.headCheck){
                    float from=FieldMotor.Height(knee,prone)-.082f;
                    V at=point+V.up*from;
                    m.headRoom=from+FieldMotor.Clearance(this,at,at,.162f,V.up,1.56f-from);
                    m.headCheck=now+.075f;
                }
                if(m.headRoom<1.47f)crouch=true;
                if(m.headRoom<1.06f&&prone>.01f)low=true;
            }else m.headCheck=0;
            stancePlan=low?FiringPose.Low:crouch?FiringPose.Kneel:FiringPose.Upright;
            m.sprinting=c.Has(Sprint)&&!c.Has(FieldBits.Aim|Fire|Walk)&&c.axis.z>.39f&&knee<.2f&&!crouch&&!stores.changing&&pull<.04f;
            float speed=FieldMotor.Rate(this,c,m.sprinting)*FieldMedical.Speed(this);
            if(prone>.18f)speed=Min(speed,.65f);
            if(knee>.32f)speed=Min(speed,1.76f);
            // Keep the same weight in the sight, from search through release.
            // Decelerate from a run through the regular motor, never pin the feet.
            if(m.item==HandItem.Tube&&c.Has(FieldBits.Aim)||pull>.1f||selectedTube!=null)
                speed=Min(speed,FieldMotor.TubeWalk);
            V desired=facing*c.axis*speed;
            m.velocity=V.MoveTowards(m.velocity,desired,dt*(desired.sqrMagnitude<.001f?21:14));
            var start=point;
            float height=FieldMotor.Height(knee,prone);
            if(m.velocity.sqrMagnitude>.0005f&&dt>.00001f){
                V shift=m.velocity*dt;
                if(!StepDirect(shift,height,prone>.65f)){
                    if(Abs(shift.x)>.0001f&&Abs(shift.z)>.0001f){
                        if(!StepDirect(new V(shift.x,0,0),height,prone>.65f))
                            StepDirect(new V(0,0,shift.z),height,prone>.65f);
                    }
                    m.velocity=Flat(point-start)/dt;
                }
            }
            pace=m.velocity.magnitude;
            if(pace>.001f)travelDir=m.velocity/pace;
            freeAfter=now+.23f;
            float wanted=m.sprinting||prone>.1f||pull>.1f?0:(c.Has(Left)?-1:0)+(c.Has(Right)?1:0);
            lean=m.StepLean(this,point,facing*V.right,height,lean,wanted,dt);
            tuck=MoveTowards(tuck,crouch?.84f:0,dt*3.27f);
        }
        internal void RunDirect(FieldMotor m,FootIntent c,float now,float dt){
            FieldBits pressed=m.pressed;m.pressed=0;
            dt=Clamp(dt,0,.065f);
            stores.Tick(this,dt);stores.Cool(now);Eject(now);
            if((pressed&FieldBits.Deploy)!=0&&c.item!=HandItem.Laser){
                if(crew==null||crew.gun!=this||!crew.Live||crew.hand.directControlled)m.Tell(Note.Partner);
                else if(crew.Busy)crew.Finish(now);
                else if(!crew.Deploy(point-facing*Crew.GunStation,direction,c.pitch< -14,now))m.Tell(Note.Floor);
            }
            if(c.item==HandItem.Cover&&role!=Job.Automatic){c.item=HandItem.Weapon;c.keys=0;pressed=0;}
            if(m.item==HandItem.Cover&&FieldBarricade.Active(this)>=0){
                c.item=HandItem.Cover;c.axis=V.zero;c.keys&=Kneel;pressed=0;
            }
            if(stationKeeping)c.item=HandItem.Weapon;
            if(c.item!=m.item&&!stores.changing){
                m.item=c.item;m.unsling=now+.232f;m.toolAt=0;m.tubeFire=0;
                if(selectedTube!=null)StandDown();
            }
            bool designating=m.item==HandItem.Laser&&c.item==HandItem.Laser;
            bool deploying=designating&&(pressed&FieldBits.Deploy)!=0;
            if(deploying&&!FieldStand.Press(this,c.yaw,c.pitch))m.Tell(Note.Floor);
            bool paired=designating&&FieldStand.Distance(this)>=0;
            if(FieldStand.Count!=0){
                FieldStand.Aim(this,paired&&c.Has(FieldBits.Aim)&&!deploying,c.yaw,c.pitch);
                if(paired&&c.Has(FieldBits.Aim)) {c.axis=V.zero;c.keys&=~FieldBits.Sprint;}
            }
            V look=c.Turn*V.forward;
            if(!stationKeeping)WalkDirect(m,c,now,dt);
            else {m.velocity=V.zero;m.sprinting=false;lean=0;m.ClearLean();}
            bool fire=(c.Has(Fire)||(pressed&Fire)!=0)&&!m.sprinting&&now>=m.unsling;
            if(deploying||paired&&!FieldStand.IsRemote(this)||designating&&!c.Has(FieldBits.Aim))fire=false;
            if(m.item==HandItem.Weapon&&(pressed&FieldBits.Reload)!=0&&(!stationKeeping||Deployed))
                Reload(Deployed&&crew.Live);
            // A short buffer lets the sight settle. Never carry a trigger
            // pull to a later contact or across a release of the sight.
            if(!c.Has(Fire))m.tubeLatch=false;
            if(!c.Has(FieldBits.Aim)||m.item!=HandItem.Tube||m.tubeLatch)m.tubeFire=0;
            else if(fire&&selectedTube!=null)m.tubeFire=now+.19f;
            bool launching=m.item==HandItem.Tube&&!stationKeeping&&
                c.Has(FieldBits.Aim)&&!stores.changing;
            DirectTube(m,now,dt,look,launching);
            if(m.item==HandItem.Cover){
                bool pack=(pressed&FieldBits.Reload)!=0;
                if(!stores.changing&&pull<.03f&&(pack||fire&&!m.placing))
                    FieldBarricade.Use(this,m,c.yaw,pack);
                m.placing=fire;
            }else m.placing=false;
            bool tools=m.item>=HandItem.Laser&&m.item<=HandItem.Aid&&!stores.changing&&pull<.03f;
            if(tools!=m.usingTool||tools&&(now>=m.toolAt||pressed!=0||!fire&&m.heldTool)){
                m.usingTool=tools;m.toolAt=now+.05f;m.heldTool=fire;
                if(tools&&m.item==HandItem.Smoke)FieldSignals.SetColour(this,c.color);
                if(tools&&m.item==HandItem.Laser)FieldSignals.SetCode(this,c.color);
                FieldSignals.Act(this,tools?(byte)m.item:(byte)0,look,fire,out _);
            }
            // The tool action is throttled. During the short windup use
            // this tick's accepted look even between action samples.
            if(tools&&signals?.pending!=null&&!signals.auto&&signals.tool==(byte)m.item)
                signals.direction=look;
            byte care=(byte)(tools&&m.item==HandItem.Aid?(c.Has(Drag)?2:fire?1:0):0);
            if(care!=m.aid&&m.aid!=0)FieldMedical.Act(this,m.aid,false,out _);
            if(care!=0&&(care!=m.aid||now>=m.careAt)){
                m.careAt=now+.086f;
                if(FieldMedical.Act(this,care,true,out _))m.Tell(care==2?Note.Dragged:Note.Working,.21f);
                else m.Tell(Note.Stabilize,.21f);
            }
            m.aid=care;
            bool weapon=m.item==HandItem.Weapon&&pull<.06f&&now>=m.unsling;
            // One existing eye probe per controlled gun. Fold the stock in
            // progressively and stop firing before the barrel reaches cover.
            float obstruction=0;
            if(weapon){
                float reach=Max(.75f,rig.kit.muzzle.z+.25f);
                // Keep the sight up until the barrel is nearly at the wall.
                // The trigger gate still precedes contact, including fast steps.
                float start=reach+.14f;
                float gap=FieldMotor.Ray(this,DirectEye,look,start,out _);
                obstruction=SmoothStep(0,1,InverseLerp(start,reach-.195f,gap));
            }
            m.lower=weapon?MoveTowards(m.lower,obstruction,dt*(obstruction>m.lower?11f:7f)):0;
            m.close=weapon&&(obstruction>.26f||m.lower>.18f);
            gaze=predicted=look;observe=weapon;
            wantShoulder=weapon&&!m.sprinting&&!m.close&&!stores.changing;
            refreshing=true;
            try{
                if(stationKeeping)ToStation(now,dt);
                else PoseWalk(now,dt,tuck,0);
            }finally{refreshing=false;}
            if(launching&&DirectLock&&now<m.tubeFire){
                int was=tubeSent;DischargeTube(now);
                if(was!=tubeSent){m.tubeFire=0;m.tubeLatch=true;}
            }
            if(weapon&&fire)DirectShot(m,c,now,look);
            SyncBody(point+V.up*.645f);
        }
    }
}
