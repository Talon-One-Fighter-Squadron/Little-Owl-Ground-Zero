using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        void ToStation(float now,float dt){
            V away=Flat(meeting-boots);
            var peer=crew.gun==this?crew.hand:crew.gun;
            V toward=peer!=null&&peer.state!=State.Gone?Flat(peer.boots-boots):new V(0,0,99);
            float gap=toward.magnitude;
            if(!crew.Walk&&gap<1.63f&&away.sqrMagnitude>.023f){
                V normal=toward/Max(.01f,gap);
                float cross=V.Dot(normal,away);
                if(cross>0&&gap-cross<.765f){
                    float push=1-E(.784f,1.63f,gap);
                    V alt=new V(normal.z,0,-normal.x);
                    if(V.Dot(alt,away)<-.088f)alt=-alt;
                    away-=normal*Min(cross,cross*push+.096f);
                    away+=alt*push*Min(1.21f,cross+.52f);
                }
            }
            float d=away.magnitude;
            bool moving=crew.mode==CrewMode.Move;
            bool carry=crew.Walk;
            float aimAt=Clamp01(1-d/.38f);
            float cap=moving?2.52f:carry?1.92f:2.82f;
            float request=Min(cap,d*(carry?7.54f:3.72f));
            if(!carry&&d<.092f)request=0;
            if(moving)request=Min(2.48f,d*16f);
            if(carry){
                // Side step around the moving wheel. Reversing starts as a
                // backward step so neither person turns through their partner.
                float speed=Min(moving?2.86f:1.95f,request);
                pace=MoveTowards(pace,speed,dt*(speed>pace?5.24f:7.62f));
                travelDir=away.normalized;
                float moved=Min(d,OpenStride(travelDir,pace*dt,true));
                V dest=point+travelDir*moved;
                if(d>.007f&&GunStand.At(dest,out var ground,out _)){
                    distance+=moved;
                    boots=ground.ToGlobalPosition();
                }
                facing=Q.RotateTowards(facing,Q.LookRotation(prefer),dt*144);
                aimAt=0;
            }
            else if(d>.168f)Advance(away.normalized,request,dt);
            else{
                // Small, controlled adjustments without pirouetting round a slot.
                pace=MoveTowards(pace,request,dt*(request>pace?3.7f:7.81f));
                travelDir=away.normalized;
                float moved=Min(d,OpenStride(travelDir,pace*dt,true));
                V stepTo=point+travelDir*moved;
                if(d>.023f&&GunStand.At(stepTo,out var ground,out _)){
                    distance+=moved;
                    boots=ground.ToGlobalPosition();
                }
            }
            if(gap<.70f&&V.Dot(direction,toward)>.01f&&d>.138f)
                pace=Min(pace,.372f);
            if(aimAt>0){
                V dir=Flat(prefer);
                if(dir.sqrMagnitude>.001f)
                    facing=Q.RotateTowards(facing,Q.LookRotation(dir),dt*(145+34*aimAt)*aimAt);
            }
            bool gun=crew.gun==this;
            float bend=gun?E(.235f,.835f,crew.elapsed):E(.13f,.747f,crew.elapsed);
            // The gunner stays in a high crouch on the wheeled mount.
            // The telescoping post follows that posture as the muzzle rises.
            float readyAt=gun?(crew.cart?.578f:crew.elevated?.82f:1):.94f;
            tuck=MoveTowards(tuck,bend*(1-E(.04f,.69f,crew.rolling))*readyAt,dt*1.87f);
            wantShoulder=gun&&crew.elapsed>.475f&&crew.rolling<.3f;
            if(gun&&!crew.CanFire){
                V stow=crew.heading*V.forward;
                // On losing the contact the gunner must lower the weapon
                // before packing. The stand does not reset elevation for them.
                gaze=gaze.sqrMagnitude<.001f?stow:V.RotateTowards(gaze,stow,dt*101*Deg2Rad,0);
            }
            if(Deployed&&focus!=null)Aim(now,dt);
            PoseWalk(now,dt,tuck,gun?0:6*Sin(now*1.51f+seed));
            if(Deployed&&focus!=null)FireAfterPose(now);
        }
        float scanAssist;
        Q watchFrame=Q.identity;
        void CrewPose(ref Posture p,float height,float dt,Crew incoming=null){
            Crew crew=incoming??this.crew;
            if(crew==null||(!crew.Live&&!crew.WaitAtRest))return; 
            bool powered=crew.gun==this;
            float u=crew.elapsed,ride=crew.rolling;
            Q inv=Q.Inverse(facing);
            V anchor=point+V.up*height;
            V Local(V at)=>inv*(at-anchor);
            Q frame=inv*crew.heading;
            V support=Local(crew.pivot);
            if(powered){
                float set=crew.mount;
                if(crew.Feeding)p.fromHelper=Local(crew.hand.rig.kit.body.TransformPoint(Crew.Spare));
                if(crew.cart&&set<1){
                    // Keep the gun outboard until the wheel and yoke pass.
                    // Both hands follow the spades through the reverse path too.
                    float raise=E(.37f,.56f,u),align=E(.54f,.785f,u);
                    p.shoulder=raise;
                    p.seating=p.handheld=p.line=0;
                    p.cheek=V.zero;
                    V over=V.Lerp(new V(-.125f,.385f,.014f),new V(.080f,.181f,-.084f),align);
                    p.inHand=support+frame*over+V.up*(.026f*Sin(PI*align));
                    p.aim=frame*Q.Euler(-4+2*align,-9*(1-align),0);
                }
                if(set<=0){crew.slide=MoveTowards(crew.slide,0,dt*1.4f);return;}
                Q aim=inv*Q.LookRotation(gaze.sqrMagnitude>.001f?gaze:crew.heading*V.forward);
                aim=Q.RotateTowards(frame,aim,73);
                if(stores.changing)aim=Q.Slerp(aim,frame*Q.Euler(-4,0,-8),E(0,.116f,stores.progress)*(1-E(.875f,1,stores.progress)));
                Q stored=frame*Q.Euler(5,0,0);
                float carry=E(.019f,.492f,ride);
                aim=Q.Slerp(aim,stored,carry);
                float recoil=punch>0?punch*E(0,.033f,Time.time-reportAt):0;
                aim=Q.AngleAxis((crew.cart?-3.75f:-2.7f)*recoil,V.right)*aim;
                V contact=support-aim*crew.Fulcrum;
                if(crew.cart)contact-=aim*V.forward*(.045f*recoil);
                float swing=Sin(PI*set);
                p.shoulder=Max(set,p.shoulder);
                p.inHand=V.Lerp(p.inHand,contact,set);
                if(!crew.cart)p.inHand+=new V(.022f,.108f,.025f)*swing;
                p.aim=Q.Slerp(p.aim,aim,set);
                p.pitch=Lerp(p.pitch,18.6f+2.1f*Sin(seed+p.time)+1.45f*recoil,set*(1-carry));
                p.twist=Lerp(p.twist,-3.2f,set*(1-carry));
                p.nod=Lerp(p.nod,-4+11*swing,set*(1-carry));
                p.pitch=Lerp(p.pitch,11+2.1f*p.motion,carry);
                float loading=stores.changing?E(0,.126f,stores.progress)*(1-E(.854f,1,stores.progress)):0;
                SettleBehind(ref p,support,aim,set*(1-carry)*(1-loading),dt);
                p.inHand+=V.up*(crew.slide*set);
                if(ride>0){
                    float undo=E(.004f,.143f,ride);
                    p.brace=undo;
                    p.leftGoal=new V(-.222f,.123f,.279f)+new V(0,.042f,.08f)*p.stride;
                    p.leftFacing=Q.Euler(-2,28,15);
                    p.openLeft=undo;
                    float grasp=E(.294f,.833f,ride);
                    V handle=V.Lerp(new V(.278f,.097f,.117f),new V(.245f,.056f,-.165f),grasp);
                    p.release=undo;
                    p.rightGoal=handle+V.right*(.101f*Sin(grasp*PI));
                    p.rightFacing=Q.Slerp(Q.Euler(8,-23,12),Q.Euler(78,4,22),grasp);
                    p.openRight=undo*(1-E(.62f,.855f,ride));
                }
            }else{
                float sling=E(.008f,.193f,u);
                p.secure=Max(p.secure,sling);
                p.trail*=1-sling;
                float back=E(.01f,.159f,u);
                if(back<=0)return;
                // Face the folded unit as it clears the pouch and settles by the
                // gun. Return the helping hand to the belt between actions.
                float swing=E(.165f,.736f,u);
                p.twist=Lerp(p.twist,-37f+42*swing,back*(1-ride));
                p.pitch+=back*(1-ride)*(4+18*Sin(PI*swing));
                p.nod+=back*(1-ride)*(6+9*Sin(PI*u));
                // One joint drives the yoke and the supporting hand. Its
                // endpoints are the actual pack socket and the terrain pivot.
                Q body=Q.Euler(p.pitch,p.twist,p.lean);
                var hinge=new V(0,.101f,-.003f)+body*GunStand.Shoulder(crew.cart);
                float turn=Sin(PI*swing);
                // Swing the closed bogie around the twisting torso. Ease back
                // in before crossing the gunner, then open the wheels.
                V arc=crew.cart?body*new V(-.44f*(1-E(.45f,.79f,swing)),.055f,-.045f)+V.up*.055f:
                    new V(-.099f,.167f,.043f);
                crew.sweep=V.Lerp(hinge,support,swing)+arc*turn;
                crew.swing=Q.Slerp(body,frame,swing)*(crew.cart?Q.Euler(2*turn,0,-8*turn):Q.Euler(7*turn,0,16*turn));
                var latch=crew.sweep+crew.swing*new V(.022f,-.109f,-.014f);
                var weapon=crew.gun.rig.kit;
                var box=crew.cart?weapon.cover:weapon.mag;
                // Rest at the carriage, below and outside the sights.
                V rest=support+frame*new V(.205f,-.122f,-.067f);
                V belt=rest;
                float load=E(.742f,.972f,u);
                V aid=V.Lerp(latch,belt,load);
                if(crew.Feeding){
                    float t=crew.gun.stores.progress;
                    // Leave the old box before it swings toward the gunner. Pick
                    // the next one up at the side webbing and guide it home.
                    V seat=Local(crew.pivot)+frame*new V(.157f,-.046f,-.066f);
                    V pocket=Local(rig.kit.body.TransformPoint(Crew.Spare))+frame*Crew.LoaderGrip;
                    float fetch=crew.cart?E(.396f,.555f,t):E(.179f,.408f,t);
                    if(!crew.cart&&t>=.437f&&t<.63f)
                        belt=Local(box.TransformPoint(Crew.LoaderGrip));
                    aid=V.Lerp(V.Lerp(belt,seat,E(.135f,.213f,t)),pocket,fetch);
                    aid+=new V(-.071f,.018f,.043f)*Sin(PI*fetch);
                    if(crew.cart){
                        float track=E(.481f,.564f,t)-E(.824f,.929f,t);
                        var handle=box.TransformPoint(new V(.024f,.006f,-.079f));
                        if(FieldControl.LoaderHandle(crew.gun,out V localHandle))handle=localHandle;
                        aid=V.Lerp(belt,Local(handle),track);
                    }else if(t>=.437f){
                        var bracePoint=rest;
                        aid=V.Lerp(V.Lerp(aid,belt,E(.437f,.457f,t)),bracePoint,E(.533f,.628f,t));
                    }
                    p.nod+=7*Sin(PI*fetch);
                }
                float scan=E(.784f,1,u)*(1-ride);
                bool following=!crew.Feeding&&crew.gun.gaze.sqrMagnitude>.12f;
                if(following){
                    V see=inv*crew.gun.gaze;
                    Q look=Q.Euler(-Asin(Clamp(see.y,-.16f,.825f))*Rad2Deg,Clamp(Atan2(see.x,see.z)*Rad2Deg,-60,25),0)*Rider.AtSight;
                    watchFrame=scanAssist==0?look:Q.RotateTowards(watchFrame,look,dt*116);
                }
                // Let the loader turn to the feed tray instead of snapping
                // from a high contact to the box as the gun starts a reload.
                scanAssist=MoveTowards(scanAssist,following?1:0,dt*(following?2.48f:2.97f));
                p.eyeFrame=watchFrame;
                p.line=scan*Ease(scanAssist)*.825f;
                float hold=E(.009f,.155f,ride);
                p.brace=back;
                float grip=E(.262f,.83f,ride);
                var trail=V.Lerp(new V(-.26f,.118f,.146f),new V(-.245f,.056f,-.165f),grip);
                p.leftGoal=V.Lerp(aid,trail,hold);
                p.leftFacing=Q.Slerp(Q.Euler(3,25,15),Q.Euler(78,-4,-22),grip);
                p.openLeft=hold*(1-E(.63f,.846f,ride));
                float cross=E(.203f,.44f,u);
                p.release=cross;
                p.rightGoal=V.Lerp(new V(.196f,.226f,.257f),support+frame*new V(.156f,-.089f,-.129f),E(.433f,.76f,u));
                p.rightFacing=Q.Euler(7,-44,5);
                p.rightGoal=V.Lerp(p.rightGoal,new V(.232f,.118f,.266f)+new V(0,.034f,-.049f)*p.stride,hold);
                p.openRight=hold;
            }
        }
    }
}
