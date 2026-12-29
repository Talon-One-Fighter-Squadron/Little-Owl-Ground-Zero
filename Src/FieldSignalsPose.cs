using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        // Feed the existing left and right IK goals. No separate Animator,
        // no bones on the wire and no changes to the walk or footing solver.
        internal static bool Pose(Person owner,ref Posture p,float now,float dt){
            var k=owner.signals;
            bool live=k.tool!=0;
            if(!live&&k.blend<=0)return false;
            if(FieldMedical.Busy(owner)||owner.RaisingOrder||owner.Follows||owner.stores.changing||
               owner.stationKeeping||owner.ride||owner.van!=null||owner.collect!=null){
                k.blend=0;HideHand(k);return false;
            }
            byte tool=live?k.tool:k.lastTool;
            k.blend=MoveTowards(k.blend,live?1:0,dt*(live?4.7f:6.18f));
            if(k.blend<=0)return false;
            float amount=Person.Ease(k.blend);
            var delta=Q.Inverse(owner.facing)*k.direction;
            float yaw=Clamp(Atan2(delta.x,delta.z)*Rad2Deg,-79,79);
            float pitch=Clamp(-Asin(Clamp(delta.y,-1,1))*Rad2Deg,-49,45);
            k.yaw=MoveTowards(k.yaw,yaw,220*dt);
            k.pitch=MoveTowards(k.pitch,pitch,180*dt);
            p.twist=Lerp(p.twist,k.yaw*.45f,amount);
            p.look=Lerp(p.look,k.yaw*.55f,amount);
            p.nod=Lerp(p.nod,k.pitch-p.pitch,amount);
            p.brace=amount;
            if(tool==Guide||tool==Lower){
                bool descend=tool==Lower;
                // Broad beckoning over the shoulder to acquire the pilot.
                // Change to two symmetrical down strokes on short final.
                float beat=now*(descend?5.2f:4.1f)+owner.seed;
                float f=.5f+.5f*Sin(beat),s=Sin(beat-1.2f);
                p.secure=amount;
                p.openLeft=.92f*amount;
                if(descend){
                    p.release=amount;p.openRight=p.openLeft;
                    float spread=.48f+.047f*f;
                    p.leftGoal=new V(-spread,.244f+.367f*f,.205f+.042f*s);
                    p.rightGoal=new V(spread,.244f+.367f*f,.205f+.042f*s);
                    p.leftFacing=Q.Euler(22-28*f,-52,-82);
                    p.rightFacing=Q.Euler(22-28*f,52,82);
                }else{
                    p.leftGoal=new V(-.31f+.134f*s,.674f+.205f*f,.174f+.094f*s);
                    p.leftFacing=Q.Euler(-61-18*f,28*s,16*s);
                    p.lean-=3.4f*amount*f;
                }
            }else if(tool==Laser){
                p.secure=p.release=amount;
                Q face=Q.Euler(k.pitch,k.yaw,0);
                Q torso=Q.Euler(p.pitch,p.twist,p.lean-12.6f*owner.lean);
                p.line=amount;p.eyeFrame=face*Rider.AtSight;
                V anchor=Rider.GazeRest(torso,p.eyeFrame)+face*new V(0,-.004f,.119f);
                if(FieldStand.Distance(owner)>=0){
                    p.nod=18*amount;p.line=0;
                    face=Q.Euler(21,0,-3);
                    anchor=new V(.026f,.291f,.327f);
                    p.leftGoal=anchor+face*new V(-.078f,-.009f,0);
                    p.rightGoal=anchor+face*new V(.078f,-.009f,0);
                    p.leftFacing=p.rightFacing=face;p.openLeft=p.openRight=.15f;
                }else{
                    p.leftGoal=anchor+face*DesignatorLeft;
                    p.rightGoal=anchor+face*DesignatorRight;
                    p.leftFacing=p.rightFacing=face;
                    p.openRight=p.openLeft=0;
                }
            }else if(tool==Medic){
                p.leftGoal=new V(-.195f,.342f,.368f);
                p.leftFacing=Q.Euler(-8,62,2);
                p.nod=Lerp(p.nod,27,amount);
            }else{
                float offset=now-k.release;
                bool high=tool==Smoke||k.auto;
                float draw=Person.E(high?-.264f:-.297f,-.135f,offset);
                float fling=Person.E(-.135f,.053f,offset);
                float home=Person.E(.082f,.365f,offset);
                float swing=Sin(PI*fling);
                V ready=new V(-.246f,.372f,.32f);
                V start=V.Lerp(ready,high?new V(-.394f,.655f,-.105f):new V(-.36f,.215f,.111f),draw);
                V follow=high?new V(-.137f,.432f,.541f):new V(-.161f,.409f,.539f);
                V wrist=V.Lerp(start,follow,fling)+V.up*(high?.182f:-.04f)*swing;
                p.leftGoal=V.Lerp(wrist,ready,home);
                p.leftFacing=Q.Euler(-19+(high?-54:18)*(draw-fling)+(high?24:-17)*(fling-home),
                    58-46*(draw-home),-11-15*(fling-home));
                p.openLeft=.87f*Person.E(-.024f,.037f,offset)*(1-home);
                p.twist+=amount*(high?13:8)*(draw-2*fling+home);
            }
            if(live)Present(k,ref p);
            return true;
        }
        static void HideHand(Kit k){
            if(k.hand){
                byte shown=k.shownProp;
                Recycle(shown,k.hand);
            }
            k.hand=null;k.handColour=0;
        }
        internal static void Present(Kit k,ref Posture p){
            if(k.tool==0||k.tool>Medic||k.owner==FieldControl.local||p.brace<.47f||p.openLeft>.45f||
                k.owner.state!=State.Field||FieldMedical.Busy(k.owner)||
                !InHand(k.owner,k.tool)){
                HideHand(k);return;
            }
            byte prop=k.tool==Laser&&FieldStand.Distance(k.owner)>=0?Handset:k.tool;
            if(k.hand&&k.shownProp!=prop)HideHand(k);
            if(!k.hand){
                var kit=k.owner.rig.kit;
                if(kit==null||!kit.body)return;
                k.shownProp=prop;k.hand=Borrow(prop,kit.body.parent);
                if(!k.hand)return;
            }
            if(k.tool==Smoke&&k.handColour!=k.Colour)Band(k.hand,k.handColour=k.Colour,0);
            Q q=p.leftFacing;
            V hand=p.leftGoal;
            if(prop==Handset)hand-=q*new V(-.078f,-.009f,0);
            else if(k.tool==Laser)hand-=q*DesignatorLeft;
            else if(k.tool==Medic){
                q*=Q.Euler(0,-60,0);
                hand+=q*new V(.106f,.043f,.001f);
            }
            else q*=Q.Euler(11,-55,4);
            k.hand.SetLocalPositionAndRotation(hand,q);
        }
    }
}
