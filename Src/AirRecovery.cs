using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    // An actual object from the casualty, first falling and then resting in
    // map space. The same magazine array follows the object through pickup.
    internal sealed partial class LostKit {
        internal static readonly V Fulcrum=new V(0,.033f,.192f);
        internal static readonly V SlungPoint=new V(.226f,.134f,-.236f);
        internal static readonly Q SlungAngle=Q.Euler(-76,-114,10);
        internal readonly Crew crew;
        internal readonly Gear gear;
        internal readonly Stores ammo;
        internal readonly Transform item;
        internal readonly bool primary,installed;
        internal GlobalPosition origin,at,spot;
        internal Q from,angle;
        internal float since,duration,next,assigned,action;
        internal Person carrier;
        internal V face;
        internal bool floor;
        internal LostKit(Crew group,Person p,bool weapon,bool mounted){
            crew=group;primary=weapon;installed=mounted;
            gear=p.rig.kit;ammo=p.stores;item=primary?gear.weapon:gear.stand;
            if(primary){gear.DetachWeapon();ammo.LoseHand();ammo.Hold(true);}
            origin=item.position.ToGlobalPosition();from=item.rotation;
            item.SetParent(Flight.action.transform,true);
            since=Time.time;
            next=since+.27f;
            if(installed){
                at=origin;angle=from;floor=true;
                if(!primary)AirObjects.Set(item,false);
                else {
                    // Keep the bore pivot on the raised post. Killing a gunner
                    // cannot instantaneously retract the extension.
                    angle=Q.RotateTowards(crew.heading,from,21);
                    at=(crew.pivot+V.up*crew.slide-angle*Fulcrum).ToGlobalPosition();
                    duration=.275f;
                    if(gear.moved){
                        gear.LockMag();AirObjects.Set(gear.mag,ammo.mounted>=0);
                    }
                }
                return;
            }
            var drop=item.position;
            // Let a falling pack separate to its worn side. Avoid passing
            // through a wall and keep the pickup clear of the downed body.
            // Lay the barrel outward. A rightward offset with the muzzle
            // aimed left passed through the casualty and buried the foregrip.
            V away=p.facing*(primary?new V(-.64f,0,.168f):new V(-.417f,0,0));
            if(!Physics.SphereCast(drop,.119f,away.normalized,out _,away.magnitude,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))drop+=away;
            if(!Transport.Support(drop+V.up*.12f,3000,out var hit,out var normal)||hit.y<=Datum.LocalSeaY){
                AirObjects.Set(item,false);return;
            }
            floor=true;
            var yaw=Q.LookRotation(p.direction);
            angle=Q.FromToRotation(V.up,normal)*yaw*(primary?Q.Euler(0,-82,-90):Q.Euler(86,7,0));
            at=(hit+normal*(primary?.132f:crew.cart?.185f:.082f)).ToGlobalPosition();
            duration=Clamp(Sqrt(Max(.025f,2*(drop.y-hit.y)/9.81f)),.18f,14.5f);
            AirObjects.Set(item,true);
        }
        internal void Cancel(float now){
            if(carrier!=null){carrier.collect=null;carrier.wantShoulder=false;}
            carrier=null;action=0;next=now+.75f;
        }
        bool Offer(float now){
            next=now+.57f;
            float best=36*36;
            if(crew.owner.guardPost||crew.owner.order==Instruction.Recall&&!installed)return false;
            foreach(var s in crew.owner.members){
                if(s==null||s.state!=State.Field||s.on||s.vaulting||s.crew!=null||s.collect!=null||s.health<=0||s.stores.changing||s.launcher!=TubeRole.None)continue;
                float cost=Flat(s.boots-at).sqrMagnitude;
                if(s.role==Job.Marksman)cost+=6;
                if(cost>=best||!Reachable(s,at,s.team.Pushing?12:36,1.45f))continue;
                var to=Flat(at-s.boots);
                V approach=to.sqrMagnitude>.008f?to.normalized:s.direction;
                // Approach a loose gun across the receiver, with the fore-end
                // on the support-hand side. An end-on approach leaves the
                // second grip out of reach even when the feet are on the mark.
                bool laidOut=primary&&!installed;
                if(laidOut){
                    var cross=V.Cross(V.up,angle*V.forward);
                    if(cross.sqrMagnitude>.5f)approach=cross.normalized;
                }
                // The closest point is sometimes on a curb or a seam between
                // two colliders. Walk round to a reachable side. Never pull an
                // item through the wall or relax the footing test.
                for(int n=0;n<(installed?1:12);n++){
                    float angle=(n%2==0?-1:1)*((n+1)/2)*30;
                    var pick=Q.AngleAxis(angle,V.up)*approach;
                    var target=installed?(primary?crew.firstFoot:crew.mateFoot):
                        laidOut?at-(pick*.351f+V.Cross(V.up,pick)*.116f):at-pick*.373f;
                    if(!Reachable(s,target,37,1.5f)||!GunStand.At(target.ToLocalPosition(),out var foot,out _))continue;
                    if(!installed&&(Abs(foot.y-at.ToLocalPosition().y)>.356f||
                        !TerrainFit.Free(foot,s,null,.64f)||
                        Physics.Linecast(foot+.495f*V.up,at.ToLocalPosition()+.125f*V.up,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)))continue;
                    best=cost;spot=foot.ToGlobalPosition();carrier=s;
                    face=installed?crew.heading*(primary?V.forward:new V(-.99f,0,.1f)):pick;
                    break;
                }
            }
            if(carrier==null)return false;
            carrier.collect=this;carrier.meeting=spot;carrier.Stow();
            assigned=now;
            return true;
        }
        internal void Update(float now){
            if(!item||!floor)return;
            if(crew.leftBehind&&installed){
                item.SetPositionAndRotation(at.ToLocalPosition(),angle);
                if(now<next||crew.owner.order==Instruction.Recall)return;
                var other=primary?crew.hand:crew.gun;
                if(other==null||other.state!=State.Field||Flat(other.boots-crew.center).sqrMagnitude>16)return;
                if(!Offer(now))return;
                crew.leftBehind=false;
                if(primary)other.extraKg+=Manifest.Load(crew.cart?Job.Loader:Job.Assistant)-98;
                crew.Change(CrewMode.Recover,now);
            }
            if(now-since<duration){
                float t=Clamp01((now-since)/duration);
                if(installed&&primary){
                    var turn=Q.Slerp(from,angle,Ease(t));
                    V start=origin.ToLocalPosition()+from*Fulcrum;
                    V end=at.ToLocalPosition()+angle*Fulcrum;
                    item.SetPositionAndRotation(V.Lerp(start,end,Ease(t))-turn*Fulcrum,turn);
                }else item.SetPositionAndRotation(V.Lerp(origin.ToLocalPosition(),at.ToLocalPosition(),t*t),Q.Slerp(from,angle,t));
                return;
            }
            if(carrier!=null&&(carrier.state!=State.Field||now-assigned>20||carrier.on))Cancel(now);
            if(action<=0)item.SetPositionAndRotation(at.ToLocalPosition(),angle);
            if(carrier==null&&now>=next)Offer(now);
        }
        internal void Pass(float now){
            Person p=carrier;
            p.collect=null;p.crew=crew;p.meeting=p.boots;
            Gear worn=p.rig.kit;
            if(primary){
                // Sling the previous weapon, retaining its remaining rounds.
                p.secondary=p.stores;
                p.simulation=null;p.Unwatch();
                p.extraKg+=Max(3,Manifest.Load(p.role)-95);
                worn.DetachWeapon();
                Transform old=worn.weapon;
                old.SetParent(worn.body,false);
                old.SetLocalPositionAndRotation(SlungPoint,SlungAngle);
                if(installed)p.gaze=angle*V.forward;
                worn.weapon=item;worn.mag=gear.mag;worn.cover=gear.cover;
                worn.sight=gear.sight;worn.feed=gear.feed;worn.grip=gear.grip;worn.muzzle=gear.muzzle;
                worn.key=gear.key;worn.job=p.role=gear.job;worn.slant=gear.slant;
                worn.heavy=true;worn.moved=gear.moved;
                p.stores=ammo;p.stores.Hold(false);
                item.SetParent(p.rig.Root,true);
                crew.gun=p;crew.lostGun=null;
            }else{
                p.extraKg+=Manifest.Load(crew.cart?Job.Loader:Job.Assistant)-98;
                item.SetParent(worn.body,false);
                item.SetLocalPositionAndRotation(GunStand.Shoulder(crew.cart),Q.identity);
                worn.stand=item;
                AirObjects.Set(item,!installed);
                crew.hand=p;crew.lostSupport=null;
            }
            carrier=null;
            crew.recoveries++;
            p.Foley(Noise.Lock,.31f);
            if(installed){
                p.CrewStep(spot,face,now,0);
                if(!crew.Missing&&!crew.leftBehind){
                    // Let the replacement settle and reassess before the idle
                    // timer can fold the weapon on the very next plan.
                    crew.gun.attending=Max(crew.gun.attending,now);
                    crew.Change(CrewMode.Set,now);
                    crew.depart=false;
                }
            }
        }
    }
    internal sealed partial class Crew {
        internal LostKit lostSupport,lostGun;
        internal int recoveries;
        internal bool leftBehind;
        internal bool Missing=>lostSupport!=null||lostGun!=null; 
        internal bool WaitAtRest=>mode==CrewMode.Recover;
        internal void Lost(Person member){
            if(gun!=member&&hand!=member)return;
            bool primary=gun==member;
            bool keep=stand!=null&&elapsed>.705f;
            if(keep){
                if(Walk)StopTow(Time.time);
                rolling=0;elapsed=opened=mount=grounded=1;
                height=cart?.741f:elevated?.808f:.754f;
                pivot=center.ToLocalPosition()+V.up*height;
                Change(CrewMode.Recover,Time.time);
            }else if(!Missing&&Busy)Change(CrewMode.Pack,Time.time);
            if(primary)lostGun=new LostKit(this,member,true,keep);
            else{
                lostSupport=new LostKit(this,member,false,keep);
                gun.stores.LoseHand();
            }
            member.crew=null;
        }
        internal void RescueKit(float now,float dt){
            lostGun?.Update(now);
            lostSupport?.Update(now);
            if(!WaitAtRest)return;
            if(now-since>3.72f&&lostGun?.carrier==null&&lostSupport?.carrier==null){
                // A lone survivor must still be able to move. Keep the
                // emplacement on the map in case another member catches up.
                mount=MoveTowards(mount,0,dt*1.89f);
                if(mount<=0){
                    leftBehind=true;
                    mode=CrewMode.Pack;
                    gun.Stow();hand?.Stow();
                    if(hand!=null&&hand.state==State.Field){
                        hand.extraKg-=Manifest.Load(cart?Job.Loader:Job.Assistant)-98;
                    }
                    return;
                }
            }
            pivot=center.ToLocalPosition()+V.up*height;
            if(gun.state==State.Field){
                if(lostSupport?.carrier!=null)mount=MoveTowards(mount,1,dt*1.51f);
                gun.CrewStep(firstFoot,heading*V.forward,now,dt);
            }
            if(hand.state==State.Field)hand.CrewStep(mateFoot,heading*new V(-.99f,0,.1f),now,dt);
        }
    }
    internal sealed partial class Person {
        internal LostKit collect;
        internal Stores secondary;
        internal float extraKg;
        void Collect(float now,float dt){
            LostKit k=collect;var to=Flat(k.spot-boots);
            float remain=to.magnitude;
            wantShoulder=false;
            if(remain>.165f&&k.action==0){
                Advance(to.normalized,Min(3.24f,remain*3.94f),dt);
                tuck=MoveTowards(tuck,0,dt*2);
            }else{
                pace=MoveTowards(pace,0,dt*7.4f);
                facing=Q.RotateTowards(facing,Q.LookRotation(k.face),dt*182);
                if(remain>.035f&&GunStand.At(point+V.ClampMagnitude(to,.81f*dt),out var at,out _))boots=at.ToGlobalPosition();
                if(V.Dot(direction,k.face)>.85f&&pace<.53f){
                    float prev=k.action;
                    k.action=Min(1,k.action+dt/(k.tube!=TubeRole.None?2.19f:k.primary?(k.installed?1.73f:2.11f):(k.installed?1.27f:1.83f)));
                    if(prev<.374f&&k.action>=.374f)Foley(Noise.Handle,.36f);
                }
                float low=k.primary?(k.crew.elevated?.82f:1f):.94f;
                tuck=MoveTowards(tuck,k.installed?Lerp(1,low,E(.65f,.98f,k.action)):1-E(.632f,.984f,k.action),dt*2.83f);
            }
            PoseWalk(now,dt,tuck,9*Sin(now+seed));
            if(k.action>=1){
                    if(k.tube!=TubeRole.None)k.AcceptTube(now);
                    else k.Pass(now);
                }
        }
        void RecoverPose(ref Posture p,float height){
            var k=collect;
            float t=k.action;if(t<=0)return;
            if(k.tube!=TubeRole.None){RecoverTube(ref p,height,k,t);return;}
            V root=point+V.up*height;Q inv=Q.Inverse(facing);
            float lean=E(.033f,.326f,t)*(1-E(.478f,.879f,t));
            p.nod+=lean*13;p.pitch+=lean*(k.installed?9:54);
            float take=E(.07f,.402f,t);
            p.secure=E(.001f,.242f,t);
            p.brace=take;p.release=E(.148f,.441f,t);
            if(k.primary){
                p.slingOut=E(.114f,.582f,t);
                p.brace=E(.063f,.386f,t);
                p.release=E(.218f,.458f,t);
            }
            V local=inv*(k.at.ToLocalPosition()-root);
            Q q=inv*k.angle;
            float lift=E(.408f,.96f,t);
            if(!k.installed){
                var torso=Q.Euler(p.pitch,p.twist,p.lean);
                V chest=new V(0,.101f,-.003f);
                V end=chest+torso*(k.primary?new V(.103f,.225f+.016f*p.stride,.251f):GunStand.Shoulder(k.crew.cart));
                Q target=k.primary?torso*Q.Euler(28.51f-p.motion*4+1.9f*Sin(p.time*1.88f)+p.stride*2,
                    -50.51f+p.stride*3+4*Sin(.7f*p.time),-15.37f+p.stride*1.7f):torso;
                local=V.Lerp(local,end,lift)+new V(k.primary?0:-.188f,.229f,.106f)*Sin(PI*lift);
                // Include a fixed intermediate cradle. Slerping directly to
                // the moving chest can reverse the shortest arc mid-lift.
                if(k.primary){
                    Q cradle=Q.Euler(12,-73,-42);
                    q=Q.Slerp(Q.Slerp(q,cradle,lift),Q.Slerp(cradle,target,lift),lift);
                }else q=Q.Slerp(q,target,lift);
                k.item.SetPositionAndRotation(root+facing*local,facing*q);
            }
            if(k.primary){
                if(k.installed){
                    float replace=E(.626f,.994f,t);
                    if(replace>0){
                        var post=inv*(k.crew.pivot-root);
                        SettleBehind(ref p,post,q,replace,0,k.crew,k.gear);
                        local-=p.shift;
                    }
                }
                p.leftGoal=local+q*k.gear.grip;p.rightGoal=local;
                p.leftFacing=p.rightFacing=q;
            }else{
                if(k.installed)local=inv*(k.crew.pivot-root);
                p.leftGoal=local+q*new V(.032f,-.111f,-.018f);
                p.rightGoal=local+q*new V(.082f,-.061f,.074f);
                float reach=k.installed?0:1-E(.437f,.652f,t);
                p.leftFacing=Q.Euler(22+37*reach,47,-6);p.rightFacing=Q.Euler(13+42*reach,-42,6);
                if(k.installed&&k.crew.lostGun==null){
                    float join=E(.44f,.985f,t);
                    if(join>0){
                        // Ease into the feeder's actual grip before the change of owner.
                        Posture seated=p;
                        CrewPose(ref seated,height,0,k.crew);
                        p.pitch=Lerp(p.pitch,seated.pitch,join);
                        p.twist=LerpAngle(p.twist,seated.twist,join);
                        p.nod=Lerp(p.nod,seated.nod,join);
                        p.leftGoal=V.Lerp(p.leftGoal,seated.leftGoal,join);
                        p.rightGoal=V.Lerp(p.rightGoal,seated.rightGoal,join);
                        p.leftFacing=Q.Slerp(p.leftFacing,seated.leftFacing,join);
                        p.rightFacing=Q.Slerp(p.rightFacing,seated.rightFacing,join);
                    }
                }else if(!k.installed){
                    p.rightGoal=V.Lerp(p.rightGoal,new V(.203f,.154f,.23f),E(.567f,.738f,t));
                    p.leftGoal=V.Lerp(p.leftGoal,new V(-.177f,.211f,.235f),E(.86f,.99f,t));
                    p.secure*=1-E(.721f,1,t);
                    p.release*=1-E(.712f,.925f,t);
                    p.brace*=1-E(.815f,1,t);
                }
            }
        }
    }
}
