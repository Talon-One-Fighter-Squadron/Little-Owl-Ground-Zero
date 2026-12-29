using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        // Torso and grip start to move on the step. Only the normal Look
        // state, sight contact and current firing lane can authorize a shot.
        float coverBlend,raiseBlend,releaseAt=-99,shiftAt=-99,turnIntoCover;
        float guardAmount=>Ease(coverBlend);
        bool CrossStep=>shelter==Shelter.Lean||shelter==Shelter.Hide||shelter==Shelter.Wait;
        void CrossAtEdge(V delta,float now,float dt,ref float speed){
            if(observed==null)return;
            V front=Flat(observed.last-boots);
            if(front.sqrMagnitude>.01f)
                facing=Q.RotateTowards(facing,Q.LookRotation(front),dt*173);
            if(shelter==Shelter.Wait||delta.sqrMagnitude<.0078f){speed=0;return;}
            // Stop on the planted foot instead of spending the last metre
            // easing asymptotically into position. Brake before a reversal.
            float maxSpeed=(shelter==Shelter.Hide?1.29f:1.18f)+.071f*Sin(seed);
            float easeIn=.18f+.82f*E(.036f,.181f,now-shiftAt);
            speed=Min(maxSpeed*easeIn,Sqrt(Max(0,7.3f*(delta.magnitude-.074f))));
        }
        bool SwingSet(){
            V across=facing*V.right;
            return swing==0&&V.Dot(rightBoot.pos-leftBoot.pos,across)>.335f;
        }
        void GuardStep(float now,float dt,ref float amount,ref float crouch){
            float before=now-shiftAt;
            if(shelter==Shelter.Lean){
                // Head and shoulder arrive just before the outside boot.
                float inset=Flat(edge-boots).magnitude;
                float reach=overTop?E(.02f,.33f,before):E(.84f,.14f,inset);
                amount=peekSide*reach*.76f;
                if(!overTop)crouch=Lerp(.344f,.306f,reach);
            }else if(!overTop){
                if(shelter==Shelter.Wait)crouch=Max(fear*.78f,lowRest?.43f:.105f+.032f*Sin(seed+now*2.13f));
                if(shelter==Shelter.Hide)crouch=Max(fear*.92f,.28f);
            }
        }
        void GuardPose(ref Posture p,float dt,float now){
            bool eligible=!stationKeeping&&collect==null&&van==null&&!ride&&pull<=0&&selectedTube==null&&!rig.kit.heavy;
            bool stay=eligible&&Sheltered;
            bool pass=eligible&&!stay&&now<releaseAt;
            float up=0;
            if(stay){
                if(shelter==Shelter.Look)up=1;
                if(shelter==Shelter.Lean){
                    float end=Flat(edge-boots).magnitude;
                    up=overTop?.51f:E(.834f,.151f,end);
                }
            }else if(pass)up=.82f;
            float strength=(stay||pass)&&!stores.changing?1:0;
            coverBlend=MoveTowards(coverBlend,strength,dt*(strength>0?3.9f:3.32f));
            raiseBlend=MoveTowards(raiseBlend,up,dt*(up>raiseBlend?3.36f:2.74f));
            float weight=guardAmount;
            float rising=Ease(raiseBlend);
            p.guard=weight;
            p.lift=rising;
            float side=peekSide;
            if(shelter==Shelter.Hide)side*=-.62f;
            else if(shelter!=Shelter.Lean)side=0;
            turnIntoCover=MoveTowards(turnIntoCover,side,dt*5.91f);
            float shift=turnIntoCover*weight;
            // Preserve the world-space foot contacts. The ankle solver already
            // accounts for slope, stride and hip height.
            float arc=Sin(PI*rising);
            p.lean-=shift*(1.2f+.9f*arc);
            p.pitch=Lerp(p.pitch,Min(19.2f,p.pitch)+2.1f*arc,weight);
            p.twist=Lerp(p.twist,p.twist*.35f+8.1f+9.7f*rising+3.4f*shift,weight);
            p.nod-=weight*(p.pitch*.76f+1.5f*arc);
            p.look+=shift*6.6f-weight*p.twist*.89f;
        }
    }
}
