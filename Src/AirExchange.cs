using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Gear {
        internal bool moved;
        internal void LockMag(){
            moved=false;
            mag.SetLocalPositionAndRotation(feed,Q.identity);
            AirObjects.Set(mag,true);
            if(cover)cover.localRotation=Q.identity;
        }
        internal void ReloadPose(ref Posture p,V gun,Q rot,Q torso,V pelvis){
            var cargo=p.exchange;
            float t=cargo.progress;
            moved=true;
            bool drum=job==Job.Grenadier;
            bool big=job==Job.Marksman;
            bool spent=cargo.spent;
            bool assisted=cargo.partner&&p.fromHelper.sqrMagnitude>.001f;
            float help=assisted?E(.43f,.554f,t)*(1-E(.596f,.672f,t)):0;
            float open=heavy?E(.083f,.188f,t)*(1-E(.766f,.829f,t)):0;
            if(cover)cover.localRotation=Q.Euler(88*open,0,0);
            V baseGrip=gun+rot*grip;
            V slot=gun+rot*feed;
            // Slide before rotating. An item turns in the gloved hand only once
            // it is clear of its well. Pouch sockets follow the torso, even running.
            V extraction=drum?new V(-.143f,-.082f,.009f):heavy?new V(.019f,-.106f,.007f):
                new V(-.012f,big?-.123f:-.132f,.006f);
            V clear=slot+rot*extraction;
            V pouch=pelvis+torso*new V(-.221f,drum?.048f:.065f,.096f);
            V stow=pouch+torso*new V(0,.014f,.04f);
            if(help>0)stow=V.Lerp(stow,gun+rot*new V(.179f,-.114f,.064f),help);
            float outWell=E(.219f,.305f,t)*(1-E(.643f,.732f,t));
            float outHand=E(.297f,.43f,t)*(1-E(assisted?.578f:.528f,.649f,t));
            V guide=torso*new V(Lerp(-.172f,.021f,help),.064f,.033f)*Sin(PI*outHand);
            V pos=V.Lerp(V.Lerp(slot,clear,outWell),stow,outHand)+guide;
            Q packet=torso*Q.Euler(spent?-12:-4,drum?-22:-5,-8);
            Q held=Q.Slerp(rot,packet,outHand);
            bool visible=cargo.mounted>=0||cargo.hand>=0;
            V offered=pos;
            if(assisted&&t>=.437f&&t<.59f){
                float meet=E(.437f,.556f,t);
                pos=V.Lerp(p.fromHelper,offered,meet)+V.up*(.048f*Sin(PI*meet));
                held=Q.Slerp(rot,held,meet);
            }
            if(visible){
                Q inv=Q.Inverse(rot);
                mag.SetLocalPositionAndRotation(inv*(pos-gun),inv*held);
            }
            AirObjects.Set(mag,visible);
            // Brace a large box by the base. Fingers close around the rib on
            // the small magazines. The drum is met on the left side.
            var handle=drum? new V(-.079f,-.034f,.005f):heavy?new V(-.073f,-.034f,.005f):
                        big?new V(-.019f,-.053f,-.002f):new V(-.011f,-.055f,.012f);
            var gripR=held*(drum?Q.Euler(17,5,26):heavy?Q.Euler(-3,79,70):Q.Euler(-2,3,7));
            V touch=offered+held*handle;
            float reach=E(.042f,heavy?.204f:.212f,t);
            V hand=V.Lerp(baseGrip,touch,reach)+torso*new V(-.081f,.019f,.039f)*Sin(reach*PI);
            Q pose=Q.Slerp(rot,gripR,reach);
            if(heavy&&t<.214f){
                float reachLatch=E(.025f,.089f,t)*(1-E(.152f,.213f,t));
                V tab=gun+rot*(new V(-.036f,.148f,.193f)+Q.Euler(88*open,0,0)*new V(0,.009f,-.151f));
                hand=V.Lerp(hand,tab,reachLatch)+rot*new V(-.071f,.007f,.007f)*Sin(reachLatch*PI);
                pose=Q.Slerp(pose,rot*Q.Euler(2,-46,-16),reachLatch);
            }
            if(!assisted&&t>.424f&&t<.542f){
                float pluck=E(.424f,.47f,t)*(1-E(.49f,.541f,t));
                hand+=torso*new V(0,-.05f,.003f)*pluck;
            }
            if(heavy&&t>.727f){
                float latch=E(.727f,.783f,t)*(1-E(.815f,.867f,t));
                V bar=gun+rot*(new V(-.021f,.148f,.193f)+Q.Euler(88*open,0,0)*new V(0,.012f,-.114f));
                hand=V.Lerp(hand,bar,latch)+rot*new V(-.06f,0,0)*Sin(PI*latch);
                pose=Q.Slerp(pose,rot*Q.Euler(16,-4,-39),latch);
            }
            if(spent){
                float bolt=E(heavy?.82f:.733f,.848f,t)*(1-E(.875f,.937f,t));
                float stroke=E(.835f,.876f,t)*(1-E(.876f,.93f,t));
                V pull=drum?new V(-.069f,.091f,.147f):new V(-.051f,.109f,.137f-.091f*stroke);
                hand=V.Lerp(hand,gun+rot*pull,bolt)+rot*new V(-.075f,0,0)*Sin(PI*bolt);
                pose=Q.Slerp(pose,rot*Q.Euler(6,-16,7),bolt);
            }
            float ret=E(spent?.873f:heavy?.798f:.736f,spent?.978f:.937f,t);
            float arch=Sin(PI*ret);
            p.brace=E(.017f,.077f,t)*(1-ret);
            p.leftGoal=hand+torso*new V(-.063f,0,.04f)*arch;
            p.leftFacing=pose;
            p.openLeft=Max(Sin(PI*reach)*.54f,arch*.52f);
        }
    }
}
