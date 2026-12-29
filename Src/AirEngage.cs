using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Team {
        internal bool working;
        internal float checkedAt;
        internal void Plan(Surroundings world,float now){
            nextPlan=now+.185f+.014f*((id+decisions)%5);
            checkedAt=now;
            if(!Muster())return;
            decisions++;
            if(!faction){Orders(now);return;}
            Monitor(world,now);
            Orders(now);
            working=false;
            // A ready crew gets first choice. A hand reaching for the
            // stand or feeding it cannot also cover a separate lane.
            var first=pair?.gun;
            var at=first!=null&&sectionAT?.team==this&&HasSupport(now)?sectionAT:null;
            if(at!=null&&!FieldMedical.Busy(at)){
                at.Presence(now);at.Choose(now);
                if(at.role==Job.Scout)at.ScanPost(now);
                working=at.focus!=null||at.selectedTube!=null;
            }
            for(int i=-1;i<members.Length;i++){
                var s=i<0?first:members[(i+decisions)&3];
                if(s==null||s==at||i>=0&&s==first||s.state!=State.Field||!s.body||s.on||s.vaulting||FieldMedical.Busy(s))continue;
                s.Presence(now);
                s.Choose(now);
                if(s.role==Job.Scout)s.ScanPost(now);
                if(s.focus!=null||s.selectedTube!=null)working=true;
            }
        }
    }
    internal sealed partial class Person {
        // Excess targets belong to individual shooters in the same file.
        // Resolve once per normal decision, never per candidate or frame.
        Unit assignedContact;
        Unit PickMark(){
            ref var order=ref team.goal;
            var pool=order.volley;
            if(pool==null||order.spacing>=pool.Length)return order.target;
            int index=order.offset;
            foreach(var p in team.members){
                if(p==this)break;
                if(p!=null&&p.state!=State.Gone)index+=order.spacing;
            }
            var mark=pool[index%pool.Length];
            if(mark==order.target)return mark;
            return mark&&!mark.disabled&&mark.isActiveAndEnabled&&mark.NetworkHQ&&mark.NetworkHQ!=team.faction&&
                mark.NetworkHQ.faction&&!FactionHelper.EmptyOrNoFactionOrNeutral(mark.NetworkHQ.faction.factionName)&&
                team.faction.GetTrackingData(mark.persistentID)!=null?mark:order.target;
        }
        internal Candidate focus;
        internal Contact track;
        internal float actAt,changeAt,traceAt,restUntil,lastLost=-99,blockedAt=-1,attending=-99;
        internal int changes,bursts,halted,shotsDenied,left;
        internal V tell,predicted;
        internal float shoulderUntil;
        internal bool observe,assignedStand;
        internal int denies;
        bool maskedTrack;
        internal float actionRange,aimError;
        internal bool Follows=>focus!=null&&track!=null&&track.source==focus;
        internal void Unwatch(){
            if(focus==null)return;
            focus.assigned=Max(0,focus.assigned-1);
            if(assignedStand)focus.crews=Max(0,focus.crews-1);
            if(focus.settingCannon==this)focus.settingCannon=null;
            lastLost=Time.time;
            assignedStand=observe=maskedTrack=false;
            left=0;focus=null;track=null;wantShoulder=false;
            blockedAt=-1;denies=0;
        }
        internal bool CanAddress(Contact c,float now,Arm a,out float score,bool seekPost=false){
            score=-1;
            var u=c.source;
            if(u==null||now-c.updated>.497f||!u.Valid(team.faction)||c.confidence<.27f||u.tier>=5||u.unit is Ship)return false;
            if(u.equipment&&(!u.Emplacement(team,now)||a.light))return false;
            bool keep=u==focus;
            if(u.flying&&a.fuse&&crew!=null&&crew.Live&&!crew.Missing&&Flat(crew.hand.boots-boots).sqrMagnitude<18*18&&
                (crew.Busy||now>=postNext)&&now-crew.next>-.11f&&CanView(Eye,u.unit,c.last.ToLocalPosition()))u.preferCartUntil=now+.472f;
            if(u.flying&&a.belt&&!a.fuse&&(!Deployed&&now<u.preferCartUntil||now<u.cartOnBearing))return false;
            if(u.tier>=3&&a.light||a.lob&&u.flying)return false;
            V v=c.last-boots;
            float r=v.magnitude;
            bool live=crew!=null&&crew.Live&&!crew.Missing;
            if(r<a.min||r>a.max||a.fuse&&!live||u.Endangers(team.faction,now))return false;
            if(a.belt&&!live&&(r>219||u.flying))return false;
            float scale=1;
            if(u.flying){
                // A nearby helicopter is a rifle contact. Leave fast passes
                // and distant aircraft to the dedicated air-defence crews.
                if(a.light&&(!u.helicopter||r>215f||c.speed.sqrMagnitude>49f*49f))return false;
                if(c.speed.sqrMagnitude>(a.fuse?104*104:69*69))return false;
                if(v.y>r*(a.belt?.818f:.879f)||v.y<r*-.49f)return false;
                if(a.belt&&!live)return false;
                scale=a.fuse?1.85f:a.light?.46f:role==Job.Marksman?.59f:1.28f;
            }else if(a.fuse)scale=.48f;
            else if(a.light)scale=u.tier<2?.88f:.46f;
            if(live&&a.belt&&crew.Busy&&!crew.Walk&&V.Dot(crew.heading*V.forward,Flat(v).normalized)<.932f)return false;
            if(live&&a.belt&&team.guardPost&&V.Dot(team.script.sector,Flat(v).normalized)<.932f)return false;
            if(u.flying&&a.fuse&&Deployed&&crew.CanFire&&!crew.depart&&now<u.preferCartUntil&&CanView(Eye,u.unit,c.last.ToLocalPosition()))u.cartOnBearing=now+.39f;
            // Do not let the covering gun occupy the only emplacement
            // reservation while the folding cannon arrives. Only one crew
            // may take over and the cover continues until it is on bearing.
            bool relief=a.fuse&&u.flying&&u.crews==1&&u.settingCannon==null&&live;
            if(!keep&&!seekPost&&!relief&&(u.assigned>=u.Limit||a.belt&&u.crews>=1))return false;
            float proximity=1-E(30,a.max,r);
            float attack=team.incoming==u&&team.alarm>now?3.9f:now-u.sinceFire<2.33f?.735f:0;
            float danger=u.armed?.92f:.43f;
            float route=assignedContact==u.unit?(team.goal.directFire?12f:1.72f):0;
            if(route==0&&(team.goal.field||team.goal.fixedPoint)){
                V path=Flat(team.goal.At-point);
                route=.48f*Max(0,V.Dot(path.normalized,Flat(v).normalized));
            }
            float lockIn=keep?(now-changeAt<2.23f?1.32f:.56f):0;
            float share=.47f*(u.assigned-(keep?1:0));
            score=(danger+proximity+attack+route+lockIn)*(.39f+.61f*scale)*(.66f+c.confidence*.34f)-share;
            return score>0;
        }
        internal void Choose(float now){
            if(directControlled||rangeSafe)return;
            assignedContact=PickMark();
            if(laneUntil>0)CheckLane(now);
            if(!team.guardPost)ShelterPlan(now);
            if(launcher!=TubeRole.None&&ReviewTube(now)){LeaveShelter(now);Unwatch();return;}
            if(crew!=null&&crew.gun==this&&crew.Busy&&stores.Dry&&!stores.changing)crew.Finish(now);
            if(collect!=null||stores.Dry||team.order==Instruction.Recall||team.order==Instruction.Ride||
                crew!=null&&(crew.Busy&&crew.hand==this||crew.Walk||crew.depart||crew.mode==CrewMode.Recover)){
                Unwatch();return;
            }
            var a=Armament;
            if(stores.hot)stores.Cool(now);
            Contact pick=null;
            float best=0;
            V eye=Eye;
            // A rifleman can keep his own sight picture between the team's
            // rotating scans. Use his normal visibility check once, in place
            // of testing the whole list every time a different pair looks.
            Contact checkedTrack=null;
            // A direct order and the vehicle currently hitting us can
            // interrupt a commitment. A momentary obstruction cannot fire
            // the weapon or turn a threat report into confirmed sight.
            bool ordered=team.goal.directFire&&assignedContact&&assignedContact!=focus?.unit;
            bool attacked=team.incoming!=null&&team.alarm>now&&team.incoming!=focus;
            bool urgent=ordered||attacked&&(team.incoming.unit is GroundVehicle||
                (focus?.equipment==true&&team.incoming.dismount!=null)||now-changeAt>1.04f);
            maskedTrack=false;
            if(Follows&&focus.Valid(team.faction)&&now-track.updated<.52f){
                checkedTrack=track;
                var at=focus.location.ToLocalPosition();
                if(CanView(eye,focus.unit,at)){
                    if(now-track.updated>.172f)track.See(focus,now,(at-eye).magnitude,this);
                    if(CanAddress(track,now,a,out float current)){
                        pick=track;best=current+(denies<2?.32f:0);
                    }
                }else if(!urgent&&denies<2&&now-attending<.379f&&
                         now-track.updated<.427f&&!a.fuse&&!focus.flying){
                    // Keep the last direction for one planning tick during
                    // a step, a duck or a teammate crossing our line.
                    maskedTrack=true;observe=false;return;
                }
            }
            bool prefer=pick!=null&&!urgent&&denies<2&&now-changeAt<2.06f+(id%5)*.178f;
            for(int i=0;!prefer&&i<team.memory.Length;i++){
                var c=team.memory[i];
                if(c==checkedTrack)continue;
                // Avoid snapping to another background emplacement between
                // glimpses. Never delay the initial acquisition, a new order,
                // an incoming threat or a clear shot at a moving target.
                if(c.source!=null&&c.source.equipment&&changes!=0&&c.source!=focus&&
                   now-changeAt<1.03f&&c.source!=team.incoming&&c.source.unit!=assignedContact&&
                   !a.fuse&&focus!=null&&focus.Valid(team.faction))continue;
                if(pick==track&&pick!=null&&urgent&&denies<2&&now-changeAt<2.06f&&
                   c.source!=team.incoming&&c.source?.unit!=assignedContact)continue;
                if(!CanAddress(c,now,a,out float value)||value<best)continue;
                if(!CanView(eye,c.source.unit,c.source.location.ToLocalPosition()))continue;
                best=value;pick=c;
            }
            if(pick==null){
                // A spotter may see over the edge of a hangar while the pair
                // cannot. Test a short step into view, never shoot on the report.
                if(a.belt&&crew!=null&&!crew.Busy&&!crew.Missing&&crew.Live&&!advancing&&!team.rallyCrew&&
                    !Follows&&!stores.changing&&!crew.hand.stores.changing&&now>=gapNext&&
                    now>crew.next&&now>lastLost+1.21f&&pace<.37f&&!Shifting(now)&&
                    Flat(crew.hand.boots-boots).sqrMagnitude<18*18){
                    for(int j=0;j<team.memory.Length;j++){
                        var heard=team.memory[j];
                        if(heard.source==null||heard.views<2||
                            !CanAddress(heard,now,a,out _,true)||CanView(eye,heard.source.unit,heard.last.ToLocalPosition()))continue;
                        TryOtherLane(heard,now,true);break;
                    }
                }
                if(!Sheltered&&Follows&&now-track.updated<.43f&&focus.Valid(team.faction)&&now>=gapNext&&
                    (a.belt?Deployed:pace<.41f))TryOtherLane(track,now,a.belt);
                Unwatch();
                if(crew!=null&&crew.gun==this&&crew.Busy&&!crew.Walk&&now-attending>1.49f)crew.Finish(now);
                if(now-lastLost>1.04f&&stores.Filled<=stores.capacity*.24f&&!stores.changing&&
                    stores.shots>0&&!stationKeeping)Reload();
                return;
            }
            if(pick.source!=focus){
                Unwatch();
                focus=pick.source;focus.assigned++;assignedStand=a.belt;
                if(assignedStand)focus.crews++;
                if(a.fuse)focus.settingCannon=this;
                changes++;team.changes++;changeAt=now;traceAt=now;
                actAt=now+.272f+.39f*Abs(Sin(seed*1.237f+changes))+.23f*fear;
                if(ready<.5f)actAt+=.127f;
                left=0;denies=0;
            }
            // We just confirmed this target ourselves. Do not inherit a
            // spotter's nearly expired timestamp and drop it on the next tick.
            if(now-pick.updated>.172f)pick.See(pick.source,now,(pick.source.location.ToLocalPosition()-eye).magnitude,this);
            track=pick;attending=now;track.followUntil=now+.48f;
            if(!a.belt&&(focus.armed||team.alarm>now||focus.unit==assignedContact)&&!Sheltered)
                FindCover(pick,now);
            if(stores.Filled==0&&!stores.changing&&(!a.belt||crew==null||!crew.Busy||Deployed))Reload(Deployed&&crew.Live);
            if(denies>=2&&now>=blockedAt+.193f&&!stores.changing){
                if(Sheltered){LeaveShelter(now);coverAgain=now+2.77f;}
                TryOtherLane(pick,now,a.belt);
            }
            if(a.belt&&!advancing&&!team.rallyCrew&&crew!=null&&crew.Live&&!crew.Missing&&!crew.Busy&&!stores.changing)
                PositionMount(pick,now);
        }
        internal void FieldStep(float now,float dt){
            if(team.guardPost&&!stationKeeping)GuardPosition(now);
            if(injury==null&&launcher!=TubeRole.None&&TubeStep(now,dt)){LeavePost();return;}
            V next=Flat(meeting-boots);
            watch=Max(0,watch-dt);
            fear=Max(0,fear-dt*.235f);
            bool engaged=injury==null&&Follows;
            // The goal vector is unchanged through Advance. Reuse the same
            // length for braking and the normalized direction of travel.
            float distanceSq=next.sqrMagnitude,distanceToGoal=next.magnitude;
            bool moving=distanceSq>.018f;
            bool lineUp=(ride||van!=null)&&now<checkQueue&&distanceSq<.42f;
            bool rampStep=lineUp&&ride&&ride.cabin!=null&&ride.cabin.HeloRamp;
            float desire=Min(advancing?marchSpeed:2.4f,distanceToGoal*(rampStep?2.52f:1.83f));
            if(engaged&&!Shifting(now)&&time>1.59f&&distanceSq<5.4f)desire=Min(desire,.97f);
            if(Sheltered)desire=Min(desire,shelter==Shelter.Enter?2.87f:shelter==Shelter.Lean?1.37f:2.14f);
            bool screening=false;
            if(beachBrace>0){
                if(time>6.3f||now-beachOff>8f||ride||van!=null||movedClear||team.order!=Instruction.Advance)beachBrace=0;
                else if(engaged&&moving&&time>=beachBrace&&!Sheltered&&!Shifting(now)&&!CrossStep&&!stores.changing){
                    V pointAt=Flat(track.last-boots);
                    if(pointAt.sqrMagnitude>1&&time<beachBrace+1.63f&&V.Dot(pointAt.normalized,next.normalized)>.642f){
                        screening=true;
                        facing=Q.RotateTowards(facing,Q.LookRotation(pointAt),dt*112);
                        desire=Min(desire,.842f);
                    }
                }
            }
            // Let the feet follow a clear walking line while the upper body
            // stays with a visible contact. Do not drag a sprint, a turn round
            // a blind corner, a mount or a vehicle transfer into an aimed walk.
            bool clearing=throughUntil>now&&throughUntil==seekUntil;
            if(!screening&&engaged&&moving&&advancing&&!regaining&&!ride&&van==null&&
               !Sheltered&&!CrossStep&&!managedKnee&&!stores.changing&&!maskedTrack&&
               !Armament.belt&&time>1.28f&&approachOver<=now&&clearOfEdge<=now&&
               (!Shifting(now)||clearing)&&team.order==Instruction.Advance&&denies<2&&
               now-track.updated<.418f&&!focus.flying&&now-blink>.15f){
                V view=Flat(track.last-boots);
                float forward=V.Dot(view,next);
                bool aligned=forward>0&&forward*forward>.36f*view.sqrMagnitude*distanceSq;
                // Resolve nearby formation adjustments with a planted side
                // step, instead of spinning away and snapping back to aim.
                if(view.sqrMagnitude>1f&&(aligned||distanceSq<5.8f&&V.Dot(direction,view)>0)){
                    var a=Armament;
                    screening=true;
                    facing=Q.RotateTowards(facing,Q.LookRotation(view),dt*127f);
                    freeAfter=now+.087f;
                    desire=Min(desire,aligned?(a.light?1.94f:a.lob?.86f:1.31f):1.01f);
                }
            }
            if(lineUp){
                facing=Q.RotateTowards(facing,Q.LookRotation(prefer),dt*179);
                // Carry the last walking step onto the open ramp. Still
                // slow to a stop at the queue mark if the aisle is busy.
                desire=Min(desire,rampStep?.95f:.61f);
            }
            // At map-scale float precision the last centimetres can keep
            // requesting sub-pixel steps forever on high refresh displays.
            // Brake onto the planted foot inside the walk's arrival tolerance.
            // Keep the natural stopping distance. Walking back to the position
            // at the start of a halt makes two unnecessary turns before aiming.
            bool freeStop=!ride&&van==null&&!Sheltered&&!advancing&&collect==null&&
                approachOver<=now&&clearOfEdge<=now&&!CrossStep;
            // Feet can already have cleared a short landing mark during
            // the last plant. Never circle back into the exit queue.
            bool past=freeStop&&time<1.45f&&!movedClear&&seekUntil<now&&
                distanceSq<1.18f*1.18f&&V.Dot(direction,next)<-.03f;
            bool braking=freeStop&&(past||distanceSq<.0144f);
            if(braking){desire=0;moving=false;}
            bool edgeStep=CrossStep;
            if(edgeStep)CrossAtEdge(next,now,dt,ref desire);
            bool adjusted=sideUntil>now&&sideUntil==seekUntil&&advancing;
            bool separate=now<freeAfter&&Shifting(now)&&!Sheltered&&(Follows||adjusted)&&!ride&&van==null;
            if(separate){
                V face=engaged?Flat(track.last-boots):sideBearing;
                if(adjusted&&V.Dot(face,sideBearing)<0f)face=sideBearing;
                if(face.sqrMagnitude>.01f)facing=Q.RotateTowards(facing,Q.LookRotation(face),dt*132);
                desire=Min(desire,adjusted&&engaged&&!Armament.belt?(Armament.light?1.63f:Armament.lob?.87f:1.26f):1.69f);
            }
            if(managedKnee){
                if(prone>.04f||knee>.83f)desire=0;
                else desire=Min(desire,Lerp(1.69f,.169f,knee));
            }
            if(injury!=null)desire=Min(desire,1.7f);
            Advance(desire>0&&distanceToGoal>V.kEpsilon?next/distanceToGoal:V.zero,desire,dt,lineUp||edgeStep||separate||screening);
            if(vaulting)return;
            if(braking&&!stationKeeping&&!edgeStep&&collect==null)meeting=boots;
            bool look=watch>0&&bearing.sqrMagnitude>.4f;
            float angle=0;
            if(look||engaged){
                V towards=engaged?Flat(track.last-boots).normalized:bearing;
                angle=V.SignedAngle(direction,towards,V.up);
                if(!edgeStep&&!ride&&van==null&&(engaged||!IsLow)&&(!moving&&pace<.7f||separate&&pace<.18f)&&towards.sqrMagnitude>.91f&&Abs(angle)>3)
                    facing=Q.RotateTowards(facing,Q.LookRotation(towards),dt*(engaged?161:73));
            }
            if(engaged)Aim(now,dt);
            float flinch=now>duckAt+.76f?0:shock*E(0,.149f,now-duckAt)*(1-E(.183f,.76f,now-duckAt));
            if(now>traceHold)standing=false;
            if(engaged||Sheltered||stancePlan!=FiringPose.Free||team.alarm>now||reactUntil>now)
                ChoosePost(now,moving,engaged);
            float settleAt=IsLow?.67f:0;
            float tuckTo=Max(settleAt,Max(Min(.38f,fear*.83f),flinch*.96f));
            if(!IsLow&&now>stirAt&&now<reactUntil&&pace>.3f)tuckTo=Max(tuckTo,.237f+.131f*Sin(seed));
            float sense=look||engaged?Clamp(angle*.59f,-32,32):
                onPost>0?Clamp(Sin(seed+now*.61f)*19f,-13f,13f):Sin(seed+now*1.92f)*7;
            if(Sheltered||lean!=0)ShelterMotion(now,dt,ref sense,ref tuckTo);
            tuck=MoveTowards(tuck,tuckTo,dt*(tuckTo>tuck?3.58f:Sheltered?2.56f:1.52f));
            glance=MoveTowards(glance,sense+flinch*dodge*7,dt*92);
        }
        internal void Aim(float now,float dt){
            if(!Follows||!focus.Valid(team.faction)||now-track.updated>.534f){
                Unwatch();return;
            }
            float age=now-track.updated;
            var a=Armament;
            V origin=ready>.48f?Nose:Eye;
            V pointSeen=track.last.ToLocalPosition()+track.speed*Min(.325f,age);
            var v=pointSeen-origin;
            actionRange=v.magnitude;
            if(actionRange<1){Unwatch();return;}
            float practice=E(.17f,1.54f,now-track.seenSince);
            float fraction=.58f+.374f*practice-.145f*fear;
            V aim=a.Aim(v,track.speed,fraction);
            predicted=aim.normalized;tell=pointSeen;
            float azimuth=V.Dot(direction,Flat(predicted).normalized);
            observe=!maskedTrack&&azimuth>.896f&&age<.429f;
            if(!Deployed){
                bool footwork=advancing&&!a.belt&&now<seekUntil&&(sideUntil==seekUntil||throughUntil==seekUntil);
                wantShoulder=(!Shifting(now)||footwork)&&azimuth>.803f&&pace<(a.light?2.41f:beachBrace>0&&time>=beachBrace-.21f?2.52f:role==Job.Marksman?1.66f:1.27f)&&
                    !(a.belt&&crew!=null&&crew.Live)&&!stores.changing;
            }
            if(wantShoulder)shoulderUntil=now+.57f+.049f*(id%6);
            if(gaze.sqrMagnitude<.26f)gaze=direction;
            float rate=(Deployed?77:a.light?134:111)*Deg2Rad;
            gaze=V.RotateTowards(gaze,predicted,rate*dt,0);
        }
        internal void FireAfterPose(float now){
            if(prone>0&&prone<.975f||managedKnee&&knee<.866f||Sheltered&&shelter!=Shelter.Look||!Follows||!observe||!wantShoulder||ready<.998f||now<actAt||now<restUntil||now<gripFire||
                stores.changing||stores.held||stores.hot||now-blink<.154f||stores.Filled==0)return;
            var a=Armament;
            if((a.fuse&&!Deployed)||a.belt&&!Deployed&&pace>.164f||pace>(a.light?2.25f:role==Job.Marksman?1.4f:.92f))return;
            float required=a.lob?.675f:a.light?.579f:Deployed?.51f:.284f;
            aimError=V.Angle(Vector,predicted);
            if(aimError>required||!rig.AtGlass())return;
            if(!CanView(Eye,focus.unit,tell)||focus.Endangers(team.faction,now)){
                halted++;observe=false;traceAt=now;actAt=now+.129f;
                return;
            }
            float spread=(1+.613f*fear+pace*.53f+.51f*(1-track.confidence))*(Deployed?.78f:a.belt?1.98f:tuck>.55f?.842f:1);
            bool shot=Discharge(focus.unit,now,spread);
            if(!shot){
                shotsDenied++;
                if(denies++==0)blockedAt=now;
                actAt=now+.147f+.097f*Abs(Sin(seed+now));return;
            }
            denies=0;blockedAt=-1;
            if(Sheltered)peekShots++;
            Flight.action.world.actions++;
            if(left==0){
                // Non-fused rounds have no explicit target in the native shot
                // event. Signal only a clear, fired burst at a live soldier.
                // Threat reuses the nearby grid and never grants a sighting.
                var receiver=focus?.dismount;
                if(receiver!=null&&receiver.body&&receiver.capturing&&now-receiver.heard>1.04f)
                    Flight.Threat(receiver.body,body,0);
                int length=a.sweep;
                if(a.belt&&!Deployed)length=2;
                left=Max(1,length-FloorToInt(Abs(Sin(seed+bursts*3.848f))*length*.39f));
                bursts++;
            }
            if(--left==0)restUntil=now+a.gap+a.rest*(.841f+.362f*Abs(Sin(seed*2+now)));
        }
    }
}
