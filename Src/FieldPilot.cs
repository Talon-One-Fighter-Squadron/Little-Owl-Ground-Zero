using System;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using K=AH16N.Airborne.FieldKey;
using B=AH16N.Airborne.FieldBits;
using static AH16N.Airborne.FieldKeys;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal static partial class FieldControl {
        internal struct Reading {
            internal GlobalPosition ground;
            internal V velocity;
            internal float knee,low,lean,reload,heat,lift,heading,treatment,lower;
            internal int mag,total,shots,tubes,fired;
            internal float tubeUntil;
            internal bool TubeReload=>tubes>0&&tubeUntil>Time.time;
            internal bool wall,running,loading,spent,set,joined,locked,tracking;
            internal Unit tracked;
            internal Msg notice;
            internal void Sample(Person p,FieldMotor m){
                ground=p.boots;velocity=m==null?V.zero:m.velocity;knee=p.knee;low=p.DirectLow;lean=p.lean;
                var a=p.stores;mag=a.Filled;total=a.Total;shots=a.shots;tubes=p.remainingTubes;fired=p.tubeSent;tubeUntil=p.TubeUntil;
                locked=p.DirectLock;tracking=p.selectedTube!=null;tracked=p.selectedTube?.unit;
                loading=a.changing;spent=loading&&a.spent;reload=a.progress;heat=a.heat;set=p.Deployed;joined=p.stationKeeping;
                lift=joined&&p.role==Job.Cannon&&p.crew!=null?p.crew.elapsed:p.pull;
                treatment=FieldMedical.Progress(p);
                if(set)heading=p.crew.heading.eulerAngles.y;
                if(m==null)return;
                wall=m.close;lower=set?(wall?1:0):m.lower;running=m.sprinting;notice=m.showUntil>Time.time?m.note:Msg.None;
            }
        }
        static Reading read;
        internal static bool CartView(Person p)=>p!=null&&ReferenceEquals(p,local)&&FieldView.Active&&read.joined&&
            (p.role==Job.Cannon?(read.set||read.lift>.804f):p.role==Job.Gunner&&read.set);
        static ushort sequence,ack;
        static byte edgeGroup;
        static float lastSample,lastSent,sendAt,lastToggle,warningUntil,opened,aim,kick,roll,stride,recover;
        static int oldShots,oldFired;
        static byte savedDye,laserChannel=1;
        internal static bool Emitting=>Active&&input.item==HandItem.Laser&&input.Has(B.Fire)&&!FieldView.Blocked;
        internal static V BeamDirection=>input.Turn*V.forward;
        static Msg warning;
        static bool latch,valid;
        static FootIntent input,prior;
        static V visual,lag,followRate,dismountOffset;
        static float viewHeight,viewLean,travel,stepLift,prevGround,shoulder,shoulderRate,aimRate;
        static float lastYaw,lastPitch,dismountWindow;
        static FieldArms view;
        internal static bool narrow,laserZoom;
        static float zoomBlend;
        internal static bool Handoff(FieldSignals.Marker m,out V offset,out Q orientation){
            offset=V.zero;orientation=Q.identity;
            return view!=null&&local!=null&&view.Handoff(m,out offset,out orientation);
        }
        static FieldHUD hud;
        internal static void Warn(Msg code){warning=code;warningUntil=Time.unscaledTime+1.42f;}
        static void StartView(Person p,FieldArms landing){
            StopView();
            view=landing;
            dismountWindow=landing!=null?.39f:.2f;
            if(view!=null)view.WalkFromLanding();
            read=default;read.Sample(p,null);narrow=laserZoom=false;zoomBlend=0;
            visual=read.ground.AsVector3();lag=followRate=dismountOffset=V.zero;
            viewHeight=FieldMotor.Height(read.knee,read.low);viewLean=read.lean;
            sequence=ack=0;edgeGroup=0;latch=true;valid=!AirNetwork.Client;
            lastSample=opened=Time.unscaledTime;
            oldShots=read.shots;oldFired=read.fired;
            lastToggle=opened;warningUntil=aim=kick=roll=stride=recover=sendAt=0;
            input=prior=new FootIntent{yaw=p.facing.eulerAngles.y,keys=read.low>.45f?B.Prone:read.knee>.5f?B.Kneel:0};
            lastYaw=input.yaw;lastPitch=input.pitch;prevGround=visual.y;
            travel=stepLift=shoulder=shoulderRate=aimRate=0;
            if(view==null)view=new FieldArms(p);
            hud=new FieldHUD(p);
        }
        internal static void ResumePassengerLook(Q turn,V eye){
            var angles=turn.eulerAngles;
            lastYaw=input.yaw=angles.y;
            lastPitch=input.pitch=Clamp(DeltaAngle(0,angles.x),-84,84);
            var right=Q.Euler(0,input.yaw,0)*V.right;
            var start=FieldMotor.Eye(read.ground.ToLocalPosition(),right,viewHeight,viewLean);
            dismountOffset=V.ClampMagnitude(eye-start,.24f);
        }
        internal static void RefreshHints(){
            if(Active&&hud!=null)hud.UpdateLabels(local);
        }
        static void StopView(){
            ResetLaserAssist();
            view?.Dispose();view=null;hud?.Dispose();hud=null;
        }
        static void ReadView(ref AirNetwork.Input p){
            ushort accepted=(ushort)p.H();
            if(valid&&(accepted==ack||unchecked((ushort)(accepted-ack))>32767))return;
            var r=new Reading{ground=new GlobalPosition(p.At()),velocity=p.Small(16),knee=p.Unit(),low=p.Unit(),lean=p.Delta(127),notice=(Msg)p.B()};
            int mode=p.B();r.wall=(mode&1)!=0;r.running=(mode&2)!=0;r.loading=(mode&4)!=0;r.set=(mode&8)!=0;r.joined=(mode&16)!=0;
            r.locked=(mode&64)!=0;r.tracking=(mode&128)!=0;
            r.reload=p.Unit();r.heat=p.Unit();r.lift=p.Unit();
            r.treatment=(mode&32)!=0?r.heat:-1;
            if(r.treatment>=0)r.heat=0;
            int feed=p.B();r.mag=feed&127;r.spent=(feed&128)!=0;
            r.total=p.H();r.shots=p.H();r.tubes=p.B();r.fired=p.H();
            if(r.tracking&&!r.set)r.tracked=AirNetwork.Entity<Unit>(p.U());else r.heading=p.F();
            r.lower=r.set?(r.wall?1:0):Clamp01(r.heading);
            if(!r.set)r.heading=0;
            if(!p.Done)return;
            if(!r.loading){
                if(r.reload>0&&r.tubes>0&&local!=null){
                    float until=Time.time+r.reload*Person.TubeCycle(local.launcher);
                    r.tubeUntil=valid&&r.fired==read.fired&&Abs(until-read.tubeUntil)<.08f?read.tubeUntil:until;
                }
                r.reload=0;
            }
            if(!valid){oldShots=r.shots;oldFired=r.fired;visual=r.ground.AsVector3();}
            read=r;valid=true;ack=accepted;lastSample=Time.unscaledTime;
        }
        static void Cycle(){
            if(Waiting||!Flight.action)return;
            var all=Flight.action.people;
            int n=all.Count,j=all.IndexOf(local);
            for(int group=0;group<2;group++)for(int k=1;k<=n;k++){
                var p=all[(j+k)%n];
                if(p==null||p==local||(group==0)!=(p.team==local.team)||!Eligible(p,local.team.faction)||!p.ReadyToDrive||p.directControlled||p.remoteOccupied)continue;
                if(Choose(p))return;
            }
            Warn(Msg.Unavailable);
        }
        static void Equip(HandItem item){
            if(item==HandItem.HandsFree)return;
            if(item==HandItem.Tube&&local.launcher==TubeRole.None){Warn(Msg.NoLauncher);return;}
            if(item==HandItem.Tube&&read.tubes<1){Warn(Msg.Empty);return;}
            if(item==HandItem.Cover&&local.role!=Job.Automatic){Warn(Msg.SupportOnly);return;}
            if(item==HandItem.Aid&&!FieldMedical.Medic(local)){Warn(Msg.NoKit);return;}
            if(read.loading||read.joined||item==input.item)return;
            if(item==HandItem.Laser){savedDye=input.color;input.color=laserChannel;}
            else if(input.item==HandItem.Laser)input.color=savedDye;
            latch=true;input.item=item;
        }
        static void Controls(float dt){
            input.axis=V.zero;input.keys&=B.Kneel|B.Prone;
            if(QuickWheel.Busy||FieldView.Blocked){CancelStand();latch=true;return;}
            if(Down(K.Night)&&NightVision.i&&!(GameManager.playerInput?.GetButtonDown("Night Vis")??false))NightVision.Toggle();
            if(Down(K.Crouch))input.keys=(input.keys&B.Kneel)!=0?0:B.Kneel;
            if(Down(K.Prone))input.keys=(input.keys&B.Prone)!=0?0:B.Prone;
            if(Down(K.Rifle))Equip(HandItem.Weapon);
            else if(Down(K.Launcher))Equip(HandItem.Tube);
            else if(Down(K.Laser))Equip(HandItem.Laser);
            else if(Down(K.Smoke))Equip(HandItem.Smoke);
            else if(Down(K.Infrared))Equip(HandItem.IR);
            else if(Down(K.Light))Equip(HandItem.Chem);
            else if(Down(K.Medical))Equip(HandItem.Aid);
            else if(Down(K.Cover))Equip(HandItem.Cover);
            if(input.item==HandItem.Laser&&Down(K.LaserCode))
                input.color=laserChannel=(byte)(1+laserChannel%4);
            if(Down(K.Colour)){
                if(input.item==HandItem.Tube&&local.launcher==TubeRole.Javelin)narrow=!narrow;
                else if(input.item==HandItem.Laser)laserZoom=!laserZoom;
                else if(input.item!=HandItem.Tube)input.color=(byte)((input.color+1)%5);
            }
            if(input.item!=HandItem.Laser&&Down(K.Deploy))input.keys|=B.Deploy;
            if(Down(K.Reload))input.keys|=B.Reload;
            if(Held(K.Sprint))input.keys|=B.Sprint;
            if(Held(K.Walk))input.keys|=B.Walk;
            if(Held(K.LeanLeft))input.keys|=B.Left;
            if(Held(K.LeanRight))input.keys|=B.Right;
            if(Held(K.Drag)&&input.item==HandItem.Aid)input.keys|=B.Drag;
            if(Held(K.Aim)&&input.item!=HandItem.Cover)input.keys|=B.Aim;
            if(!Held(K.Fire))latch=false;else if(!latch)input.keys|=B.Fire;
            input.axis=V.ClampMagnitude(new V((Held(K.Right)?1:0)-(Held(K.Left)?1:0),0,(Held(K.Forward)?1:0)-(Held(K.Back)?1:0)),1);
            var look=FieldView.LookDelta(Time.unscaledDeltaTime,Lerp(1,Zoom()/FieldView.fieldOfView.Value,aim));
            float dx=look.x,dy=look.y;
            input.yaw=Repeat(input.yaw+dx,360);
            input.pitch=Clamp(input.pitch+dy,-84,84);
            StandInput();
            if(read.set){
                input.yaw=read.heading+Clamp(DeltaAngle(read.heading,input.yaw),-65,65);
                input.pitch=Clamp(input.pitch,-59,24);
            }
        }
        static void Poll(float now,float dt,float clock){
            if(!QuickWheel.Busy&&!FieldView.Blocked&&Down(K.Exit)){Leave();return;}
            if(!QuickWheel.Busy&&!FieldView.Blocked&&Down(K.Next)&&clock-lastToggle>.28f){
                var previous=local;
                lastToggle=clock;Cycle();
                // A denied or pending switch must still process this soldier's trigger release.
                if(previous!=local)return;
            }
            Controls(dt);
            AssistLaser(dt);
            if(read.joined)input.item=HandItem.Weapon;
            if(input.item==HandItem.Cover&&FieldBarricade.Active(local)>=0){
                input.axis=V.zero;
                input.keys&=B.Kneel;
                latch=true;
            }
            if(!AirNetwork.Client){Find(Local)?.Apply(input,clock);return;}
            bool edge=prior.keys!=input.keys||prior.item!=input.item||prior.color!=input.color;
            // Idle heartbeats must not delay the first movement or stop.
            if(input.axis!=prior.axis||Abs(DeltaAngle(input.yaw,prior.yaw))>.01f||Abs(input.pitch-prior.pitch)>.01f)
                sendAt=Min(sendAt,lastSent+.048f);
            if(!edge&&clock<sendAt)return;
            bool still=input.keys==prior.keys&&input.axis==V.zero&&prior.axis==V.zero&&Abs(DeltaAngle(input.yaw,prior.yaw))<.013f&&
                Abs(input.pitch-prior.pitch)<.013f&&!input.Has(B.Fire|B.Drag);
            // Leave room for a missed aim sample before the .28s inactivity
            // guard. Idle players keep the slower heartbeat.
            lastSent=clock;sendAt=clock+(still?(input.Has(B.Aim)?.096f:.165f):.048f);prior=input;
            if(edge)edgeGroup=unchecked((byte)(edgeGroup+1));
            var w=wire.Begin(AirNetwork.Version);w.B((int)(edge?Code.Edge:Code.Input));w.U(ticket);
            w.H(unchecked(++sequence));w.B(edgeGroup);input.Encode(w);
            AirNetwork.SendField(w,edge);
        }
        static float Zoom(){
            switch(input.item){
                case HandItem.Tube:return local.launcher==TubeRole.Stinger?Min(FieldView.fieldOfView.Value,60f):Lerp(17,10,zoomBlend);
                case HandItem.Laser:return Lerp(17,6f,zoomBlend);
                case HandItem.Weapon:
                    float normal=FieldView.fieldOfView.Value;
                    if(FieldArms.Prism(local.rig.kit))return 2*Rad2Deg*Atan((local.role==Job.Gunner?.25f:.5f)*Tan(normal*(Deg2Rad*.5f)));
                    return Min(.78f*normal,local.role==Job.Marksman?23:49);
                default:return FieldView.fieldOfView.Value*.84f;
            }
        }
        internal static void Late(){
            if(local==null||!FieldView.Active||view==null){view?.RestOptic();return;}
            float clock=Time.unscaledTime,dt=Min(.06f,Time.deltaTime);
            if(!AirNetwork.Client){
                var d=Find(Local);
                if(d==null){view.RestOptic();return;}
                read.Sample(local,d.motor);
            }
            bool aimed=input.Has(B.Aim)&&(!read.joined||read.set)&&!read.loading&&!read.running&&!read.wall&&
                (input.item!=HandItem.Tube||view.TubeRaised&&read.tubes>0&&!read.TubeReload);
            bool mounted=input.item==HandItem.Laser&&FieldStand.Distance(local)>=0;
            if(mounted&&!FieldStand.IsRemote(local))aimed=false;
            // Keep the look axis immediate. Inertia is derived from angular
            // velocity, independent of the number of rendered frames per turn.
            float yawStep=DeltaAngle(lastYaw,input.yaw),pitchStep=input.pitch-lastPitch;
            float rate=1f/Max(dt*150f,.25f);
            V targetLag=new V(Clamp(yawStep*rate,-1.45f,1.45f),Clamp(pitchStep*rate,-1.32f,1.32f),0);
            if(FieldView.Blocked||Abs(yawStep)>26||Abs(pitchStep)>26)targetLag=V.zero;
            // Only the arms trail the turn. Two damped stages let a fast
            // change of direction pass through centre with continuous speed.
            float follow=1-Exp(-dt*30);
            followRate=V.LerpUnclamped(followRate,targetLag,follow);
            lag=V.LerpUnclamped(lag,followRate,follow);
            // Preserve shoulder velocity through short aim taps and reloads.
            // Only the stock and zoom ease in. Mouse pointing stays immediate.
            float goal=aimed?1:0;
            bool javelin=input.item==HandItem.Tube&&local.launcher==TubeRole.Javelin;
            zoomBlend=MoveTowards(zoomBlend,(javelin&&narrow||input.item==HandItem.Laser&&laserZoom)?1:0,dt*6.2f);
            float spring=javelin?(aimed?12.8f:16.2f):input.item==HandItem.Weapon&&local.role==Job.Marksman?(aimed?17f:22f):aimed?(local.rig.kit.heavy?23f:29f):34f;
            if(mounted)spring=aimed?15f:21f;
            float deltaAim=aim-goal,decay=Exp(-spring*dt);
            float momentum=aimRate+spring*deltaAim;
            aim=Clamp01(goal+(deltaAim+momentum*dt)*decay);
            aimRate=(aimRate-spring*momentum*dt)*decay;
            if(Abs(aim-goal)<.0005f&&Abs(aimRate)<.02f){aim=goal;aimRate=0;}
            float blend=aim;
            bool hit=read.shots!=oldShots||read.fired!=oldFired;
            bool rifle=input.item==HandItem.Weapon;
            bool heavyMount=rifle&&read.set&&local.role==Job.Cannon;
            float rateOfReturn=heavyMount?29f:rifle?44f:33f;
            float snap=0;
            if(hit){
                if(input.item==HandItem.Tube&&read.fired>oldFired&&Flight.action){
                    bool aa=local.launcher==TubeRole.Stinger;
                    Flight.action.sound?.Cue(aa?Noise.StingerNear:Noise.JavelinNear,null,local.point,aa?.49f:.52f,420,read.fired,true,true);
                }
                float bump=read.fired!=oldFired?3.4f:local.role==Job.Grenadier?2.3f:local.role==Job.Marksman?1.8f:heavyMount?1.83f:read.set?.49f:.76f;
                bump*=1-.26f*read.knee;
                // Put most of the stock movement on the firing frame, even
                // if that frame took longer than the initial kick. Integrate
                // the rest from that pose on the next frame. Tube launch
                // impulse, authoritative spread and pitch recovery stay intact.
                if(rifle)snap=bump;
                else shoulderRate=Min(260f,shoulderRate+bump*87f);
                roll=Sin(9.132f*read.shots+local.id)*bump;
                float limit=read.set?-59f:-84f;
                float delta=Min(bump*.37f,Max(0,input.pitch-limit));
                recover+=delta;input.pitch-=delta;
                oldShots=read.shots;oldFired=read.fired;
            }
            float settle=recover*(1-Exp(-9*dt));recover-=settle;input.pitch=Min(84,input.pitch+settle);
            lastYaw=input.yaw;lastPitch=input.pitch;
            float drag=Exp(-rateOfReturn*dt),speed=shoulderRate+rateOfReturn*shoulder;
            shoulder=(shoulder+speed*dt)*drag+snap*.82f;
            shoulderRate=Min(260f,(shoulderRate-rateOfReturn*speed*dt)*drag+snap*47f);
            kick=Min(4,shoulder);roll*=Exp(-13*dt);
            V target=read.ground.AsVector3();
            float height=FieldMotor.Height(read.knee,read.low);
            if(AirNetwork.Client){
                // Interpolate the camera only. Stance, collision, aim and shots remain authoritative.
                float blendPose=1-Exp(-dt*31);
                viewHeight=Lerp(viewHeight,height,blendPose);
                viewLean=Lerp(viewLean,read.lean,blendPose);
                if(Abs(viewLean-read.lean)<.0005f)viewLean=read.lean;
                float age=clock-lastSample;
                V delta=target+read.velocity*Min(.082f,age)-visual;
                if(delta.sqrMagnitude>1.21f)visual=target;
                else{
                    var change=delta*(1-Exp(-dt*25));
                    if(age<.082f)change+=read.velocity*dt*.51f;
                    float length=change.magnitude;
                    if(length>.00001f){
                        V at=new GlobalPosition(visual).ToLocalPosition()+V.up*viewHeight;
                        var axis=change/length;
                        float gap=FieldMotor.Clearance(local,at,at,.12f,axis,length);
                        visual+=axis*gap;
                    }
                }
            }else {visual=target;viewHeight=height;viewLean=read.lean;}
            // Ease out the last footfall when stopping. The camera rises
            // once per foot contact while the shoulders alternate each step.
            float pace=read.velocity.magnitude;
            // One continuous gait clock for the camera, stock, and hands.
            // Finish the current step on a stop, even if the sight or
            // magazine changed part way through that footfall.
            float previousSpeed=travel;
            travel=LerpUnclamped(travel,pace,1-Exp(-dt*(pace>travel?17:12)));
            float speedOnStep=.5f*(travel+previousSpeed);
            stride+=speedOnStep*dt*Lerp(3.24f,2.04f,InverseLerp(1.48f,5.45f,speedOnStep));
            if(stride>=PI*2)stride-=PI*2;
            float walk=SmoothStep(0,1,Clamp01(travel*.38f))*(1-blend*.84f)*(1-read.low*.62f);
            V ground=new GlobalPosition(visual).ToLocalPosition();
            var right=Q.Euler(0,input.yaw,0)*V.right;
            float lean=AirNetwork.Client?FieldMotor.Lean(local,ground,right,viewHeight,viewLean):read.lean;
            var rotation=Q.Euler(input.pitch+view.CarriageLook(in read,dt,input.pitch)-kick*.17f,input.yaw+roll*.12f,-lean*7.4f+roll*.16f+Sin(stride)*walk*.15f);
            V eye=FieldMotor.Eye(ground,right,viewHeight,lean);
            if(dismountOffset.sqrMagnitude>0){
                if(input.Has(B.Aim|B.Fire)||clock-opened>=dismountWindow)dismountOffset=V.zero;
                else eye+=dismountOffset*(1-SmoothStep(0,1,(clock-opened)/dismountWindow));
            }
            float rise=visual.y-prevGround;prevGround=visual.y;
            // Absorb a small step up below the tested eye height. Don't
            // carry a height offset through a teleport or a prone transition.
            stepLift=Abs(rise)>.32f||read.low>.1f?0:Clamp(stepLift+rise,0,.105f)*Exp(-dt*19);
            eye+=V.up*(Sin(stride*2)*.0054f*walk+Sin(Time.time*1.63f)*.0016f-stepLift);
            float fov=Lerp(FieldView.fieldOfView.Value,Zoom(),blend);
            fov=view.OuterFov(rifle,blend,FieldView.fieldOfView.Value,fov);
            if(mounted&&blend>=.84f){
                eye=FieldStand.Origin(local);
                rotation=input.Turn;
            }
            FieldStand.Lens(local,mounted&&blend>=.84f);
            FieldView.Pose(eye,rotation,fov);
            view.StepTraces(eye,rotation,fov,read.velocity);
            view.Update(eye,rotation,in read,input,dt,blend,walk,stride,kick,lag,hit);
            view.FinishShouldering(eye,rotation,dt,input,hit);
            view.DrawOptic(eye,rotation,blend);
            if(valid)hud.Update(local,in read,input,blend,clock,clock-opened,clock<warningUntil?warning:read.notice);
        }
    }
}
