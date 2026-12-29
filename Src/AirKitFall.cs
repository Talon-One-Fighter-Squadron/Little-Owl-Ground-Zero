using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using M=UnityEngine.Matrix4x4;
using AH16N.Airborne;

namespace AH16N {
    internal sealed partial class Rider {
        bool kitFalls;
        V carriedMiddle;
        float gearSpan;
        // Retain collapsed arms and clothing from the same rider. The posed
        // gloves are replaced by the underlying moving hands, and the rifle
        // uses the three falling weapon points unless it belongs to a stand.
        void BeginKitFall(){
            AirObjects.Set(kit.left,false);AirObjects.Set(kit.right,false);
            kit.handLeft=kit.handRight=default;
            AirObjects.Set(kit.strapA,false);AirObjects.Set(kit.strapB,false);
            AirObjects.Set(kit.belt,false);
            kitFalls=kit.weapon&&kit.weapon.parent==Root;
            if(kitFalls){
                if(kit.moved){
                    if(kit.job==Job.Grenadier||kit.job==Job.Cannon)kit.LockMag();
                    else{kit.moved=false;kit.lostMag=true;AirObjects.Set(kit.mag,false);}
                }
                gearSpan=(kit.muzzle.z+.296f)*.5f;
                carriedMiddle=new V(0,.066f,kit.muzzle.z-gearSpan);
                poseP[3]=kit.weapon.localPosition+kit.weapon.localRotation*carriedMiddle;
                poseR[3]=kit.weapon.localRotation*Q.Euler(90,0,0);
            }else{
                poseP[3]=poseP[1]+poseR[1]*new V(.051f,.158f,.225f);
                poseR[3]=poseR[1]*Q.Euler(0,0,65);
            }
        }
        void FallenKit(V chest,Q orientation){
            if(native)joints[3]=M.TRS(chest,orientation,V.one*.001f)*inverse[3];
            if(kit.body)kit.body.SetLocalPositionAndRotation(chest,orientation);
            if(kitFalls&&kit.weapon){
                Q turn=poseR[3]*Q.Euler(-90,0,0);
                kit.weapon.SetLocalPositionAndRotation(poseP[3]-turn*carriedMiddle,turn);
                kit.Present(chest,orientation,poseP[3]-turn*carriedMiddle,turn);
            }else if(kit.separateWeapon){
                kit.Present(chest,orientation,V.zero,Q.identity);
            }
        }
    }
}
