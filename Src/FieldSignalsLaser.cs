using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        const float LaserRange=4500f;
        const int AutoLimit=6;
        static int cursor,spots;
        static float checkAir,credit,nextRadio;
        static readonly List<Aircraft> receivers=new List<Aircraft>(12);

        // One native reference per illuminated unit and designator.
        static void FreeSpot(Kit k,Unit u){
            if(ReferenceEquals(u,null))return;
            if(k.side)k.side.UpdateLasedState(u,false);
            if(--spots==0)UnitRegistry.onUnitDisabled-=LostUnit;
        }
        static void SetSpot(Kit k,Unit u){
            if(k.tracks!=null){
                var all=k.tracks.points;
                FreeSpot(k,all[1].unit);FreeSpot(k,all[2].unit);
                all[0]=all[1]=all[2]=default;
            }
            if(ReferenceEquals(k.spot,u))return;
            FreeSpot(k,k.spot);
            k.spot=u;k.status=null;
            if(u)RegisterSpot(k,u);
        }
        static void RegisterSpot(Kit k,Unit u){
            if(!u||!k.side)return;
            if(spots++==0)UnitRegistry.onUnitDisabled+=LostUnit;
            k.side.UpdateLasedState(u,true);
            if(Time.time<nextRadio||!AircraftActionsReport.i||!GameManager.GetLocalAircraft(out var plane)||
                !plane||plane.NetworkHQ!=k.side||!plane.LocalSim||plane.disabled||
                (plane.transform.position-u.transform.position).sqrMagnitude>15000*15000)return;
            var station=plane.weaponManager?plane.weaponManager.currentWeaponStation:null;
            if(!Guided(station))return;
            nextRadio=Time.time+12;
            AircraftActionsReport.i.ReportText("Infantry laser · "+(u.definition?u.definition.code:"Target marked"),2.4f);
        }
        static void LostUnit(Unit unit){
            for(int i=active.Count-1;i>=0;i--){
                var k=active[i];
                for(int j=0;j<3;j++){
                    if(!ReferenceEquals(unit,k.Mark(j)))continue;
                    if(k.auto)Finish(k);else RemoveMark(k,j);
                    break;
                }
            }
        }
        static void ClearSight(Kit k,Response state,int distance=0){
            if(k.state==state&&ReferenceEquals(k.spot,null)&&k.distance==distance)return;
            SetSpot(k,null);k.targetId=0;
            k.distance=distance;k.receivers=0;
            k.state=state;Change(k);
        }
        static void Paint(Kit k,Unit u,int distance,int aircraft){
            if(k.spot==u&&k.distance==distance&&k.receivers==aircraft)return;
            SetSpot(k,u);
            k.targetId=u.NetId;k.distance=distance;k.receivers=aircraft;
            k.state=Response.Paint;Change(k);
        }
        static bool Identified(FactionHQ side,Unit u){
            if(!side||!u||u.disabled||(!(u is Container)&&!u.isActiveAndEnabled)||!u.NetworkHQ||u.NetworkHQ==side||
                !u.NetworkHQ.faction||FactionHelper.EmptyOrNoFactionOrNeutral(u.NetworkHQ.faction.factionName))return false;
            // A soldier's native body is a Container. Require the actual
            // bound field member on authority and mirrors, never cargo or
            // a stale body left over during a boarding transition.
            if(u is Container body){
                if(!body.gameObject.activeInHierarchy||!body.definition||body.definition.jsonKey!=Transport.GuardId||
                   !Flight.action||!Flight.action.FindPatient(body,out var p)||p==null||p.body!=body||
                   p.team?.faction!=u.NetworkHQ||p.state!=State.Field||p.on||p.ride||p.van!=null||
                   p.health<=0||FieldMedical.Wounded(p))return false;
            }else if(!(u is GroundVehicle||u is Aircraft||u is Building||u is Ship))return false;
            return side.IsTargetPositionAccurate(u,100f);
        }
        internal static RaycastHit SurveyRay(Person owner,V eye,V direction){
            // Stay with the nearest-hit query for long sight lines. The
            // motor's short non-alloc ray also skips our own hitboxes.
            if(Physics.Raycast(eye,direction,out var hit,LaserRange,Person.ray,QueryTriggerInteraction.Ignore)&&
                Person.Hits(hit,owner.body)){
                const float clearance=.72f;
                var gap=FieldMotor.Ray(owner,eye,direction,clearance,out hit);
                if(!hit.collider&&gap>=clearance&&Physics.Raycast(eye+direction*clearance,direction,out hit,
                   LaserRange-clearance,Person.ray,QueryTriggerInteraction.Ignore))hit.distance+=clearance;
            }
            return hit;
        }
        static bool Guided(WeaponStation s)=>s!=null&&s.Ammo>0&&s.WeaponInfo&&s.WeaponInfo.laserGuided;
        static void CollectAircraft(float now){
            checkAir=now+1.04f;
            receivers.Clear();
            var all=UnitRegistry.allAircraft;
            for(int i=0;i<all.Count;i++){
                var a=all[i];
                if(!a||a.disabled||!a.NetworkHQ||a.radarAlt<1.5f||a.weaponStations==null)continue;
                foreach(var s in a.weaponStations)if(Guided(s)){receivers.Add(a);break;}
            }
        }
        // Count potential recipients, never imply a pilot has committed a shot.
        static int Benefit(FactionHQ side,V point){
            int n=0;
            for(int i=0;i<receivers.Count&&n<255;i++){
                var a=receivers[i];
                if(a&&!a.disabled&&a.NetworkHQ==side&&(a.transform.position-point).sqrMagnitude<=15000*15000)n++;
            }
            return n;
        }
        static bool Danger(Team g,float now){
            if(g.alarm>now)return true;
            for(int i=0;i<g.memory.Length;i++){
                var m=g.memory[i];var e=m.source;
                if(e==null||now-m.updated>1.3f)continue;
                var delta=m.last-g.center;
                float range=e.dismount!=null?135:e.armed?235:72;
                if(delta.sqrMagnitude<range*range)return true;
                // A closing vehicle gets priority before it reaches the ring.
                if(e.armed&&!e.flying&&m.speed.sqrMagnitude>12&&
                    (delta+m.speed*6).sqrMagnitude<210*210)return true;
            }
            return false;
        }
        static bool Available(Person p,float now)=>FieldReady(p)&&p.CanSignal&&!Busy(p)&&
            (p.signals==null||now>=p.signals.rest)&&p.time>.72f&&now>p.blink+.8f;
        static bool Relevant(Contact c,Team g,float now){
            Candidate e=c.source;
            return e!=null&&!e.flying&&e.dismount==null&&c.confidence>.58f&&
                now-c.updated<.78f&&e.Valid(g.faction)&&(e.armed||e.tier>=3||e.unit==g.goal.target)&&
                (c.last-g.center).sqrMagnitude<LaserRange*LaserRange;
        }
        // The actual monitors already stagger their LOS tests by team. Read their
        // memories on a separate round robin, spending at most one fresh line of
        // sight test on a new target in a render frame. Never pause a march.
        static void Recon(Flight f,float now,float dt){
            int count=f.groups.Count;
            if(count==0||spots>=AutoLimit||active.Count>=MaxActive-8)return;
            credit=Min(3,credit+dt*Min(84,count*2.5f));
            while(credit>=1){
                credit--;
                if(cursor>=count)cursor=0;
                Team g=f.groups[cursor++];
                if(g.count==0||now-g.checkedAt>.56f||!g.faction||g.rendezvous||g.recall||g.truck!=null||g.inbound!=null||Danger(g,now))continue;
                Contact best=null;
                float rank=0;
                for(int i=0;i<g.memory.Length;i++){
                    Contact c=g.memory[i];
                    if(!Relevant(c,g,now))continue;
                    var e=c.source;
                    if(g.faction.IsTargetLased(e.unit)||!Identified(g.faction,e.unit))continue;
                    float score=c.confidence+(e.armed?2:0)+(g.goal.target==e.unit?6:0)+
                        (now-e.sinceFire<4?1:0)+Clamp01(e.tier*.16f);
                    if(score>rank){best=c;rank=score;}
                }
                if(best==null)continue;
                Person observer=null;
                V point=best.source.Point();
                int aircraft=Benefit(g.faction,point);
                if(aircraft==0)continue;
                int priority=0;
                for(int i=0;i<g.members.Length;i++){
                    var p=g.members[i];
                    if(p==null)continue;
                    int grade=p.role==Job.Scout?3:p.role==Job.Marksman?2:p.role==Job.Grenadier?1:0;
                    if(grade<=priority||!Available(p,now)||V.Dot(p.direction,Person.Flat(point-p.point).normalized)<.22f)continue;
                    observer=p;priority=grade;
                }
                if(observer==null)continue;
                V eye=observer.Eye;
                Unit u=best.source.unit;
                if(!Person.CanView(eye,u,point)||!u.LineOfSight(eye,1000f))return;
                var k=Equip(observer);
                if(!Begin(k,Laser,true,now))return;
                k.seen=best;k.recheck=now+.23f;k.deadline=now+17f+observer.id%7;
                k.rest=k.deadline+6f;
                k.direction=(point-eye).normalized;
                Paint(k,u,RoundToInt((point-eye).magnitude),aircraft);
                return;
            }
        }
        static void HoldLaser(Kit k,float now){
            var p=k.owner;var g=p.team;
            if(g.rendezvous||g.inbound!=null||!Relevant(k.seen,g,now)||
                k.seen.source.unit!=k.spot||!Identified(g.faction,k.spot)){Finish(k);return;}
            V point=k.seen.source.Point(),eye=p.Eye,delta=point-eye;
            int aircraft=Benefit(g.faction,point);
            if(aircraft==0||V.Dot(p.direction,Person.Flat(delta).normalized)<.10f||
                !Person.CanView(eye,k.spot,point)||!k.spot.LineOfSight(eye,1000f)){
                Finish(k);return;
            }
            k.recheck=now+.23f;
            k.direction=delta.normalized;
            // Pilots need the native laser bit only. Avoid streaming updated
            // range for an AI observer following a moving vehicle.
            k.distance=RoundToInt(delta.magnitude);k.receivers=aircraft;k.status=null;
        }
    }
}
