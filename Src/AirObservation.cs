using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // The world index answers proximity queries only. Teams build separate
    // memories by checking real eye lines. An entry here is never a lock.
    internal sealed class Candidate {
        internal readonly Unit unit;
        internal readonly Person dismount;
        internal Candidate(Unit u,Person foot){
            unit=u;dismount=foot;armed=true;
        }
        internal float heardAir=-1f,heardPressure=-1f;
        internal readonly int tier;
        internal readonly bool armed,equipment,ordnance,helicopter;
        internal FactionHQ checkedSide;
        internal float protectedAt=-1;
        internal bool risk;
        internal readonly float lift;
        internal bool flying;
        internal FactionHQ side;
        internal GlobalPosition location;
        internal V movement;
        internal Candidate next;
        internal int x,z,version,assigned,crews;
        internal float preferCartUntil,cartOnBearing;
        internal Person reserved,settingCannon;
        internal Missile inbound;
        internal float until;
        internal bool Covered(Person request,float now){
            if(inbound&&inbound.gameObject.activeInHierarchy&&!inbound.disabled&&now<until)return true;
            return reserved!=null&&reserved!=request&&reserved.state==State.Field&&reserved.selectedTube==this&&now<until;
        }
        internal float sinceFire=-50,busyUntil;
        internal sealed class Mount {
            internal readonly Transform pose;
            internal Mount(Building u){
                Component c=u.GetComponentInChildren<Turret>(true);
                if(!c)c=u.GetComponentInChildren<Gun>(true);
                if(!c)c=u.GetComponentInChildren<MissileLauncher>(true);
                if(c)pose=c.transform;
            }
        }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Building,Mount> mounts=new System.Runtime.CompilerServices.ConditionalWeakTable<Building,Mount>();
        static Mount Discover(Building u)=>new Mount(u);
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Building,Mount>.CreateValueCallback inspect=Discover;
        internal static Transform Weapon(Building u)=>mounts.GetValue(u,inspect).pose;
        readonly Transform mount;
        internal Candidate(Unit u){
            unit=u;
            tier=RoundToInt(u.definition.armorTier);
            if(u is Aircraft){
                var key=u.definition.jsonKey;
                helicopter=key=="UtilityHelo1"||key=="AttackHelo1"||key==LittleOwl.Key;
            }
            equipment=u is Building;
            ordnance=u.definition.jsonKey=="Truck2-M"||u.definition.jsonKey=="HLT-M";
            if(u is Building structure)mount=Weapon(structure);
            armed=equipment?mount!=null:u is Aircraft||u.GetComponentInChildren<Turret>(true)!=null||
                u.GetComponentInChildren<Gun>(true)!=null;
            lift=equipment?Clamp(u.definition.height*.45f,.55f,3.3f):Clamp(u.definition.height*.128f,.105f,.62f);
        }
        internal V Point(){
            if(dismount!=null)return dismount.boots.ToLocalPosition()+dismount.ContactOffset;
            if(mount&&mount.position.y>unit.transform.position.y+lift)return mount.position;
            if(unit is Aircraft&&unit.rb)return unit.rb.worldCenterOfMass;
            return unit.transform.position+unit.transform.up*lift;
        }
        internal bool Emplacement(Team team,float now)=>equipment&&armed;
        internal bool Valid(FactionHQ hq)=>(dismount==null||dismount.capturing&&dismount.state==State.Field&&
            !dismount.on&&dismount.body==unit)&&unit&&!unit.disabled&&side&&side!=hq&&unit.NetworkHQ==side&&
            (dismount!=null?unit.gameObject.activeInHierarchy:unit.isActiveAndEnabled);
        // These two native carriers can cause secondary explosions even
        // after ordinary penetrating damage. Check friendly space per
        // observed truck, not per rifle. No inventory or damage reads.
        internal bool Endangers(FactionHQ friends,float now){
            if(!ordnance)return false;
            if(friends==checkedSide&&now<protectedAt)return risk;
            checkedSide=friends;protectedAt=now+.167f;
            var units=UnitRegistry.allUnits;
            var pos=Point();
            for(int i=0;i<units.Count;i++){
                var u=units[i];
                if(!(u is GroundVehicle||u is Container||u is Aircraft)||!u||u.disabled||u.NetworkHQ!=friends)continue;
                if((u.transform.position-pos).sqrMagnitude<226*226)return risk=true;
            }
            return risk=false;
        }
        internal int Limit=>dismount!=null?2:flying?3:armed?4:3;
    }
    internal sealed class Surroundings {
        const float side=384;
        readonly Dictionary<Unit,Candidate> known=new Dictionary<Unit,Candidate>(256);
        readonly List<Candidate> sky=new List<Candidate>(24);
        internal IReadOnlyList<Candidate> AirborneUnits=>sky;
        readonly List<Unit> stale=new List<Unit>();
        readonly Candidate[] map=new Candidate[2048];
        static int Code(int x,int z)=>unchecked((x*73856093^z*19349663)&2047);
        internal float next;
        internal int version,scans,seen,eyes,actions;
        internal Candidate For(Unit u)=>u&&known.TryGetValue(u,out var entry)?entry:null;
        internal void Sample(float now){
            if(now<next)return;
            next=now+.179f;
            version++;seen=0;sky.Clear();
            Array.Clear(map,0,map.Length);
            var units=UnitRegistry.allUnits;
            for(int i=0;i<units.Count;i++){
                var u=units[i];
                if(!(u is GroundVehicle||u is Aircraft||u is Building||u is Ship)||!u||u.disabled||!u.definition||!u.isActiveAndEnabled)continue;
                if(u is Ship&&!Sentry.CanEngage(u))continue;
                var hq=u.NetworkHQ;
                if(!hq||!hq.faction||FactionHelper.EmptyOrNoFactionOrNeutral(hq.faction.factionName))continue;
                if(!known.TryGetValue(u,out var e))known.Add(u,e=new Candidate(u));
                if(e.version==version)continue;
                e.version=version;
                if(e.equipment&&!e.armed)continue;
                e.side=hq;e.flying=AirWatch.Airborne(u);
                if(e.flying)sky.Add(e);
                e.location=e.Point().ToGlobalPosition();
                e.movement=u.rb?u.rb.linearVelocity:V.zero;
                e.x=FloorToInt(e.location.x/side);e.z=FloorToInt(e.location.z/side);
                var k=Code(e.x,e.z);
                e.next=map[k];map[k]=e;seen++;
            }
            Flight.action?.IndexOpposition(this);
            if((version&31)==0){
                foreach(var pair in known)if(version-pair.Value.version>4)stale.Add(pair.Key);
                foreach(var key in stale)known.Remove(key);
                stale.Clear();
            }
        }
        internal void IndexFoot(Container body,Person p){
            if(!known.TryGetValue(body,out var e)||e.dismount!=p)known[body]=e=new Candidate(body,p);
            if(e.version==version)return;
            e.version=version;e.side=p.team.faction;
            e.location=p.boots+p.ContactOffset;
            e.movement=p.travelDir*p.pace;
            e.x=FloorToInt(e.location.x/side);e.z=FloorToInt(e.location.z/side);
            int k=Code(e.x,e.z);
            e.next=map[k];map[k]=e;seen++;
        }
        internal void Scan(Team g,GlobalPosition origin,float range,float now){
            int x0=FloorToInt((origin.x-range)/side),x1=FloorToInt((origin.x+range)/side);
            int z0=FloorToInt((origin.z-range)/side),z1=FloorToInt((origin.z+range)/side);
            for(int x=x0;x<=x1;x++)for(int z=z0;z<=z1;z++){
                for(var e=map[Code(x,z)];e!=null;e=e.next){
                    if(e.x!=x||e.z!=z||e.side==g.faction)continue;
                    V d=e.location-origin;float distance=d.sqrMagnitude;
                    if(distance>=range*range||e.dismount!=null&&distance>425*425||!e.Valid(g.faction))continue;
                    if(e.tier>=5&&!g.hasAt&&now-e.sinceFire>1.5f&&distance>220*220)continue;
                    if(e.unit is Ship&&!g.hasAt)continue;
                    float rank=distance*(e.armed?.64f:1);
                    if(now-e.sinceFire<1.95f)rank*=.55f;
                    if(g.incoming==e&&g.alarm>now)rank*=.04f;
                    if(e.unit==g.goal.target)rank=g.goal.directFire?0:rank*.26f;
                    g.Approach(e,rank);
                }
            }
            // The shared list avoids sweeping hundreds of empty bins per
            // observer. Only sample distant airborne tracks for an AA team.
            if(g.hasSky)for(int i=0;i<sky.Count;i++){
                var e=sky[i];
                if(e.side==g.faction)continue;
                V d=e.location-origin;float d2=d.sqrMagnitude;
                if(d2<range*range||d2>AirArc.Radius*AirArc.Radius||!e.Valid(g.faction))continue;
                if(!g.faction.IsTargetPositionAccurate(e.unit,75))continue;
                g.Approach(e,g.goal.directFire&&e.unit==g.goal.target?0:d2*(e.unit==g.goal.target||g.incoming==e?.005f:.035f));
            }
            scans++;
        }
    }
    internal sealed class Contact {
        internal Candidate source;
        internal GlobalPosition last;
        internal V speed;
        internal float updated=-100,first,confidence,seenSince;
        internal int views;
        internal float followUntil=-1;
        internal void See(Candidate c,float now,float dist,Person observer){
            float age=now-updated;
            if(source!=c||age>2.95f){
                followUntil=-1;
                speed=V.zero;confidence=0;views=0;first=seenSince=now;
            }else if(age>.68f)seenSince=now;
            else if(age>.039f){
                V moving=(c.location-last)/age;
                if(moving.sqrMagnitude<220*220)speed=V.Lerp(speed,moving,.31f);
            }
            source=c;last=c.location;updated=now;views++;
            // Observation takes time. Do not copy the target's future course.
            speed=V.Lerp(speed,c.movement,views==1?.39f:.52f);
            confidence=Min(1,confidence+.33f+.11f*Person.E(730,62,dist)+(observer.role==Job.Scout?.141f:0));
        }
    }
    internal sealed partial class Flight {
        internal readonly Surroundings world=new Surroundings();
        readonly Dictionary<Container,Person> outboard=new Dictionary<Container,Person>(384);
        // Only deployed actors owned by this mod can be contacts. Do not
        // scan cargo, reserves, dead bodies or passengers. The common case
        // with a single side on foot adds no contacts to the sensor grid.
        internal void IndexOpposition(Surroundings view){
            if(outboard.Count<2)return;
            FactionHQ first=null;
            bool opposed=false;
            foreach(var p in outboard.Values){
                if(!p.capturing||p.state!=State.Field||p.on||p.team==null)continue;
                if(ReferenceEquals(first,null))first=p.team.faction;
                else if(!ReferenceEquals(first,p.team.faction)){opposed=true;break;}
            }
            if(!opposed)return;
            // Field proxies keep their native Container behaviour asleep. Their
            // live actor, collider and team own visibility while they are on foot.
            foreach(var pair in outboard){
                var p=pair.Value;
                if(!p.capturing||p.state!=State.Field||p.on||p.team==null||!p.team.faction||
                    !pair.Key||pair.Key.disabled||pair.Key.NetworkHQ!=p.team.faction||!pair.Key.gameObject.activeInHierarchy)continue;
                view.IndexFoot(pair.Key,p);
            }
        }
        internal static void AddBody(Person s)=>action.outboard[s.body]=s;
        internal static void RemoveBody(Person s){if(action&&!ReferenceEquals(s.body,null))action.outboard.Remove(s.body);}
        internal static bool Threat(Container body,Unit origin,float harm){
            if(!action||!action.outboard.TryGetValue(body,out var s))return false;
            if(s.state==State.Gone||s.on)return true;
            if(harm>0)s.health=Max(0,s.health-harm*.01f);
            if(!origin||origin.NetworkHQ==s.team.faction)return true;
            float now=Time.time;
            if(harm>0&&s.health>.06f&&s.capturing)action.sound?.Offer(s,Report.Hit,now);
            var c=action.world.For(origin);
            if(c!=null)c.sinceFire=now;
            if(!s.capturing||harm<=0&&now<s.heard+.183f)return true;
            s.heard=now;
            V approach=origin.transform.position-body.transform.position;
            var around=action.space.Near(s.boots,harm>0?16:7);
            while(around.Take(out var p)){
                if(p.team.faction!=s.team.faction)continue;
                float d=(p.sample-s.boots).sqrMagnitude;
                if(d>(harm>0?256:49))continue;
                float strength=(p==s?1:.51f)*(harm>0?1:.62f);
                p.Suppress(now,strength,approach,p==s,d);
                p.team.Alert(c,now);
            }
            return true;
        }
        internal bool activeGround;
        void Direct(float now){
            if(!activeGround)return;
            world.Sample(now);
            for(int i=0;i<groups.Count;i++){
                var team=groups[i];
                if(now>=team.nextPlan)team.Plan(world,now);
            }
        }
    }
    internal sealed partial class Team {
        internal Person chief;
        internal int count,decisions,looks,moves,saw,changes;
        internal float alarm;
        internal Candidate incoming;
        internal GlobalPosition center;
        internal readonly Contact[] memory={new Contact(),new Contact(),new Contact(),new Contact(),new Contact(),new Contact(),new Contact(),new Contact()};
        readonly Candidate[] sample=new Candidate[12];
        readonly float[] scores=new float[12];
        int found,cycle,infCount;
        int frontScan,rearScan;
        Candidate rifleCheck;
        Person rifleEye;
        internal bool hasSky,hasAt;
        internal int close;
        internal void Approach(Candidate c,float rank){
            // Use one rotating sight check on a target a spare rifle could
            // engage even when all twelve closest contacts are structures.
            if(rifleEye!=null&&c.dismount!=null&&c.assigned<c.Limit){
                if(infCount==0||(uint)(cycle+id*13)%(uint)(infCount+1)==0)rifleCheck=c;
                infCount++;
            }
            if(found==sample.Length&&rank>=scores[found-1])return;
            int at=Min(found,sample.Length-1);
            while(at>0&&scores[at-1]>rank){
                scores[at]=scores[at-1];sample[at]=sample[at-1];at--;
            }
            sample[at]=c;scores[at]=rank;
            if(found<sample.Length)found++;
        }
        internal void Alert(Candidate source,float now){
            if(source!=null){
                if(source.unit is GroundVehicle||!(incoming?.unit is GroundVehicle)||alarm<=now||!incoming.Valid(faction)){
                    incoming=source;alarm=now+3.18f;
                }
                // Prompt our nearby section partner to check for itself. No
                // free sighting or duplicate comms, and no orders are changed.
                if(!source.flying&&sectionAT!=null&&sectionAT.team!=this&&HasSupport(now)){
                    var other=sectionAT.team;
                    if(other.alarm<=now||other.incoming==source||source.unit is GroundVehicle&&other.incoming?.equipment==true){
                        other.incoming=source;other.alarm=now+3.18f;
                        other.nextPlan=Min(other.nextPlan,now+.064f);
                    }
                }
                if(now>=alarmSpeech){
                    alarmSpeech=now+5.43f;
                    Flight.action?.sound?.Contact(chief,source,now,false);
                }
            }
            nextPlan=Min(nextPlan,now+.026f+.009f*(id%7));
        }
        internal Contact Memo(Candidate c){
            var oldest=memory[0];
            for(int i=0;i<memory.Length;i++){
                var m=memory[i];
                if(m.source==c)return m;
                // Don't recycle a person's live track while alternating patrol scans.
                if(Max(m.updated,m.followUntil)<Max(oldest.updated,oldest.followUntil))oldest=m;
            }
            return oldest;
        }
        internal bool Muster(){
            count=0;chief=null;hasAt=hasSky=false;
            V sum=V.zero;GlobalPosition root=default;
            foreach(var s in members){
                if(s==null||s.state!=State.Field||!s.body||s.body.disabled||s.on||FieldMedical.Busy(s))continue;
                if(s.remainingTubes>0){
                    hasSky|=s.launcher==TubeRole.Stinger;
                    hasAt|=s.launcher==TubeRole.Javelin;
                }
                if(count++==0)root=s.boots;
                sum+=s.boots-root;
                if(chief==null||s.role==Job.Scout||chief.role!=Job.Scout&&s.role==Job.Grenadier)chief=s;
            }
            if(count==0)return false;
            center=root+sum/count;return true;
        }
        internal void Monitor(Surroundings world,float now){
            if(now>alarm)incoming=null;
            found=infCount=0;rifleCheck=null;rifleEye=null;
            for(int i=0;i<4;i++){
                var free=members[(cycle+i+id)&3];
                if(!Valid(free)||free.Follows||free.stores.changing||free.stores.Dry||
                   free.crew!=null&&free.crew.Busy||!free.Armament.light)continue;
                rifleEye=free;break;
            }
            world.Scan(this,center,hasAt?Sentry.Radius+12:982,now);
            close=found;
            // Share only what somebody can actually see. Rotate the checking
            // observer and the outer contacts in crowded scenes.
            // Leave the two priority slots, including the current attacker,
            // alone. Never add a fifth line test or look through an obstruction.
            // Rotation start
            // Advance by the slots actually used. A rifle diversion every
            // other tick must not permanently hide a fixed contact rank.
            int first=2,second=2;
            bool replace=false;
            if(found>2){
                int n=found-2;
                int a=frontScan%n,b=(a+1)%n;
                replace=n>1&&rifleCheck!=null&&sample[0]!=rifleCheck&&sample[1]!=rifleCheck&&
                    sample[a+2]!=rifleCheck&&(cycle&1)==0;
                // The existing peripheral check admits slot 2 on phase 5
                // and slot 3 on phase 4. Rotate those opportunities too.
                int phase=cycle%6;
                if(phase==5||phase==4&&!replace){
                    int rear=rearScan%n;
                    int other=rear==a?b:a;
                    frontScan=other+1;rearScan=rear+1;
                    first+=phase==5?rear:other;
                    second+=phase==5?other:rear;
                }else{
                    frontScan=(replace?a:b)+1;
                    first+=a;second+=b;
                }
            }
            for(int k=0;k<Min(found,4);k++){
                var c=k==3&&replace?rifleCheck:sample[k<2?k:k==2?first:second];
                // Rotation end
                Person observer=c==rifleCheck?rifleEye:members[(cycle+k+id)&3];
                if(observer==null||observer.state!=State.Field||!observer.body||observer.on||FieldMedical.Busy(observer))observer=chief;
                V sight=observer.Eye;V v=c.location.ToLocalPosition()-sight;
                float r=v.magnitude;
                float fwd=V.Dot(observer.direction,v)/Max(.1f,r);
                if(fwd<-.29f&&r>75&&alarm<now&&c.unit!=goal.target){
                    if(k==0)observer.Notice(v);
                    if((cycle+k)%6!=1)continue;
                }
                bool watchAir=hasSky&&c.flying,watchGround=hasAt&&(Sentry.CanEngage(c.unit)||c.Emplacement(this,now));
                if(r>(watchAir?AirArc.Radius:watchGround?Sentry.Radius:observer.role==Job.Scout?995:925)||
                   !watchAir&&c.flying&&c.movement.sqrMagnitude>169*169&&r>412)continue;
                world.eyes++;looks++;
                if(!Person.CanView(sight,c.unit,sight+v)){
                    if(k>0||observer==chief)continue;
                    sight=chief.Eye;
                    if(!Person.CanView(sight,c.unit,c.location.ToLocalPosition()))continue;
                    observer=chief;
                }
                var mark=Memo(c);
                mark.See(c,now,r,observer);saw++;
                if(c.flying&&mark.views>=2&&r<1462f)Flight.action?.sound?.Contact(observer,c,now,true);
            }
            cycle++;
        }
    }
    internal sealed partial class Person {
        // A side peek exposes the upper body before the midpoint between
        // the boots clears the panel. Use the same single sight ray and
        // obstruction checks with a point inside the exposed torso.
        internal V ContactOffset {
            get{
                V p=V.up*(.99f-.38f*knee-.35f*prone);
                if(shelter==Shelter.Look&&lean!=0)p+=facing*V.right*(.104f*lean);
                return p;
            }
        }
        internal float heard=-5,fear,blink,dodge;
        internal int flinches;
        internal V bearing;
        internal float watch;
        internal static bool CanView(V eye,Unit u,V to)=>!Physics.Linecast(eye,to,out var hit,ray,QueryTriggerInteraction.Ignore)||Hits(hit,u);
        internal void Notice(V noise){
            if(noise.sqrMagnitude>.2f)bearing=Flat(noise).normalized;
            watch=.65f;
        }
        internal float duckAt=-10,shock;
        internal void Suppress(float now,float scale,V relative,bool localHit,float distanceSq){
            fear=Min(1,fear+scale*.621f);
            if(scale>.074f)FeelPressure(now);
            // Keep the actual alert and shot interruption immediate. Nearby listeners
            // absorb a smaller startle and do not all duck on the same frame.
            if(now>blink+.39f){
                blink=now;flinches++;
                float response=.5f+.5f*Sin(seed*1.59f+flinches*1.73f);
                dodge=Sin(seed+now)>.07f?-1:1;
                if(localHit||now>duckAt+1.1f+.47f*response){
                    duckAt=now+(localHit?0:.061f+.41f*response);
                    shock=localHit?(scale>.7f?.92f:.65f):
                        (.26f+.32f*response)*(1-.75f*Clamp01(distanceSq*.0175f));
                }
                if(scale>=.5f&&stores.changing)stores.Duck(now);
            }
            Notice(Q.Euler(0,24*Sin(seed+now),0)*relative);
        }
    }
}
