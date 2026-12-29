using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class FieldArms {
        // First-person sockets in prop space. The wrist angles rotate about
        // the grasp, so the hand stays seated as the item turns or sways.
        void GripTools(V at,float draw,float open,float primeReach,float pullPin,float age,
                       float sweep,float bounce,float eased,ref V a,ref V b,ref Q support,ref Q turn){
            Q prop=turn;
            if(active==HandItem.Laser){
                FitWorkingHand();
                fingers.Optic();triggerHand.Optic();
                a=at+prop*new V(-.081f,.005f,-.006f);
                b=at+prop*new V( .081f,.005f,-.006f);
                support=turn=prop*Q.Euler(-67,0,0);
                return;
            }
            bool smoke=active==HandItem.Smoke;
            bool stick=active==HandItem.Chem;
            // Put the thin rod against the curled fingertips. A cylindrical
            // can fills the palm, while the beacon sits below its switch.
            V grasp=smoke?new V(-.003f,-.009f,.001f):
                stick?new V(-.016f,-.026f,-.008f):new V(-.002f,-.013f,-.003f);
            a=at+prop*(grasp+new V(-.017f,-.007f,-.012f)*open);
            support=prop*Q.Euler(3-6*draw+12*open,(stick?10:5)+14*open,-3-13*open);
            float curl=smoke?.066f:0;
            float flex=Lerp(curl,.97f,open);
            if(flex>0||openGlove){fingers.Flex(flex);openGlove=flex>0;}

            // Lead with the index finger. Move its crook onto the pull
            // ring before separating the wrists, then let the arm drop.
            float back=Smooth(.128f,.311f,age);
            float away=Smooth(-.256f,-.087f,age)*(1-back);
            float follow=Smooth(-.104f,.091f,age)*(1-back);
            if(workingHand)triggerHand.Flex((smoke?.59f:.32f)*away);
            V free=new V(.146f+.016f*sweep+.029f*follow,-.211f+.006f*bounce-.072f*follow-.42f*eased,
                .353f-.033f*follow+.034f*away);
            Q balance=Q.Euler(10+12*follow,-23+14*away,-24+21*follow);
            if(!smoke){
                // Keep the free hand low, clear of the beacon and stick.
                // Neither small item has a pin to pull.
                float stow=Max(eased,SmoothStep(0,1,empty));
                b=free+new V(-.042f,-.042f-.27f*stow,.012f)*(1-away);
                turn=balance;
                return;
            }
            V socket=new V(.037f,.072f,-.012f);
            V hook=new V(-.015f,.027f,.036f);
            Q grip=prop*Q.Euler(-4,-61,-34);
            V pinch=at+prop*socket-grip*hook;
            V ready=pinch+prop*new V(.041f,-.026f,-.019f);
            V pullFrom=pinch+prop*new V(.057f,-.009f,-.041f)*pullPin;
            float separate=Smooth(-.229f,-.106f,age);
            V pulled=V.Lerp(pullFrom,free,separate);
            Q pulledAngle=Q.Slerp(grip,balance,separate);
            float action=Clamp01(primeReach+pullPin)*(1-back);
            b=V.Lerp(ready,pulled,action);
            turn=Q.Slerp(prop*Q.Euler(2,-46,-26),pulledAngle,action);
            if(ring){
                bool show=pullPin<1||age<-.164f;
                AirObjects.Set(ring,show);
                if(show){
                    ring.localPosition=pullPin>0
                        ?V.Lerp(socket,Q.Inverse(prop)*(b+turn*hook-at),Smooth(-.275f,-.260f,age))
                        :socket;
                    ring.localRotation=Q.Euler(18*pullPin,0,31*pullPin);
                }
            }
        }
    }
}
