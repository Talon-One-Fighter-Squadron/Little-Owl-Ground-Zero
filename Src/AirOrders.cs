using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal enum Instruction:byte { Dispatch, Advance, Hold, Recall, Ride }
    internal struct Goal {
        internal Airbase field;
        internal Directive task;
        internal Unit target;
        internal GlobalPosition marker;
        internal bool fixedPoint,priority,contested,directFire;
        internal bool areaAttack,shared,footOrder;
        internal Unit[] volley;
        internal int offset,spacing;
        internal string missionTarget;
        // Never convert an airborne contact or a boat into a foot waypoint.
        // Use the last reported altitude. A three-dimensional live position
        // would disclose a hidden unit when the icon is a stale radar track.
        internal static bool FireFromHere(FactionHQ side,Unit u){
            if(u is Ship)return true;
            if(!(u is Aircraft))return false;
            var track=side.GetTrackingData(u.persistentID);
            if(track==null)return true;
            var p=track.GetPosition().ToLocalPosition();
            return !Transport.Support(p+V.up*1.5f,6.5f,out var hit,out _)||
                hit.y<=WaterManager.GetPositionOnWater(hit).y+.035f;
        }
        internal V At=>@field&&@field.center?@field.center.position:marker.ToLocalPosition();
        internal string Name=>@field?@field.SavedAirbase.DisplayName:priority?"Cover from here":fixedPoint?"Selected point":"Landing area";
        // Team.Send applies explicit map and mission instructions ahead of this default.
        internal static Goal Deploy(Aircraft plane){
            if(plane.Player!=null||plane.pilots==null||plane.pilots.Length==0||!plane.pilots[0]||
                plane.pilots[0].AIHeloCombatState==null)return Choose(plane);
            var pos=plane.transform.position;
            var side=plane.NetworkHQ;
            if(plane.TryGetComponent<SortiePilot>(out var flight)&&flight.mapOrder&&SortiePilot.Objective(flight.captureField,side))
                return new Goal{task=Directive.Attack,field=flight.captureField,marker=flight.captureField.center.position.ToGlobalPosition(),contested=true};
            var site=Flight.action?Flight.action.routes.Suggest(pos,side):null;
            if(!SortiePilot.Objective(site,side))site=Flight.action?Flight.action.routes.NextObjective(pos,side):null;
            return site?new Goal{task=Directive.Attack,field=site,marker=site.center.position.ToGlobalPosition(),contested=true}:
                new Goal{task=Directive.Defend,fixedPoint=true,marker=pos.ToGlobalPosition()};
        }
        internal static Goal Choose(Aircraft plane){
            var entries=plane.weaponManager.GetTargetList();
            Unit target=entries!=null&&entries.Count>0?entries[0]:null;
            return Mark(plane,target);
        }
        internal static Goal Mark(Aircraft plane,Unit target){
            if(target&&(target.NetworkHQ==plane.NetworkHQ||target.disabled))target=null;
            var plot=target?plane.NetworkHQ.GetTrackingData(target.persistentID):null;
            if(target&&plot==null)target=null;
            if(!target){
                var pos=plane.transform.position;
                return new Goal{field=Flight.action?Flight.action.routes.Suggest(pos,plane.NetworkHQ):null,marker=pos.ToGlobalPosition()};
            }
            if(target&&FireFromHere(plane.NetworkHQ,target))
                return new Goal{task=Directive.Attack,priority=true,target=target};
            V reference=plot.GetPosition().ToLocalPosition();
            Airbase nearest=null;
            float best=2000*2000;
            if(FactionRegistry.airbaseLookup!=null)foreach(var pair in FactionRegistry.airbaseLookup){
                var f=pair.Value;
                if(!f||!f.center||f.SavedAirbase==null||!f.SavedAirbase.Capturable||f.AttachedAirbase||f.CurrentHQ==plane.NetworkHQ)continue;
                V d=f.center.position-reference;d.y=0;
                if(d.sqrMagnitude>Pow(f.GetRadius()+80,2))continue;
                float cost=d.sqrMagnitude;
                if(cost<best){nearest=f;best=cost;}
            }
            return new Goal{task=Directive.Attack,target=target,field=nearest,marker=reference.ToGlobalPosition(),fixedPoint=true};
        }
    }
    internal sealed partial class Team {
        internal readonly Person[] members=new Person[4];
        internal readonly int id;
        internal readonly FactionHQ faction;
        internal Aircraft origin;
        internal Goal goal;
        internal Deck recall;
        internal Instruction order;
        internal float nextPlan;
        internal bool fromBeach;
        internal Team(int id,Deck deck,GroundVehicle car=null,FactionHQ side=null){
            this.id=id;
            origin=deck?deck.plane:null;faction=car?car.NetworkHQ:origin?origin.NetworkHQ:deck?deck.shore.ship.NetworkHQ:side;
            fromBeach=car||!deck||deck.shore!=null;
            order=Instruction.Advance;
            nextPlan=Time.time+(id*.0791f)% .25f;
        }
        internal bool Released{
            get{foreach(var s in members)if(s!=null&&s.state!=State.Gone&&!s.on)return true;return false;}
        }
        internal bool Send(Instruction act,Deck owner,Goal destination){
            if(truck!=null)return act==Instruction.Hold&&truck.Command(this,new Goal{task=Directive.Hold});
            if(act==Instruction.Dispatch){
                if(owner&&owner.plane&&!assigned&&dispatchAt<0)MissionOrder.Brief(this,owner.plane.SavedUnit);
                if(assigned)destination=landing;
            }
            if(act==Instruction.Recall&&(!owner||!owner.Invite(this)))return false;
            if(act!=Instruction.Recall&&recall)recall.Withdraw(this);
            BeginOrder(act,owner,destination);return true;
        }
    }

    [DefaultExecutionOrder(575)]
    internal sealed partial class Flight:MonoBehaviour {
        internal static Flight action;
        internal AirSound sound;
        internal readonly LandingRoutes routes=new LandingRoutes();
        internal Contacts contacts;
        internal static bool creating;
        internal readonly List<Team> groups=new List<Team>(96);
        internal readonly List<Team> splitPairs=new List<Team>(4);
        internal readonly List<Person> people=new List<Person>(384);
        internal static void SetupFlight(){
            NewMap();
            if(action.sound==null)action.sound=new AirSound(action.transform);
            Chute.Prepare();
            if(action.contacts==null)action.contacts=new Contacts(action.transform);
            action.Arm();
        }
        internal static void Enlist(Deck d){
            SetupFlight();
            Assemble(d.seats,d,null);
        }
        internal static void Assemble(Person[] seats,Deck d,GroundVehicle car,FactionHQ side=null){
            Team team=null,section=null;int n=0;
            foreach(var p in seats){
                if(n%4==0){
                    team=new Team(action.groups.Count,d,car,side);
                    action.groups.Add(team);
                }
                team.members[n++%4]=p;
                p.team=team;action.people.Add(p);
                if((n&3)==0||n==seats.Length){
                    team.CrewUp();
                    if((n&7)==4)section=team;
                    else if(section!=null)team.PairSection(section);
                }
            }
        }
        internal static void Clear(){
            FieldRuntime.Reset();
            if(!action)return;
            foreach(var p in action.people)if(p.state!=State.Gone)p.Dispose();
            foreach(var wagon in action.trucks)wagon.Reset();
            action.requests.Clear();action.trucks.Clear();action.supports.Clear();action.escorts.Clear();action.slow.Clear();
            HatchSkin.Clear();
            action.icons.Release();action.page?.Remove();action.page=null;
            action.splitPairs.Clear();action.groups.Clear();action.people.Clear();Rider.StartFieldFrame();
            action.contacts?.Clear();
            action.arsenal?.Clear();
            Destroy(action.gameObject);action=null;
        }
        internal static int Order(Deck d,Instruction order,Goal goal){
            int changed=0;
            if(!action)return 0;
            for(int i=0,n=action.groups.Count;i<n;i++){
                var g=action.groups[i];
                if(!g.Released||g.faction!=d.plane.NetworkHQ)continue;
                if(order!=Instruction.Recall&&g.origin!=d.plane&&(g.origin?!g.origin.disabled:g.fromBeach))continue;
                if(order==Instruction.Recall){
                    bool close=false;
                    foreach(var p in g.members)if(p!=null&&!p.on&&p.rig.Root&&(d.plane.transform.position-p.rig.Root.position).sqrMagnitude<450*450){close=true;break;}
                    if(!close)continue;
                }
                if(g.Send(order,d,goal))changed++;
            }
            return changed;
        }
        int primePhase;
        void LateUpdate(){
            FieldRuntime.Tick(this);
            try{RunFlight();}
            finally{FieldRuntime.Late();}
        }
        void RunFlight(){
            icons.Update(people.Count);
            PageTick();
            if(AirNetwork.Client){ReceiveFrame();return;}
            if(people.Count==0&&sound==null){
                if(directions.Count!=0||slow.Count!=0)Crossings(Time.time);
                return;
            }
            float dt=Time.deltaTime;
            if(dt<=0)return;
            float now=Time.time;
            Rider.StartFieldFrame();
            if(fieldSolves!=null)LastPose.PrepareFalls(Mathf.Min(.115f,dt),Time.frameCount);
            space.Fill(people);
            if(requests.Count!=0)CallTick(now);
            WheelTick(now,dt);
            if(supports.Count!=0)SupportTick(now);
            if(escorts.Count!=0)EscortTick(now);
            Crossings(now);
            for(int i=splitPairs.Count-1;i>=0;i--){
                var lead=splitPairs[i];lead.RegroupCab(now);
                if(lead.detached)continue;
                page?.Rejoin(lead);splitPairs.RemoveAt(i);
            }
            CoverTick(dt);
            trails.Tick(now,dt);
            Direct(now);
            contacts?.Begin();
            if(looseTubes.Count!=0)RecoveryTick(now);
            for(int i=0;i<groups.Count;i++)groups[i].pair?.Think(now,dt);
            if(fieldSolves==null&&people.Count>=96&&System.Environment.ProcessorCount>=6)fieldSolves=new Rider.PosePass();
            try{
                for(int i=0;i<people.Count;i++){
                    var s=people[i];
                    if(s.state==State.Gone||s.on||s.transferFrame==Rider.framePhase)continue;
                    if(!s.rig.Exists){s.Dispose();continue;}
                    s.Outside(now,dt);
                    if(contacts!=null&&s.state==State.Field&&!s.on)s.Shadows();
                }
            }finally{fieldSolves?.End();}
            for(int i=0;i<groups.Count;i++)groups[i].pair?.Show();
            sound?.Tick(dt);
            contacts?.Commit();
            arsenal?.light.Tick(dt);
            Chute.Age(now);
            // Spread initial mesh setup over two separate frames with a squad in play.
            if(primePhase<2&&people.Count>=4){
                try{if(JavelinPuff.Prime(transform,primePhase))primePhase++;}
                catch(Exception ex){
                    primePhase=2;
                    LittleOwl.Log.LogWarning("Squad launch preview skipped: "+ex.Message);
                }
            }
        }
    }
}
