using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal static partial class FieldMedical {
        static bool Eligible(Person p,bool manual,Person patient=null){
            if(!OnGround(p)||p.directControlled!=manual||Wounded(p)||p.stationKeeping||p.vaulting||
               p.collect!=null||p.RaisingOrder||p.stores.changing||p.crew!=null&&p.crew.Busy)return false;
            if(manual)return true;
            var g=p.team;
            // A call to the waiting point reserves no seats. If this team
            // takes a hit en route, its own helper can still respond until
            // actual boarding takes over. Never divert a called helper to
            // another team, or change the pilot's rendezvous.
            if(g.rendezvous&&(g!=patient?.team||g.order!=Instruction.Advance||
               !g.rendezvous.collectingFlight||g.recall||g.truck!=null))return false;
            return g.order!=Instruction.Ride&&g.order!=Instruction.Recall&&g.inbound==null&&
                p.ClearOfLanding;
        }
        static bool Safe(Person p,float now,bool checkContacts=true){
            var g=p.team;
            if(Triage.Immediate(now,g.alarm,p.blink,p.fear,p.Follows&&p.observe))return false;
            if(!checkContacts)return true;
            // Use observed locations only. No live position reads or extra
            // sensor searches, even when the patient belongs to another team.
            foreach(var seen in g.memory){
                if(seen.source==null||now-seen.updated>1.9f||!seen.source.Valid(g.faction))continue;
                float radius=seen.source.dismount!=null?72:seen.source.armed?156:35;
                if((p.boots-seen.last).sqrMagnitude<radius*radius)return false;
            }
            return true;
        }
        static bool Line(Person a,Person b){
            V from=a.point+V.up*.65f,to=b.point+V.up*.32f;
            return !Physics.Linecast(from,to,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)&&
                !FieldBarricade.Blocks(from,to-from);
        }
        static bool Reach(Person a,Person b,float span)=>
            (a.boots-b.boots).sqrMagnitude<=span*span&&Abs(a.boots.y-b.boots.y)<.72f&&Line(a,b);
        static void FindHelp(Flight f,Case c,float now){
            var patient=c.patient;
            if(!Safe(patient,now)){c.alarmAt=now;return;}
            float best=float.PositiveInfinity;
            Person chosen=null;
            var near=f.space.Near(patient.boots,16);
            while(near.Take(out var other)){
                if(other==patient||other.team==null||other.team.faction!=patient.team.faction||
                   Busy(other)||!Eligible(other,false,patient))continue;
                float sq=(patient.boots-other.boots).sqrMagnitude;
                bool medic=Medic(other);
                if(sq>(medic&&!other.team.guardPost?16*16:8*8)||!Safe(other,now))continue;
                float rating=sq+(medic?0:104)+(other.team==patient.team?0:21)+(other.crew!=null?44:0);
                // Chest-height sight can clear a curb that feet cannot.
                // Rotate past a failed approach on the next normal assessment.
                // A lone medic remains eligible if the obstruction clears.
                if(now-c.blockedAt<1.75f&&(other.id==c.blockedFirst||other.id==c.blockedSecond))rating+=512f;
                if(rating>=best||!Line(other,patient))continue;
                best=rating;chosen=other;
            }
            if(chosen==null)return;
            if(best>0&&(patient.boots-chosen.boots).sqrMagnitude>1.5f&&
                (!Footing.Leg(chosen.point,patient.point,out var site,.28f)||Abs(site.y-patient.point.y)>.32f)){
                c.blockedSecond=now-c.blockedAt<1.75f?c.blockedFirst:0;
                c.blockedFirst=chosen.id;c.blockedAt=now;
                return;
            }
            bool drag=now>c.coverAfter&&TryCover(f,c,chosen,now);
            Start(c,chosen,now,false,drag);
        }
        static bool TryCover(Flight f,Case c,Person helper,float now){
            var p=c.patient;
            Contact last=null;
            foreach(var seen in p.team.memory)
                if(seen.source!=null&&!seen.source.flying&&now-seen.updated<11&&
                   (last==null||seen.updated>last.updated)&&seen.source.Valid(p.team.faction))last=seen;
            if(last==null||now-c.alarmAt>11||!f.CanSeek())return false;
            c.coverAfter=now+9;
            var front=Flat(last.last-p.boots).normalized;
            if(front.sqrMagnitude<.8f)return false;
            // Short pull only, with chest-height occlusion towards a known
            // last contact. Check the stopped rescuer's footing too.
            var side=V.Cross(V.up,front);
            var here=p.point;
            if(Shield(here,front))return false;
            float turn=(helper.id&1)==0?1:-1;
            for(int i=0;i<5;i++){
                float across=i==0?0:turn*((i&1)==0?-1:1)*(i<3?1.65f:3.25f);
                var test=here+side*across-front*(i==0?2.35f:.62f);
                if(!Shield(test,front)||!Footing.Leg(here,test,out var step,.33f)||!Shield(step,front))continue;
                var pull=Flat(step-here).normalized;
                if(!TerrainFit.Free(step,helper,p,.85f)||!Footing.Leg(step,step+pull*.95f,out var end)||
                    !TerrainFit.Free(end,helper,p,.68f))continue;
                c.cover=end.ToGlobalPosition();return true;
            }
            return false;
        }
        static bool Shield(V ground,V direction){
            V eye=ground+V.up*.68f;
            return Physics.Raycast(eye,direction,out var shield,2.9f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)
                &&Abs(shield.normal.y)<.52f||FieldBarricade.Blocks(eye,direction*2.9f,true);
        }
        static void Start(Case c,Person p,float now,bool manual,bool drag){
            c.blockedFirst=c.blockedSecond=0;
            c.helper=p;p.assisting=c;
            c.manual=manual;c.drag=drag;c.recheck=now;c.progress=c.grip=0;
            c.actionAt=now;c.nextStep=now;c.oldOrder=p.team.redirections;
            if(p.team.guardPost&&!manual)p.guardPoint=p.boots;
            p.guardReturn=0;
            p.medical|=Triage.Helping;
            p.StandAside(now);p.team.nextPlan=0;
        }
        static void Release(Case c,float now){
            var h=c.helper;if(h==null)return;
            bool ai=!c.manual;
            c.helper=null;c.drag=c.manual=false;c.grip=c.progress=0;
            c.assess=now+.52f;
            if(h.assisting!=c)return;
            h.assisting=null;h.medical&=Triage.Medic;
            if(h.team!=null){
                h.team.nextPlan=0;
                if(ai&&h.state==State.Field&&h.team.redirections==c.oldOrder&&!h.ride&&h.van==null){
                    h.meeting=h.boots;h.advancing=false;
                    if(h.team.guardPost&&h.health>0&&!h.directControlled)h.guardReturn=now+10;
                }
            }
        }
        static void Work(Case c,float now,float dt){
            var h=c.helper;var p=c.patient;
            if(!Eligible(h,c.manual,p)||h.assisting!=c||h.team.faction!=p.team.faction||
               c.manual&&Time.unscaledTime>c.manualUntil||!c.manual&&
               (h.team.redirections!=c.oldOrder||now-c.actionAt>25||!Safe(h,now,now>=c.recheck)||!Safe(p,now,now>=c.recheck))){
                Release(c,now);return;
            }
            bool check=now>=c.recheck;
            if(check)c.recheck=now+.17f;
            var delta=h.boots-p.boots;
            bool near=delta.sqrMagnitude<=(c.manual?Triage.Reach*Triage.Reach:1.20f);
            if(!near){
                if(c.manual||c.grip>0||delta.sqrMagnitude>18*18)Release(c,now);
                return;
            }
            if(check){
                if(!Line(h,p)||Abs(delta.y)>.73f){Release(c,now);return;}
            }
            if(!c.manual&&h.pace>.46f&&c.grip<=0)return;
            float old=c.grip;
            c.grip=Min(1,c.grip+dt*2.31f);
            if(old==0)h.Foley(c.drag?Noise.Tug:Noise.Pack,.34f,19);
            if(c.drag){
                if(c.grip<.97f)return;
                if(!c.manual&&(Flat(c.cover-h.boots).sqrMagnitude<.09f||now-c.actionAt>12)){
                    c.grip=c.progress=0;c.drag=false;c.actionAt=now;
                    return;
                }
                if(now>=c.nextStep){
                    float budget=Clamp(now-c.nextStep+.064f,.038f,.19f);
                    c.nextStep=now+.064f;
                    var toward=Flat(delta);float d=toward.magnitude;
                    if(d>.82f){
                        V goal=p.point+toward*(Min(d-.79f,budget*2.04f)/d);
                        if(!Footing.Leg(p.point,goal,out var floor,.285f)||Abs(floor.y-p.point.y)>.19f||
                           !TerrainFit.Free(floor,h,p,.47f)){Release(c,now);return;}
                        p.PullTo(floor,toward);
                    }
                }
                return;
            }
            if(h.pace>.31f)return;
            float before=c.progress;
            c.progress=Min(1,c.progress+dt/Triage.Treatment(Medic(h)));
            if(before<.46f&&c.progress>=.46f)h.Foley(Noise.Cloth,.46f,14);
            if(c.progress<1)return;
            p.medical|=Triage.Stable;
            if(c.manual)h.aidSuccessUntil=now+1.65f;
            h.Foley(Noise.Buckle1,.37f,16);
            Release(c,now);Call(p,Notice.Stable,now);
        }
        internal static bool Act(Person p,byte action,bool held,out string note){
            note="No casualty in reach";
            if(!AirNetwork.Authority||p==null||(action!=1&&action!=2))return false;
            bool drag=action==2;
            float now=Time.time;
            var current=p.assisting;
            if(!held){
                if(current==null||!current.manual||current.drag!=drag)return false;
                Release(current,now);note=drag?"Released":"Treatment paused";return true;
            }
            if(!Eligible(p,true)||!Medic(p)){
                note=Medic(p)?"Stow weapon first":"Medic required";return false;
            }
            if(current!=null){
                if(!current.manual){Release(current,now);current=null;}
                else if(current.drag!=drag){note="Release casualty first";return false;}
            }
            if(current==null){
                float best=float.PositiveInfinity;
                foreach(var c in cases){
                    var casualty=c.patient;
                    if(casualty==p||!OnGround(casualty)||casualty.team.faction!=p.team.faction||
                       (casualty.medical&Triage.Sling)!=0||!Reach(p,casualty,Triage.Reach))continue;
                    if(c.helper!=null&&c.manual){note="Already being assisted";continue;}
                    if(!drag&&Stable(casualty)){note="Stable · ready for pickup";continue;}
                    float sq=(p.boots-casualty.boots).sqrMagnitude;
                    if(sq>=best)continue;
                    best=sq;current=c;
                }
                if(current==null)return false;
                if(current.helper!=null)Release(current,now);
                Start(current,p,now,true,drag);
            }
            current.manualUntil=Time.unscaledTime+.36f;
            note=drag?"Dragging · release to drop":
                current.progress<.25f?"Applying pressure":current.progress<.72f?"Dressing wound":"Securing dressing";
            return true;
        }
        // Use the posed upper sleeve, not the pack strap. The client has the
        // same patient link but does not own the server's treatment case.
        internal static bool SleevePoint(Person medic,out V point){
            point=default;
            var patient=medic.assisting?.patient;
            if(patient==null&&AirNetwork.Client&&medic.assistingId!=0&&
               AirNetwork.copies.TryGetValue(medic.assistingId,out var actor))patient=actor.member;
            if(!Wounded(patient)||patient.team?.faction!=medic.team?.faction||
               patient.state!=State.Field||patient.rig==null||!patient.rig.Exists)return false;
            var rig=patient.rig;
            var root=rig.SightRoot;
            if(!root)return false;
            // Shoulder to elbow on the uniform palette. Prefer the medic's
            // right in a straight-on approach, avoiding swaps as the chest rises.
            V l=V.Lerp(rig.AirBone(4),rig.AirBone(5),.29f);
            V r=V.Lerp(rig.AirBone(10),rig.AirBone(11),.29f);
            V across=r-l;
            if(across.sqrMagnitude<.025f)return false;
            V from=root.InverseTransformPoint(medic.point+V.up*.63f);
            float side=V.Dot(from-(l+r)*.5f,across);
            bool right=Abs(side)<.028f?V.Dot(root.TransformDirection(across),medic.facing*V.right)>0:side>0;
            V sleeve=right?r:l;
            point=root.TransformPoint(sleeve+(from-sleeve).normalized*.054f);
            return (point-medic.point).sqrMagnitude<2.1f*2.1f;
        }
        internal static void AssistPose(Person p,ref Posture pose,float h,float now){
            var c=p.assisting;
            if(c==null||c.grip<=0)return;
            float blend=Ease(c.grip);
            if(!c.drag&&pose.plantedKnee>0)p.TreatmentBoot(ref pose,blend);
            var pt=Q.Inverse(p.facing)*(c.patient.point-p.point);
            pt.y+=c.drag?.59f:.46f;
            pt.y-=h;
            pt.z=Clamp(pt.z,.27f,.66f);
            pt.x=Clamp(pt.x,-.34f,.34f);
            if(c.drag){
                pose.pitch=Lerp(pose.pitch,33,blend);
                pose.nod=Lerp(pose.nod,8,blend);
                pose.brace=pose.release=pose.secure=blend;
                pose.leftGoal=pt+new V(-.104f,.024f,0);
                pose.rightGoal=pt+new V(.104f,0,0);
                pose.leftFacing=Q.Euler(53,24,82);
                pose.rightFacing=Q.Euler(51,-19,-74);
                return;
            }
            // Keep the planted leg loaded while the medic sits back. Brace
            // with one hand, retrieve the dressing with the other and settle
            // back onto it. The last reach ends before the case is released.
            var beat=new CareStroke(c.progress);
            blend*=1-beat.finish;
            float offer=beat.fetch,pressure=beat.press;
            float returnArc=4*offer*(1-offer);
            pose.pitch=Lerp(pose.pitch,41+3*pressure-6*offer,blend);
            pose.nod=Lerp(pose.nod,15+5*offer+2*beat.tuck,blend);
            pose.twist+=blend*(7*offer-3*beat.sweep);
            pose.lean+=blend*(3*offer-2*beat.tuck);
            pose.brace=pose.release=pose.secure=blend;
            pose.leftGoal=pt+new V(-.108f+.024f*beat.sweep,.03f-.007f*pressure,.004f);
            V press=pt+new V(.055f+.051f*beat.sweep-.022f*beat.tuck,.018f-.017f*pressure+.026f*beat.tuck,-.023f);
            if(SleevePoint(p,out var sleeve)){
                V local=Q.Inverse(p.facing)*(sleeve-p.point);
                press=new V(Clamp(local.x,-.29f,.35f)+.012f*beat.sweep-.009f*beat.tuck,
                    Clamp(local.y-h,-.32f,.34f)-.012f*pressure+.014f*beat.tuck,Clamp(local.z,.24f,.66f));
            }
            pose.rightGoal=V.Lerp(press,new V(.137f,.131f,.271f),offer)
                +new V(.063f,.064f,0)*returnArc;
            pose.leftFacing=Q.Euler(51,23+7*beat.sweep,80);
            pose.rightFacing=Q.Euler(46+8*pressure-37*offer,-18+13*beat.sweep-19*offer,-74+52*offer+18*beat.tuck);
            pose.openLeft=.51f*blend;
            pose.openRight=(.77f-.65f*offer-.32f*beat.tuck)*blend;
        }
    }
    internal sealed partial class Person {
        internal GlobalPosition guardPoint;
        internal float guardReturn;
        internal void TreatmentBoot(ref Posture pose,float grip){
            if(swing==1||pace>.08f)return;
            // The rear boot stays rolled for the whole treatment. The walk
            // pivot is 114 mm forward, but the toe tread extends to 214 mm.
            // Project the extra length onto the cached support normal.
            V n=Q.Inverse(facing)*(rightBoot.roll*V.up);
            if(n.y<.77f)return;
            float sink=-V.Dot(n,pose.rotR*new V(0,.021f,.100f));
            pose.footR.y+=grip*pose.plantedKnee*Max(0,sink)/n.y;
        }
        void GuardPosition(float now){
            if(guardReturn>now&&!directControlled&&!FieldMedical.Busy(this)&&team.alarm<=now&&
               !Follows&&(guardPoint-boots).sqrMagnitude>.18f){
                meeting=guardPoint;advancing=false;return;
            }
            guardReturn=0;meeting=boots;advancing=regaining=false;
        }
        internal void PullTo(V floor,V toward){
            var turn=toward.sqrMagnitude>.01f?Q.RotateTowards(facing,Q.LookRotation(-toward),16):facing;
            CatchTow(floor,turn,Time.time);
            boots=meeting=floor.ToGlobalPosition();
            facing=turn;
            Feet(boots.AsVector3(),facing,.116f,-.084f);
            if(injury!=null&&legReach>0&&Time.time<patientPadAt)AlignPatientFeet(true);
            SyncBody(point+V.up*.645f);
        }
        void AssistStep(float now,float dt){
            var c=assisting;
            var target=c.patient.boots;
            V face=Flat(target-boots);
            bool pull=c.drag&&c.grip>.94f;
            var move=pull?Flat(c.cover-boots):face;
            float d=move.magnitude;
            float speed=Min(pull?1.05f:2.3f,Max(0,d-(pull?.1f:.74f))*2.04f);
            if(pull||d<1.4f){
                if(face.sqrMagnitude>.01f)facing=Q.RotateTowards(facing,Q.LookRotation(face),dt*183);
            }
            stancePlan=!pull&&c.grip>0?FiringPose.Kneel:FiringPose.Free;
            Advance(move.normalized,speed,dt,pull);
            PoseWalk(now,dt,c.grip*(pull?.47f:.72f),0);
            SyncBody(point+V.up*.645f);
        }
    }
}
