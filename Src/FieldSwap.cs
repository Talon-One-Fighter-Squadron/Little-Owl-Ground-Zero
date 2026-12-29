using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N.Airborne {
    internal sealed partial class FieldArms {
        const float stowRate=8.72f;
        float swapRate;
        float DrawRate=>active==HandItem.Tube?5.2f:active==HandItem.Laser?7.1f:stowRate;

        // The rifle can fire 232 ms after selection. Keep the ordinary
        // stow and draw inside that window, including on long frames.
        void StepSwap(HandItem requested,float dt){
            bool stowing=requested!=active;
            if(!stowing&&swap<=0)return;
            float rate=stowing?stowRate:-DrawRate;
            // When the player reverses halfway through a reach, brake
            // within the time saved by starting from a partially tucked pose.
            if(swapRate!=0&&swapRate!=rate){
                float brake=Min(Abs(rate-swapRate)/610f,.75f*swap/stowRate);
                float used=Min(dt,brake);
                float next=used<brake?Lerp(swapRate,rate,used/brake):rate;
                swap=Clamp01(swap+.5f*(swapRate+next)*used);
                swapRate=swap>0&&swap<1?next:0;
                dt-=used;
                if(dt<=0)return;
            }
            if(stowing){
                float remaining=(1-swap)/stowRate;
                if(dt<remaining){swap+=dt*stowRate;swapRate=stowRate;return;}
                // Only instantiate the most recently requested model.
                // Carry the fraction of this frame past the hidden handoff.
                swap=1;swapRate=0;Select(requested);
                if(active!=requested)return;
                dt-=remaining;
            }
            swap=Max(0,swap-dt*DrawRate);
            swapRate=swap>0?-DrawRate:0;
        }

        // Fold the whole rig through low ready. Sockets, finger animation
        // and the working parts of the current tool stay in its own space.
        void Carry(V eye,Q view){
            if(swap<=0){root.SetPositionAndRotation(eye,view);return;}
            bool stock=active==HandItem.Weapon||active==HandItem.Tube;
            bool leftSide=active==HandItem.Chem||active==HandItem.Smoke||active==HandItem.IR;
            float side=leftSide?-1:1;
            float lead=swap*swap*(3-2*swap);
            float arc=4*lead*(1-lead);
            // The elbow tucks in before the muzzle dips. Hold the last
            // part of the drop for the lower edge of even a 100-degree view.
            float dip=swap*swap*(.24f+.76f*swap);
            float pitch=(.5f*FieldView.fieldOfView.Value+8)*dip;
            float tuck=.165f*dip+.012f*lead;
            if(active==HandItem.Tube)tuck+=.142f*dip*dip; // Clear the tall rear sight.
            V slide=new V(side*((stock?.026f:.017f)*arc+.042f*lead),
                -tuck,-.062f*lead+.014f*arc);
            Q turn=Q.Euler(pitch,side*(stock?-14:7)*lead,side*((stock?9:6)*arc+10*lead));
            root.SetPositionAndRotation(eye+view*slide,view*turn);
        }
    }
}
