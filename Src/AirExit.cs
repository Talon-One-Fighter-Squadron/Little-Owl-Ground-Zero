using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        internal V center;
        internal Q facing;
        internal float pace;
        int takeFoot;
        bool stepping,waitBySeat;
        internal bool WaitingToMerge=>state==State.Rise&&waitBySeat;
        float deckHeight,pushSpan;
        V heel,other;
        Q heelRot,otherRot;
        static readonly Q rear=Q.Euler(0,180,0);
        internal void StartExit(){
            spoken=0;takeFoot=0;pushStride=false;
            center=rest;facing=restYaw;pace=0;state=State.Rise;time=0;stepping=false;waitBySeat=false;heldStep=0;
        }
        internal void OnDeck(float now,float dt,bool free,float ahead){
            if(state==State.Rise){
                float scale=RiseSeconds;
                // If the file stops mid-rise, stay by the bench until the
                // preceding soldier moves. Never step through a waiting back.
                float transfer=scale*.66f;
                if(on.streaming&&!free&&time<=transfer)waitBySeat=true;
                if(free||time>.11f){
                    // After a stop give the row ahead room for both its first
                    // stride and the rest of our turn before leaving the bench.
                    bool hold=on.streaming&&time<=transfer&&
                        (ahead<.72f||waitBySeat&&(!free||ahead<1.54f));
                    time=hold?Min(transfer,time+dt):time+dt;
                }
                float u=Clamp01(time/scale);
                Once(0,u>.14f,(id&1)==0?Noise.Buckle0:Noise.Buckle1,.321f);
                Once(1,u>.32f,Noise.Cloth,.227f);
                Once(2,u>.745f,Noise.Deck0,.277f);
                Once(5,u>.979f,Noise.Deck2,.322f);
                if(u<1){ChangeSeat(now,u);return;}
                // Preserve the remainder of the render frame. Losing it can
                // stop the hips for nearly one tick as the state changes.
                dt=Clamp(time-scale,0,dt);
                spokeAt=now-dt;
                pace=free?StrideEnd*E(.96f,1.55f,ahead):0;
                lastSpeed=pace;
                lastFoot=on.cabin.Toward(slot);
                swing=0;step=0;haveStride=false;
                ChangeSeat(spokeAt,1);
                state=State.Aisle;time=0;
                if(dt<.0001f)return;
            }
            float lane=on.cabin.PathX(slot);
            float desired=free?((on.walkOut?1.62f:2.07f)+(on.streaming?.059f:.125f)*Sin(seed*.81f))*E(.91f,1.45f,ahead):0;
            float walkScale=on.RampTimeScale;
            if(walkScale<1){
                // Ease down through the last stride to meet the ~1.66 m/s
                // runout on the ground without braking at the lip.
                desired*=Lerp(.87f,1,E(.32f,1.11f,center.z-on.endZ))/walkScale;
            }else if(on.walkOut&&center.z<on.endZ+.76f)desired*=.83f;
            if(on.streaming)desired=on.Approach(this,now,center.z-on.LeaveZ,desired);
            pace=MoveTowards(pace,desired,dt*(desired>pace?3.6f:5.8f)/(walkScale*walkScale));
            if(on.roping&&center.z<on.LeaveZ+.71f)pace=Min(pace,Lerp(.61f,1.69f,E(0,.708f,center.z-on.LeaveZ)));
            float advance=Min(pace*dt,Max(0,ahead-.825f));
            float limit=Min(center.z,free?on.LaunchLimit(this,now):on.LeaveZ+.34f);
            center.z=Max(limit,center.z-advance);
            float across=Clamp((lane-center.x)*2.73f,-.88f,.88f)*Clamp01(pace*1.36f);
            across*=E(0,.315f,now-spokeAt);
            center.x+=across*dt;
            center=on.PelvisPath(center);
            facing=Q.RotateTowards(facing,rear,dt*163);
            if(center.z<on.cabin.sill)state=State.Ramp;
            float remaining=center.z-on.LeaveZ;
            float h=WalkHeight(pace,on.cabin==Cabin.Ibis?.24f:.04f);
            var pose=new Posture{
                time=now+seed,look=5.5f*Sin(1.51f*now+seed),nod=7f+3*Sin(seed*.99f+now*2.36f),
                pitch=3.5f,lean=.87f*Sin(seed+now*1.4f)+on.sway.x*4
            };
            WalkFeet(ref pose,center,facing,V.back*pace+V.right*across,dt,pace,ref h,outbound:true);
            V weight=pose.shift*E(.76f,1.57f,remaining)*E(0,.32f,now-spokeAt);
            // Reach the full weight transfer only after clearing the seat.
            // Settle into the planted jump step before leaving the ramp.
            float pelvisFade=E(0,.34f,now-spokeAt)*E(.13f,1.03f,remaining);
            pose.advance*=pelvisFade;
            pose.waist*=pelvisFade;
            pose.footL-=weight;
            pose.footR-=weight;
            float carry=E(0,.21f,now-spokeAt);
            if(carry<1){
                // Keep the shoulders, the pack and both grips together as
                // the walk takes over from the turn out of the seat.
                var from=SeatedPose(now,on.sway);
                pose.pitch=Lerp(from.pitch+5.27f,pose.pitch,carry);
                pose.lean=Lerp(from.lean,pose.lean,carry);
                pose.twist=Lerp(from.twist,pose.twist,carry);
                pose.look=Lerp(on.cabin.Toward(slot)*7,pose.look,carry);
                pose.nod=Lerp(from.nod,pose.nod,carry);
                pose.stride*=carry;
                pose.motion*=carry;
            }
            if(!on.walkOut){
                pose.secure=E(5.05f,3.42f,remaining)*E(0,.408f,now-spokeAt);
                Once(3,pose.secure>.48f,Noise.Sling,.304f);
                pose.straps=E(3.64f,2.26f,remaining)*carry;
                pose.nod+=9*Sin(pose.secure*PI);
                pose.twist-=8*Sin(pose.secure*PI);
            }
            if(on.roping)LeadIn(ref pose,remaining,ref h,ref weight);
                else if(remaining<.732f){
                bool plant=!free||(!on.HasGap(now)&&!on.ShortGap(now));
                heldStep=MoveTowards(heldStep,plant?1:0,dt*(plant?4.62f:6.4f));
                PushOff(ref pose,remaining,ref h);
                if(heldStep>0)PauseStep(ref pose,ref h);
            }
            SetDeck(ref pose,center+V.up*h+facing*weight,facing);
            if(free&&remaining<=.0001f&&on.HasGap(now))StepClear();
        }
        void PushOff(ref Posture p,float remaining,ref float h){
            bool jump=!on.walkOut;
            float bend=E(.665f,.224f,remaining);
            float press=InverseLerp(.224f,0,remaining);
            float rise=press*press*(1.45f-.45f*press);
            // Load the knee while the last swing is still completing. Feet
            // stay in aircraft space as the hips lower and drive upward.
            float prior=h;
            float low=(on.cabin==Cabin.Ibis?.658f:.681f)+(jump?0:.053f);
            h=Lerp(h,low,bend)+rise*(jump?.148f:.051f);
            p.footL.y+=prior-h;p.footR.y+=prior-h;
            p.pitch+=jump?10*bend-14*rise:4*bend-3*rise;
            p.nod+=5*Sin(PI*bend);
            if(!stepping){
                if(remaining>.268f&&(swing!=0||remaining>.515f))return;
                stepping=true;
                // A hold or a very uneven frame can interrupt the usual
                // cadence. In that case use the leg that actually has support.
                takeFoot=swing==0&&lastFoot!=0?(int)lastFoot:
                    swing!=0?-swing:(p.footL.z>p.footR.z?-1:1);
                pushSpan=Max(.02f,remaining);
                var sole=takeFoot<0?leftBoot:rightBoot;
                heel=sole.pos;heelRot=Q.Inverse(facing)*sole.facing;
                other=center+V.up*h+facing*(takeFoot>0?p.footL:p.footR);
                otherRot=takeFoot<0?p.rotR:p.rotL;
            }
            float w=InverseLerp(pushSpan,0,remaining);
            // Roll over the heel, then push through the ball of the foot.
            // The contact point stays planted all the way to the last frame.
            V pad=on.Project(heel,out var slope);
            float angle=FootPitch(heel.z-center.z,heel.z-center.z,1,false,0);
            angle=Lerp(angle,(jump?19:13)*E(.22f,0,remaining),E(.31f,.17f,remaining));
            Q shoe=slope*facing*heelRot;
            Q roll=Q.Euler(angle,0,0);
            V anchor=pad+shoe*RollAnkle(roll,angle);
            V kick=V.Lerp(other,center+facing*new V(-takeFoot*.114f,0,jump?.243f:.207f)+V.up*(jump?.348f:.171f),E(0,1,w));
            kick.y+=(jump?.076f:.059f)*Sin(PI*w);
            Q inv=Q.Inverse(facing);
            Q kickQ=Q.Slerp(otherRot,Q.Euler(jump?22:2,-takeFoot*7,0),E(0,.90f,w));
            V hip=center+V.up*h;
            V leg=inv*(anchor-hip),free=inv*(kick-hip);
            Q planted=inv*shoe*roll;
            if(takeFoot<0){p.footL=leg;p.footR=free;p.rotL=planted;p.rotR=kickQ;}
            else{p.footR=leg;p.footL=free;p.rotR=planted;p.rotL=kickQ;}
            p.lean+=takeFoot*3.2f*Sin(PI*w);
        }
        Posture priorDeck;
        void PauseStep(ref Posture pose,ref float h){
            // The pilot can pause on the hinge. Finish the plant, don't hold
            // the raised knee for several seconds while waiting for the signal.
            float w=Ease(heldStep);
            float height=Lerp(h,.692f+.004f*Sin(Time.time*3f+seed),w);
            for(int k=-1;k<=1;k+=2){
                float z=Max(on.LeaveZ+.057f,center.z+(k==takeFoot?-.086f:.175f));
                V landing=on.Project(new V(center.x-k*.116f,0,z),out var slope);
                V foot=Q.Inverse(facing)*(landing+slope*V.up*.103f-center-height*V.up);
                Q rot=Q.Inverse(facing)*slope*facing*Q.Euler(0,k*5,0);
                if(k<0){pose.footL=V.Lerp(pose.footL,foot,w);pose.rotL=Q.Slerp(pose.rotL,rot,w);}
                else {pose.footR=V.Lerp(pose.footR,foot,w);pose.rotR=Q.Slerp(pose.rotR,rot,w);}
            }
            h=height;
            pose.pitch=Lerp(pose.pitch,10.68f+Sin(Time.time*2f+seed),w);
            pose.look=Lerp(pose.look,11*Sin(Time.time*.89f+seed),w);
        }
        void SetBoots(V from,Q yaw,Posture p){
            swing=0;step=0;
            leftBoot.pos=from+yaw*(p.footL-p.rotL*V.up*.103f);
            rightBoot.pos=from+yaw*(p.footR-p.rotR*V.up*.103f);
            leftBoot.pos=Surface(leftBoot.pos+V.up*.75f,out leftBoot.roll);
            rightBoot.pos=Surface(rightBoot.pos+V.up*.75f,out rightBoot.roll);
            leftBoot.facing=yaw*p.rotL;rightBoot.facing=yaw*p.rotR;
            lastFoot=0;
        }
        void SetDeck(ref Posture p,V hip,Q dir){
            atRest=false;
            // The hinged ramp has its own moving surface. Its live marker and
            // the climbing handoff are already expressed in aircraft space.
            if(hip.z>on.cabin.sill+.42f&&state!=State.Climb)on.InBay(rig,hip,dir);
            else{
                Transform t=on.plane.transform;
                rig.Place(t.TransformPoint(hip),t.rotation*dir);
            }
            rig.AirPose(ref p);
            priorDeck=p;
        }
        float spokeAt;
        float heldStep;
        // Reciprocal changes preserve the planted footprints in ChangeSeat.
        internal float RiseSeconds=>(1.67f+.091f*Sin(seed*.72f))*on.RampTimeScale;
        float StrideEnd=>on.walkOut?1.078f/on.RampTimeScale:1.23f;
        void ChangeSeat(float now,float u){
            // Root translation follows the planted foot until weight transfers.
            // One foot reaches into the aisle, the other pushes off by the seat.
            var p=SeatedPose(now,on.sway);
            int inward=on.cabin.Toward(slot);
            float unbuckle=E(.143f,.306f,u);
            float forward=E(.234f,.596f,u);
            float lift=E(.303f,.67f,u);
            float lean=E(.144f,.359f,u)*(1-E(.36f,.654f,u));
            float turn=E(.443f,.962f,u);
            // The hip must be over the first foothold before the sole
            // bears weight. The foot nearest the bench pushes away last.
            float join=E(.422f,.966f,u);
            float lateral=Min(.48f,Abs(on.cabin.PathX(slot)-rest.x)-.226f);
            if(on.cabin==Cabin.Ibis)lateral-=.073f;
            center=rest+restYaw*V.forward*(forward*.226f+join*lateral);
            // Integrated push from the trailing leg. Match both velocity and
            // foot phase at the handover to the locomotion solver.
            float move=InverseLerp(.54f,1,u);
            float length=StrideEnd*RiseSeconds*.46f*.5f;
            // Turn into the space vacated by the previous row before the
            // pack swings through the next passenger's shoulder.
            float slip=(on.cabin==Cabin.Ibis?.188f:.133f)*E(.09f,.375f,u)*(1-E(.61f,.983f,u));
            center.z-=length*move*move+slip;
            float stride=E(.71f,1,u);
            float height=Lerp(.54f,on.cabin==Cabin.Ibis?.737f:.766f,lift)-lean*.017f;
            height=Lerp(height,on.cabin==Cabin.Ibis?.791f:.811f,stride);
            height+=.012f*Sin(PI*stride);
            deckHeight=height;
            facing=Q.Slerp(restYaw,rear,turn);
            p.pitch+=lean*23+lift*5.27f;
            p.lean+=inward*3.7f*Sin(PI*stride);
            p.nod+=13*E(0,.18f,u)*(1-E(.24f,.47f,u));
            p.look=Lerp(p.look,inward*(37-30*turn),E(.137f,.52f,u));
            p.twist+=inward*E(.28f,.51f,u)*(1-turn)*16;
            p.seat=1-.265f*unbuckle-.735f*lift;
            p.release=E(.017f,.168f,u)*(1-E(.247f,.41f,u));
            p.rightGoal=new V(.028f,.064f,.226f);
            p.rightFacing=Q.Euler(44,-15,-21);
            // Push off the seat edge with the free hand while keeping the
            // pistol grip closed. The palm follows the actual hinge rail.
            p.brace=E(.226f,.37f,u)*(1-E(.391f,.592f,u));
            p.leftGoal=Q.Inverse(facing)*(rest+restYaw*new V(-.198f,.487f,.226f)-center-V.up*height);
            p.leftFacing=Q.Inverse(facing)*restYaw*Q.Euler(61,15,0);
            for(int k=-1;k<=1;k+=2){
                V foot=k<0?p.footL:p.footR;
                Q boot=k<0?p.rotL:p.rotR;
                V start=rest+restYaw*(foot+V.up*.54f);
                bool first=k==-inward;
                float swing=first?E(.447f,.759f,u):E(.742f,.996f,u);
                float gather=E(.199f,.339f,u);
                V prep=rest+restYaw*new V(k*.139f,.1055f,first?.268f:.31f)-V.forward*.073f;
                V end=rest+restYaw*V.forward*(lateral+.226f)+rear*new V(k*.096f,.1055f,first?length*.623f:length+.202f);
                V planted=V.Lerp(V.Lerp(start,prep,gather),end,swing)+V.up*(.013f*Sin(gather*PI)+.106f*Sin(swing*PI));
                V ankle=Q.Inverse(facing)*(planted-center-V.up*height);
                Q r=Q.Inverse(facing)*Q.Slerp(restYaw*boot,rear*Q.Euler(0,k*6,0),swing);
                // Finish the turn with the toes of the trailing foot and
                // the heel of the new supporting foot already taking load.
                // Save the flat footprint, independent of the boot angle.
                if(u>=1){
                    ref Sole sole=ref(k<0?ref leftBoot:ref rightBoot);
                    sole.pos=on.Project(end,out sole.roll);
                    sole.facing=rear*Q.Euler(0,k*6,0);
                }
                if(u>.867f){
                    float trail=planted.z-center.z;
                    float angle=FootPitch(trail,trail,0,false,0)*E(.867f,.99f,u);
                    if(u>=1)angle*=E(.13f,1.12f,pace);
                    V pivot=V.forward*(angle>0?.114f:-.073f)-V.up*.103f;
                    Q rolled=r*Q.Euler(angle,0,0);
                    ankle+=r*pivot-rolled*pivot;
                    r=rolled;
                }
                if(k<0){p.footL=ankle;p.rotL=r;}else {p.footR=ankle;p.rotR=r;}
            }
            SetDeck(ref p,center+V.up*height,facing);
        }
        void StepClear(){
            var deck=on;
            // CanGo is sampled. Recheck the live skids on the final stride.
            if(deck.walkOut&&PassengerExit.Rider(this)&&(!deck.Grounded||deck.plane.rb.linearVelocity.sqrMagnitude>2.56f)){
                deck.StandDown();return;
            }
            // A held B request and a pilot's combined dispatch share this
            // final physical check. A changed hover never becomes a jump.
            if(!deck.walkOut&&PassengerExit.RiderOrCrew(this)){
                bool ready=deck.roping
                    ?deck.lowering!=null&&deck.lowering.Status(deck)==null&&deck.lowering.Available
                    :deck.PassengerJumpClear();
                if(!ready||PassengerRope.KeepSeat(this)){deck.StandDown();return;}
            }
            Transform plane=deck.plane.transform;
            V hip=rig.Root.position,foot=plane.TransformPoint(center);
            if(!Claim(deck.plane,hip)){deck.stopped=true;deck.Notify("Team unavailable");return;}
            deck.StepAcross(this);
            Q yaw=rig.Root.rotation;
            V exitVelocity=deck.plane.rb.GetPointVelocity(hip)+yaw*V.forward*(pace+.475f);
            V heading=V.ProjectOnPlane(yaw*V.forward,V.up).normalized;
            int lane=deck.cabin.Lane(slot);
            SplitLane(deck);
            if(!deck.walkOut)deck.RememberExit(Time.time);
            float bias=deck.cabin.lanes==1?Sin(id*2.14f)*.23f:lane==0?.32f:-.32f;
            deck.Depart(this);
            facing=Q.LookRotation(heading);
            time=0;
            if(deck.walkOut){
                if(Transport.Support(foot+.51f*V.up,1.44f,out var ground,out _))foot=ground;
                Dismount(foot,heading,yaw);
                deck.RememberPassenger(this,exitFloor.ToLocalPosition());
                return;
            }
            if(deck.roping){TakeLine(deck,hip,yaw);return;}
            Jump(hip,yaw,exitVelocity+V.up*1.92f+yaw*V.right*bias,deck.plane.GetWindVelocity());
            Foley(Noise.Tug,.331f);
        }
    }
}
