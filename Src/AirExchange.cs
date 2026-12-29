using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Gear {
        internal bool moved;
        // Both rigs use the live magazine transform. Make the support hand
        // take the weight again before the firing hand can leave its grip.
        internal static float TernLeft(float t,bool spent,V fore,V socket,Q held,out V palm,out Q facing,out float mount){
            float reach=E(.014f,.196f,t)-E(.728f,spent?.804f:.928f,t);
            float arc=Sin(PI*reach);
            palm=V.Lerp(fore,socket+held*new V(-.006f,-.010f,.004f),reach)
                +new V(t>.728f?-.043f:-.066f,.003f,.013f)*arc;
            facing=Q.Slerp(Q.identity,held*Q.Euler(2,-7,8),reach)*Q.Euler(-8*arc,-13*arc,8*arc);
            mount=1-E(.021f,.133f,t)+E(spent?.753f:.814f,spent?.804f:.928f,t);
            return .72f*arc+.12f*reach;
        }
        internal static float TernRight(float t,float stroke,out V palm,out Q facing){
            float reach=E(.804f,.853f,t)-E(.900f,.996f,t);
            float clear=Sin(PI*reach);
            // Release at the rear stop so the hand clears the returning handle.
            palm=V.Lerp(TriggerGrip,HandleGrip(t>.900f?1:stroke),reach)
                +new V(.043f,.004f,.005f)*clear;
            facing=Q.Slerp(TriggerAngle,Q.Euler(7,14,19),reach)*Q.Euler(-9*clear,-7*clear,-6*clear);
            return .68f*clear;
        }
        internal void LockMag(){
            moved=false;
            mag.SetLocalPositionAndRotation(feed,Q.identity);
            AirObjects.Set(mag,true);
            if(cover)cover.SetLocalPositionAndRotation(SecondHome,Q.identity);
            if(tern){
                latchAt=LatchRest;
                if(latch)latch.localPosition=latchAt;
            }
        }
        internal void ReloadPose(ref Posture p,V gun,Q rot,Q torso,V pelvis){
            var cargo=p.exchange;
            float t=cargo.progress;
            moved=true;
            if(job==Job.Grenadier||job==Job.Cannon){
                RoundExchange(ref p,gun,rot,t);
                return;
            }
            bool big=job==Job.Marksman;
            bool spent=cargo.spent;
            bool assisted=cargo.partner&&p.fromHelper.sqrMagnitude>.001f;
            float help=assisted?E(.43f,.554f,t)*(1-E(.596f,.672f,t)):0;
            float open=heavy?FeedOpen(t):0;
            if(cover)cover.localRotation=Q.Euler(88*open,0,0);
            V baseGrip=gun+rot*grip;
            V slot=gun+rot*feed;
            // Slide before rotating. An item turns in the gloved hand only once
            // it is clear of its well. Pouch sockets follow the torso, even running.
            V extraction=heavy?new V(-.034f,-.100f,.007f):
                new V(-.012f,big?-.123f:-.132f,.006f);
            V clear=slot+rot*extraction;
            V pouch=pelvis+torso*new V(-.221f,.065f,.096f);
            V stow=pouch+torso*new V(0,.014f,.04f);
            if(help>0)stow=V.Lerp(stow,gun+rot*new V(-.064f,-.142f,.138f),help);
            float outWell=E(.219f,.305f,t)*(1-E(.643f,.732f,t));
            float outHand=E(.297f,.43f,t)*(1-E(assisted?.578f:.528f,.649f,t));
            V guide=torso*new V(Lerp(-.172f,.021f,help),.064f,.033f)*Sin(PI*outHand);
            V pos=V.Lerp(V.Lerp(slot,clear,outWell),stow,outHand)+guide;
            Q packet=torso*Q.Euler(spent?-12:-4,-5,-8);
            Q held=Q.Slerp(rot,packet,outHand);
            bool visible=cargo.mounted>=0||cargo.hand>=0;
            V offered=pos;
            if(assisted&&t>=.437f&&t<.59f){
                float meet=E(.437f,.556f,t);
                pos=V.Lerp(p.fromHelper,offered,meet)+rot*V.down*(.064f*Sin(PI*meet));
                held=Q.Slerp(rot,held,meet);
            }
            if(visible){
                Q inv=Q.Inverse(rot);
                mag.SetLocalPositionAndRotation(inv*(pos-gun),inv*held);
            }
            AirObjects.Set(mag,visible);
            if(heavy||section){
                // Solve from this frame's offered feed in the gun frame, even
                // when a loader is handing a fresh belt over from the side.
                Q local=Q.Inverse(rot);
                p.openLeft=SectionLeft(job,t,spent,grip,local*(offered-gun),local*held,
                    out var palm,out var facing,out _);
                p.brace=1;
                p.leftGoal=gun+rot*palm;
                p.leftFacing=rot*facing;
                return;
            }
            if(tern){
                var local=Q.Inverse(rot);
                p.openLeft=TernLeft(t,spent,grip,local*(offered-gun),local*held,out var palm,out var facing,out _);
                p.brace=1;
                p.leftGoal=gun+rot*palm;
                p.leftFacing=rot*facing;
                float travel=spent?Stroke(t):0;
                latchAt=Carriage(travel);
                if(latch)latch.localPosition=latchAt;
                if(spent&&t>.804f&&t<.996f){
                    p.openRight=TernRight(t,travel,out palm,out facing);
                    p.release=1;
                    p.rightGoal=gun+rot*palm;
                    p.rightFacing=rot*facing;
                }
                return;
            }
            // The Heron keeps its support hand on the short box while the
            // right hand operates the bolt.
            var gripR=held*Q.Euler(-2,3,7);
            V touch=offered+held*new V(-.012f,-.013f,.004f);
            float reach=E(.042f,.212f,t);
            V hand=V.Lerp(baseGrip,touch,reach)+torso*new V(-.081f,.019f,.039f)*Sin(reach*PI);
            Q pose=Q.Slerp(rot,gripR,reach);
            if(!assisted&&t>.424f&&t<.542f){
                float pluck=E(.424f,.47f,t)*(1-E(.49f,.541f,t));
                hand+=torso*new V(0,-.05f,.003f)*pluck;
            }
            if(spent){
                // Match the marksman's first-person lift, draw and close.
                // The distant weapon has a single, fixed mesh.
                float cycle=(t-.721f)*3.68f;
                float take=E(.04f,.22f,cycle)-E(.76f,.98f,cycle);
                if(take>0){
                    float lift=E(.204f,.302f,cycle)-E(.656f,.763f,cycle);
                    float back=E(.29f,.455f,cycle)-E(.482f,.674f,cycle);
                    V knob=new V(.009f,.103f,-.009f-.086f*back)+Q.Euler(0,0,46*lift)*new V(.068f,-.038f,0);
                    float arc=Sin(PI*take);
                    p.release=1;
                    p.rightGoal=gun+rot*(V.Lerp(HeronGrip,knob,take)+V.right*(.042f*arc));
                    p.rightFacing=rot*Q.Slerp(HeronAngle,Q.Euler(-11-14*lift,-16,18+19*lift),take);
                    p.openRight=.6f*arc;
                }
            }
            float ret=spent?E(.723f,.819f,t):E(.736f,.937f,t);
            float arch=Sin(PI*ret);
            p.brace=E(.017f,.077f,t)*(1-ret);
            p.leftGoal=hand+torso*new V(-.063f,0,.04f)*arch;
            p.leftFacing=pose;
            p.openLeft=Max(Sin(PI*reach)*.54f,arch*.52f);
        }
    }
}
