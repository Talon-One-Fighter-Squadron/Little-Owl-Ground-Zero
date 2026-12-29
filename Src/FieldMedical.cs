using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        // Flags belong to this identity, never the seat, body, or current split.
        internal byte medical;
        internal int assistingId;
        internal float aidSuccessUntil;
        internal bool returnedFromCare;
        internal FieldMedical.Case injury,assisting;
        internal void StandAside(float now){
            Unwatch();StandDown();Stow();LeaveShelter(now);LeavePost();
            pull=holdHigh=settleSight=ready=shoulderUntil=shouldering=0;
            checkWalk=seekUntil=approachOver=coastDebt=0;
            advancing=regaining=false;
            way?.Clear();meeting=boots;
        }
    }
    internal sealed partial class Flight {
        internal bool FindPatient(Container c,out Person p)=>outboard.TryGetValue(c,out p);
    }
    internal static partial class FieldMedical {
        internal sealed class Case {
            internal readonly Person patient;
            internal readonly GlobalPosition origin;
            internal readonly PersistentID dealer;
            internal float expires,assess,alarmAt,recheck,coverAfter,actionAt,manualUntil;
            internal bool evacuated,transported,requested,inTransit;
            internal GlobalPosition originLeg;
            internal float completedDistanceSq;
            internal Aircraft aircraft;
            internal Player pilot;
            internal void Board(Aircraft plane,GlobalPosition location){
                if(inTransit)return;
                inTransit=transported=true;completedDistanceSq=0;
                aircraft=plane;pilot=plane?plane.Player:null;
                originLeg=location;
            }
            // A winch can set a patient down safely during cancellation.
            // Allow care on the ground, but do not count an aborted leg.
            internal void CancelTransit(){
                if(!inTransit)return;
                inTransit=false;completedDistanceSq=0;
                aircraft=null;pilot=null;
            }
            internal void Arrive(){
                if(!inTransit)return;
                inTransit=false;
                completedDistanceSq=Person.Flat(patient.boots-originLeg).sqrMagnitude;
            }
            internal Person helper;
            internal int blockedFirst,blockedSecond;
            internal float blockedAt;
            internal bool manual,drag,evacStep;
            internal bool dragged;
            internal Quaternion seatedLeft,seatedRight;
            internal float heelRise,soleRise;
            internal GlobalPosition cover;
            internal int oldOrder;
            internal float progress,grip,nextStep;
            internal RescueWinch basket;
            internal Case(Person man,PersistentID source,float now,float health){
                patient=man;origin=man.boots;dealer=source;
                expires=now+Triage.Window(health);
                assess=now+1.5f+(man.id%7)*.08f;
                alarmAt=now;
            }
        }
        static readonly List<Case> cases=new List<Case>(24);
        static int cursor,sequence;
        internal static bool Medic(Person p)=>p!=null&&(p.medical&Triage.Medic)!=0;
        internal static bool Busy(Person p)=>p!=null&&(p.medical&(Triage.Down|Triage.Helping))!=0;
        // Reserve exactly 1 for successful completion after server release.
        // This avoids early success on quantized remote display samples.
        internal static float Progress(Person p){
            if(p.assisting!=null)
                return p.assisting.manual&&!p.assisting.drag?Min(.995f,p.assisting.progress):-1;
            return p.aidSuccessUntil>Time.time?1:-1;
        }
        internal static bool GrabPoint(Person medic,out V point){
            point=default;
            var target=medic.assisting?.patient;
            if(target==null&&medic.assistingId!=0&&AirNetwork.Client&&
               AirNetwork.copies.TryGetValue(medic.assistingId,out var actor))target=actor.member;
            if(!Wounded(target)||target.team?.faction!=medic.team?.faction||target.state!=State.Field)return false;
            var kit=target.rig.kit;
            if(kit==null||!kit.pack)return false;
            point=kit.pack.TransformPoint(new V(0,.249f,-.254f));
            return (point-medic.point).sqrMagnitude<2.1f*2.1f;
        }
        internal static bool Wounded(Person p)=>p!=null&&(p.medical&Triage.Down)!=0;
        internal static bool Stable(Person p)=>p!=null&&(p.medical&Triage.Stable)!=0;
        internal static bool Ready(Person p)=>!Wounded(p)||Stable(p)&&(p.medical&Triage.Sling)==0&&p.injury?.helper==null;
        internal static float Speed(Person p)=>!Busy(p)?1:p.assisting!=null&&p.assisting.drag?.30f:0;
        internal static void Assign(Team team){
            Person choice=null;
            int highest=-1;
            foreach(var p in team.members){
                if(p==null)continue;
                int priority=Triage.ScoreRole((int)p.role,p.launcher!=TubeRole.None,p.crew!=null);
                if(priority>highest){highest=priority;choice=p;}
            }
            if(choice!=null){choice.medical|=Triage.Medic;Fit(choice);}
        }

        internal static void Install(Harmony patch){
            // Before native RecordDamage / Networkdisabled. Never resurrect
            // a destroyed game unit or suppress a native kill notification.
            patch.Patch(AccessTools.DeclaredMethod(typeof(UnitPart),nameof(UnitPart.TakeDamage)),
                prefix:new HarmonyMethod(typeof(FieldMedical),nameof(AssessHit)),
                postfix:new HarmonyMethod(typeof(FieldMedical),nameof(ConfirmHit)));
        }
        static void AssessHit(UnitPart __instance,ref float __0,ref float __1,float __2,ref float __3,ref float __4,
                              PersistentID __5,out Case __state){
            __state=null;
            if(!(__instance.parentUnit is Container c)||!c||!c.IsServer||!AirNetwork.Authority||
               !Flight.action||c.disabled||!Flight.action.FindPatient(c,out var p)||
               p.state!=State.Field||p.on||p.van!=null||p.ride||!p.capturing||p.returnedFromCare||
               p.injury!=null||p.vaulting||p.collect!=null||!p.rig.Exists||p.team==null||
               !__5.IsValid||!__5.TryGetUnit(out var source)||!source||!source.NetworkHQ||
               source.NetworkHQ==p.team.faction||!p.team.faction)return;
            // Use the exact UnitPart attenuation. RecordDamage runs before
            // RpcDamage, so both its event and the RPC see the adjusted hit.
            var a=__instance.GetArmorProperties();
            if(a==null)return;
            float pierce=Max(0,__0-a.pierceArmor)/Max(.01f,a.pierceTolerance);
            float blast=__1*__2/Max(.01f,a.blastTolerance);
            float fire=Max(0,__3-a.fireArmor)/Max(.01f,a.fireTolerance);
            float harm=pierce+blast+fire+__4;
            float hp=Min(__instance.hitPoints,p.health*100);
            if(harm<hp-16)return;
            // Local deterministic chance. Never reseed Unity's simulation RNG.
            uint seed=unchecked((uint)(p.id*73471+(++sequence)*104729+Time.frameCount*4127));
            seed=unchecked((seed^(seed>>16))*2654435761u);
            if(!Triage.CanSave(hp,harm,blast,fire,__4,(seed>>8)*(1f/16777216f)))return;
            float keep=Triage.Retain(hp,harm);
            float scale=Min(1,(hp-keep)/harm);
            __0=pierce>0?a.pierceArmor+(__0-a.pierceArmor)*scale:__0;
            __1*=scale;
            __3=fire>0?a.fireArmor+(__3-a.fireArmor)*scale:__3;
            __4*=scale;
            __state=new Case(p,__5,Time.time,hp-harm*scale);
        }
        static void ConfirmHit(UnitPart __instance,Case __state){
            if(__state==null||!AirNetwork.Authority||!Flight.action)return;
            var p=__state.patient;
            if(p.injury!=null||p.state!=State.Field||!p.body||p.body!=__instance.parentUnit||
               p.body.disabled||__instance.hitPoints<=0||p.health<=0)return;
            float now=Time.time;
            if(p.assisting!=null)Release(p.assisting,now);
            if(p.crew!=null&&p.crew.Live&&p.crew.Busy)p.crew.Change(CrewMode.Pack,now);
            p.injury=__state;p.medical|=Triage.Down;
            p.health=Min(p.health,__instance.hitPoints*.01f);
            p.StandAside(now);p.Capture(false);p.BeginCollapse(now);
            p.team.nextPlan=0;
            cases.Add(__state);
            Flight.action.sound?.Offer(p,Report.Hit,now);
        }
        static bool OnGround(Person p)=>p!=null&&p.state==State.Field&&!p.on&&!p.ride&&p.van==null&&
            p.body&&!p.body.disabled&&p.body.IsServer&&p.rig.Exists&&p.health>0&&p.team!=null&&p.team.faction;
        internal static void Tick(Flight f,float now,float dt){
            if(!AirNetwork.Authority||!f||dt<=0||cases.Count==0)return;
            // The common, unwounded path has no queries, allocations or
            // timers. Only cases with a pending decision use the AI budget.
            int work=0;
            for(int i=cases.Count-1;i>=0;i--){
                var c=cases[i];var p=c.patient;
                bool invalid=p.state==State.Gone||!p.rig.Exists||p.injury!=c||p.health<=0||
                    p.state==State.Field&&(!p.body||p.body.disabled);
                if(invalid){
                    if(c.basket)c.basket.DetachCasualty(c);
                    Release(c,now);
                    p.injury=null;
                    p.medical&=Triage.Medic;
                    cases[i]=cases[cases.Count-1];cases.RemoveAt(cases.Count-1);
                    continue;
                }
                if((p.medical&Triage.Sling)!=0)continue;
                if(p.on||p.van!=null&&p.state!=State.Field){
                    Release(c,now);
                    if(!c.inTransit){
                        if(p.state==State.Seated&&p.on&&p.on.plane)c.Board(p.on.plane,p.on.plane.GlobalPosition());
                        else if(p.state==State.Road&&p.van!=null&&p.van.mount)c.Board(null,p.van.mount.GlobalPosition());
                    }
                    continue;
                }
                if(!OnGround(p)){Release(c,now);continue;}
                c.Arrive();
                if(!Stable(p)&&now>=c.expires){
                    Release(c,now);
                    // Keep kill credit with the original hostile hit. The
                    // normal DropOut path still owns loss and kit recovery.
                    if(p.body.TryGetComponent<UnitPart>(out var part))part.TakeDamage(0,0,1,0,220,c.dealer);
                    p.health=0;
                    continue;
                }
                if(c.helper!=null)Work(c,now,dt);
            }
            if(cases.Count==0)return;
            for(int n=0;n<cases.Count&&work<2;n++){
                if(cursor>=cases.Count)cursor=0;
                var c=cases[cursor++];var p=c.patient;
                if(now<c.assess||c.helper!=null||(p.medical&Triage.Sling)!=0||!OnGround(p))continue;
                c.assess=now+.55f+.046f*(p.id%7);work++;
                if(!c.requested){
                    c.requested=true;Call(p,Notice.Pickup,now);
                }
                if(c.transported&&Stable(p)&&ReceiveAtBase(c,now))continue;
                if(!Stable(p))FindHelp(f,c,now);
            }
        }
        internal static void Reset(){
            foreach(var c in cases){
                if(c.basket)c.basket.DetachCasualty(c);
                if(c.helper!=null){c.helper.assisting=null;c.helper.medical&=Triage.Medic;}
                c.patient.injury=null;c.patient.medical&=Triage.Medic;
                c.basket=null;
            }
            cases.Clear();cursor=sequence=0;
            ClearCalls();
        }
    }
}
