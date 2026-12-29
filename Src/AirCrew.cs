using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal enum CrewMode:byte { Pack, Join, Open, Set, Fold, Hitch, Move, Unhitch, Recover }
    internal sealed partial class Crew {
        internal Team owner;
        // Deployment, mission placement and approach planning share both feet.
        internal static readonly V GunStation=new V(-.103f,0,-.488f);
        internal static readonly V HelperStation=new V(.72f,0,-.412f);
        internal static readonly V Spare=new V(-.187f,.025f,.136f);
        internal static readonly V LoaderGrip=new V(.073f,-.013f,.011f);
        internal Person gun;
        internal Person hand;
        internal readonly bool cart;
        internal V Fulcrum=>new V(cart?-.080f:0,.033f,.192f);
        internal GunStand stand;
        internal CrewMode mode;
        internal float mount,grasp,grounded,opened,low,height=.78f,rolling;
        internal float next,since,elapsed,slide;
        internal bool elevated,depart;
        internal int deployments,folds,hikes;
        internal float meters;
        float crossingAt,blocked=-1,through=1;
        internal GlobalPosition center,firstFoot,mateFoot,destination;
        internal Q baseYaw,heading;
        internal V pivot,barL,barR,sweep;
        internal Q swing;
        internal bool Live=>gun!=null&&gun.state==State.Field&&hand!=null&&hand.state==State.Field&&
            !FieldMedical.Busy(gun)&&!FieldMedical.Busy(hand);
        internal bool Busy=>mode!=CrewMode.Pack;
        internal bool CanFire=>mode==CrewMode.Set&&mount>.999f;
        internal bool Walk=>mode==CrewMode.Move||mode==CrewMode.Hitch||mode==CrewMode.Unhitch;
        internal bool Feeding=>Live&&CanFire&&gun.stores.changing&&gun.stores.partner;
        internal bool Anchored=>mode==CrewMode.Set||mode==CrewMode.Open||mode==CrewMode.Fold;
        internal Crew(Team owner,Person gun,Person mate){
            this.owner=owner;this.gun=gun;hand=mate;
            cart=gun.role==Job.Cannon;
            gun.crew=mate.crew=this;
        }
        internal bool Deploy(V spot,V dir,bool high,float now){
            if(Busy||Missing||now<next||!Live||hand.directControlled||dir.sqrMagnitude<.01f||hand.stores.changing)return false;
            if(!GunStand.At(spot,out V lower,out _))return false;
            var yaw=Q.LookRotation(Flat(dir).normalized);
            V left=lower+yaw*GunStation;
            V right=lower+yaw*HelperStation;
            if(!GunStand.At(left,out left,out _)||!GunStand.At(right,out right,out _))return false;
            if(Abs(left.y-right.y)>.172f)return false;
            if(stand==null){
                stand=new GunStand(cart,Flight.action.transform);
                AirObjects.Set(stand.head,false);
            }
            if(!stand.Probe(lower,yaw))return false;
            heading=baseYaw=yaw;center=lower.ToGlobalPosition();
            firstFoot=left.ToGlobalPosition();mateFoot=right.ToGlobalPosition();
            elevated=high;
            height=cart?.741f:high?.808f:.754f;
            pivot=lower+V.up*height;
            depart=false;
            joinLeft=NearFoot(gun,firstFoot);joinRight=NearFoot(hand,mateFoot);
            joinStalls=0;joinCheck=now+.56f;
            Change(CrewMode.Join,now);
            return true;
        }
        internal void Change(CrewMode step,float now){
            mode=step;since=now;
            if(step==CrewMode.Set)gun.attending=now;
            if(step==CrewMode.Move){crossingAt=blocked=-1;through=1;}
            if(step==CrewMode.Pack){
                depart=false;elapsed=slide=0;next=now+1.22f;
                gun.Stow();hand?.Stow();
                if(stand!=null)AirObjects.Set(stand.head,false);
                if(hand!=null)AirObjects.Set(hand.rig.kit.stand,true);
                if(gun.stores.changing)gun.stores.LoseHand();
            }
        }
        internal void Finish(float now){
            if(mode==CrewMode.Pack||mode==CrewMode.Fold||mode==CrewMode.Recover)return;
            depart=true;
            if(mode==CrewMode.Join){Change(CrewMode.Pack,now);return;}
            if(Walk){
                if(mode==CrewMode.Move)StopTow(now);
                if(mode==CrewMode.Hitch)Change(CrewMode.Unhitch,now);
                return;
            }
            if(gun.stores.changing)return;
            Change(CrewMode.Fold,now);hand.Foley(Noise.Fold,.44f,48);
        }
        internal bool Toward(V to,float now){
            if(!cart||mode!=CrewMode.Set||!Live||gun.stores.changing||depart)return false;
            V offset=to-center.ToLocalPosition();
            if(Flat(offset).sqrMagnitude<8||Abs(offset.y)>Flat(offset).magnitude*.24f)return false;
            V route=Flat(offset).normalized;
            if(V.Dot(baseYaw*V.forward,route)<-.05f)return false;
            destination=to.ToGlobalPosition();
            Change(CrewMode.Hitch,now);
            hand.Foley(Noise.Pin,.38f,34);
            return true;
        }
        internal void StopTow(float now){
            Change(CrewMode.Unhitch,now);
            baseYaw=heading;
            V c=center.ToLocalPosition();
            firstFoot=(c+heading*GunStation).ToGlobalPosition();
            mateFoot=(c+heading*HelperStation).ToGlobalPosition();
        }
        internal void Unattended(float now){
            if(!Busy)return;
            if(hand==null||hand.state==State.Gone){
                // Save the kit where it was left. A survivor can recover it.
                if(stand!=null&&elapsed<.535f){
                    V where=hand!=null?hand.point:gun.point;
                    if(GunStand.At(where,out var down,out _))where=down;
                    center=where.ToGlobalPosition();
                }
                if(hand!=null){hand.crew=null;hand=null;}
                if(mode!=CrewMode.Recover){
                    gun.Stow();gun.stores.LoseHand();
                    Change(CrewMode.Recover,now);
                }
                return;
            }
            if(gun.state==State.Gone){Change(CrewMode.Pack,now);return;}
            if(!Live)Change(CrewMode.Pack,now);
        }
        // While the stand is packed, both people must actually be making
        // headway. A post that was clear when chosen can be blocked by a
        // corner, a vehicle, or a teammate who just settled into cover.
        float joinCheck,joinLeft,joinRight;
        int joinStalls;
        bool BlockedJoin(float now){
            if(now<joinCheck)return false;
            joinCheck=now+.41f;
            float a=NearFoot(gun,firstFoot),b=NearFoot(hand,mateFoot);
            bool stalled=a>.036f&&a>=joinLeft-.024f||b>.036f&&b>=joinRight-.024f;
            joinLeft=a;joinRight=b;
            joinStalls=stalled?joinStalls+1:0;
            return joinStalls>=2;
        }
        static float NearFoot(Person s,GlobalPosition p)=>Flat(p-s.boots).sqrMagnitude;
        bool Near=>NearFoot(gun,firstFoot)<.021f&&NearFoot(hand,mateFoot)<.026f;
        internal void Think(float now,float dt){
            if(Missing){RescueKit(now,dt);if(WaitAtRest)return;}
            if(!Busy)return;
            if(!Live){Unattended(now);return;}
            if(mode==CrewMode.Recover)return;
            if(depart&&!gun.stores.changing)Finish(now);
            if(!Busy)return;
            if(mode==CrewMode.Join){
                if(Near&&gun.pace<.4f&&hand.pace<.38f&&!gun.stores.changing&&V.Dot(gun.direction,gun.prefer)>.88f&&V.Dot(hand.direction,hand.prefer)>.8f){
                    if(owner.WaitForShot(now))return;
                    Change(CrewMode.Open,now);hand.Foley(Noise.Handle,.37f);
                }else if(now-since>13f||BlockedJoin(now)){Change(CrewMode.Pack,now);return;}
            }
            if(mode==CrewMode.Open||mode==CrewMode.Fold){
                float last=elapsed;
                elapsed=Clamp01(elapsed+dt*(mode==CrewMode.Open?1f:-1.19f)/(cart?2.83f:2.212f));
                if(last<.36f&&elapsed>=.36f||last>.36f&&elapsed<=.36f)
                    hand.Foley(cart?Noise.CarriageOpen:Noise.StandOpen,.42f,42);
                if(last<.685f&&elapsed>=.685f)
                    hand.Foley(cart?Noise.CarriageSet:Noise.StandSet,.467f,38);
                if(last<.899f&&elapsed>=.899f||last>.899f&&elapsed<=.899f)gun.Foley(Noise.Lock,.424f,27);
                if(mode==CrewMode.Open&&elapsed>=1){Change(CrewMode.Set,now);deployments++;}
                if(mode==CrewMode.Fold&&elapsed<=0){folds++;Change(CrewMode.Pack,now);return;}
            }
            if(Walk)Tow(now,dt);
            low=MoveTowards(low,elevated?0:1,dt*1.65f);
            float target=cart?Lerp(.741f,.522f,rolling):Lerp(.808f,.754f,low);
            height=MoveTowards(height,target,dt*.49f);
            pivot=center.ToLocalPosition()+V.up*height;
            // The cart stays compact until it is clear of the loader's left
            // side. The gun comes down onto the locked carriage from above.
            mount=E(cart?.785f:.622f,.959f,elapsed);
            grasp=E(.027f,.243f,elapsed);
            opened=cart?E(.46f,.78f,elapsed):E(.216f,.786f,elapsed);
            grounded=E(.374f,.772f,elapsed);
            var drag=Walk?E(0,.87f,rolling):0;
            V dir=heading*V.forward;
            V face=V.Slerp(heading*new V(-.99f,0,.10f),dir,drag);
            gun.CrewStep(firstFoot,dir,now,dt);
            hand.CrewStep(mateFoot,face,now,dt);
        }
        // Preserve the two-person tow formation. Reserve a moving corridor in
        // the existing spatial index and let a walker step out before rolling.
        void ClearCrossing(V course,float now){
            crossingAt=now+.114f;through=1;
            V cross=new V(course.z,0,-course.x);
            var near=Flight.action.space.Near(center,4.21f);
            while(near.Take(out var s)){
                if(s==gun||s==hand||s.state!=State.Field||s.on)continue;
                V delta=s.sample-center;
                if(Abs(delta.y)>1)continue;
                float forward=V.Dot(course,delta);
                if(forward<-.55f||forward>4.18f)continue;
                float across=V.Dot(cross,delta);
                if(Abs(across)>1.53f)continue;
                if(Abs(across)<1.18f)through=Min(through,E(1.87f,3.14f,forward));
                if(s.stationKeeping||s.Shifting(now)||s.RaisingOrder||s.collect!=null||s.vaulting||s.Sheltered||s.stores.changing)continue;
                float side=Abs(across)>.12f?Sign(across):(s.id%2==0?1:-1);
                V mark=s.point+cross*side*(2.21f-Abs(across));
                if(Footing.Leg(s.point,mark,out var step,.28f)&&TerrainFit.Free(step,s,null,.88f)){
                    s.meeting=step.ToGlobalPosition();s.seekUntil=now+2.2f;
                    s.advancing=true;s.marchSpeed=2.49f;
                }
            }
        }
        void Tow(float now,float dt){
            float delta=0,rotation=0;
            if(mode==CrewMode.Hitch){
                if(rolling>.802f&&!Near&&now-since<3.35f)return;
                rolling=Min(1,rolling+dt*.453f);
                if(rolling>=1&&Near){Change(CrewMode.Move,now);hikes++;}
                else if(now-since>4.45f){depart=true;StopTow(now);}
            }else if(mode==CrewMode.Unhitch){
                if(rolling<.159f&&!Near&&now-since<3.9f)return;
                rolling=Max(0,rolling-dt*.416f);
                if(rolling==0&&Near){
                    Change(CrewMode.Set,now);gun.Foley(Noise.Lock,.45f);
                    return;
                }else if(now-since>4.74f){
                    rolling=0;depart=true;Change(CrewMode.Set,now);return;
                }
            }else{
                V to=Flat(destination-center);float distance=to.magnitude;
                if(distance<.13f||now-since>60){StopTow(now);return;}
                V prior=heading*V.forward;
                Q newer=Q.RotateTowards(heading,Q.LookRotation(to),dt*35);
                rotation=V.SignedAngle(prior,newer*V.forward,V.up);
                float lag=Max(NearFoot(gun,firstFoot),NearFoot(hand,mateFoot));
                float march=Min(1.71f,distance*2.11f)*E(0,.46f,now-since)*(1-E(.01f,.061f,lag));
                if(now>=crossingAt)ClearCrossing(newer*V.forward,now);
                if(through<.06f){
                    if(blocked<0)blocked=now;
                    if(now-blocked>3.1f){depart=true;StopTow(now);return;}
                }else blocked=-1;
                delta=march*dt*through;
                V p=center.ToLocalPosition()+newer*V.forward*delta;
                if(!GunStand.At(p,out var floor,out _)||Abs(p.y-floor.y)>.11f||!stand.Probe(floor,newer)){
                    depart=true;StopTow(now);return;
                }
                meters+=delta;center=floor.ToGlobalPosition();heading=newer;
                int turn=FloorToInt(meters*1.4f);
                if(turn>FloorToInt((meters-delta)*1.4f))hand.Foley(Noise.Ratchet,.213f,23);
                stand.Roll(delta,rotation);
            }
            float u=E(.168f,.796f,rolling);
            // Begin and end outside the footprint of the wheels, trading places
            // only while the folding legs are clear of the ground.
            float bend=Sin(PI*u);
            V a=V.Lerp(GunStation,new V(-.459f,0,.736f),u);
            V b=V.Lerp(HelperStation,new V(.459f,0,.736f),u);
            a.x-=bend*.398f;b.x+=bend*.159f;
            firstFoot=center+heading*a;
            mateFoot=center+heading*b;
        }
        internal void Show(){
            if((mode==CrewMode.Pack&&!leftBehind)||stand==null)return;
            stand.GunView(gun);
            // Locate the planted stand from its footing, even during the first frame with a new loader.
            if(mode==CrewMode.Recover||leftBehind||mode==CrewMode.Set){
                AirObjects.Set(stand.head,true);
                stand.Pose(center.ToLocalPosition()+V.up*(elapsed<.535f?.55f:height),heading,height,opened,0,V.zero,V.zero,slide);
                return;
            }
            if(!Live)return;
            bool linked=elapsed>.165f;
            AirObjects.Set(stand.head,linked);
            AirObjects.Set(hand.rig.kit.stand,!linked);
            if(!linked)return;
            var root=hand.rig.Root;
            V posed=root.TransformPoint(sweep);
            Q facing=root.rotation*swing;
            barL=gun.rig.Root.TransformPoint(new V(.245f,.056f,-.165f));
            barR=hand.rig.Root.TransformPoint(new V(-.245f,.056f,-.165f));
            stand.Pose(posed,facing,height,opened,rolling,barL,barR,slide);
        }
    }
    internal sealed partial class Team {
        internal Crew pair;
        // The ground specialist can be in the other four-man element. Keep
        // the link to the actual soldier, never to an index in a global list.
        internal Person sectionAT;
        internal void PairSection(Team partner){
            if(partner==null||partner.faction!=faction)return;
            sectionPeer=partner;partner.sectionPeer=this;
            if(sectionAT==null)sectionAT=partner.sectionAT;
            else if(partner.sectionAT==null)partner.sectionAT=sectionAT;
        }
        internal bool HasSupport(float now){
            var p=sectionAT;
            return p!=null&&!FieldMedical.Busy(p)&&p.state==State.Field&&!p.on&&!p.vaulting&&p.body&&!p.body.disabled&&
                p.remainingTubes>0&&now>=p.readyAgain&&!p.stores.changing&&p.collect==null&&
                p.team.order!=Instruction.Ride&&p.team.order!=Instruction.Recall&&
                (p.team==this||pair!=null&&(p.boots-pair.gun.boots).sqrMagnitude<=38*38);
        }
        internal bool WaitForShot(float now){
            var p=sectionAT;
            // A reservation means range, sight, allies and the rear path have
            // already passed. Give one raise + settle time, not a reload cycle.
            return p!=null&&p.selectedTube!=null&&p.blockedSince<0&&now-p.postureAt<3.45f&&
                HasSupport(now)&&(alarm>now||p.team.alarm>now||p.selectedTube.armed);
        }
        internal void CrewUp(){
            Person gun=null,holder=null;
            foreach(var s in members){
                if(s==null)continue;
                if(s.launcher==TubeRole.Javelin)sectionAT=s;
                if(s.role==Job.Cannon||s.role==Job.Gunner)gun=s;
                if(s.role==Job.Loader||s.role==Job.Assistant)holder=s;
            }
            if(gun!=null&&holder!=null)pair=new Crew(this,gun,holder);
            FieldMedical.Assign(this);
        }
    }
    internal sealed partial class Person {
        internal Crew crew;
        internal bool stationKeeping;
        internal V prefer;
        internal void Stow(){
            if(stationKeeping){
                checkWalk=0;
                advancing=regaining=false;
                if(!Shifting(Time.time))meeting=boots;
            }
            stationKeeping=false;wantShoulder=false;
        }
        internal void CrewStep(GlobalPosition at,V ahead,float now,float dt){
            stationKeeping=true;advancing=false;prefer=ahead;meeting=at;
        }
    }
}
