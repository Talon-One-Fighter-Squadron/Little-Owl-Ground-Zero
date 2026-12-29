using UnityEngine;
using AH16N.Airborne;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal sealed partial class Person {
        internal TubeRole launcher;
        internal int remainingTubes;
        internal void FitLauncher(int index){
            // Both specialists reuse the Owl assemblies, sight, cover, fold,
            // launcher gloves and the actor's existing arm chains.
            remainingTubes=2;
            rig.FitAirborneTube(launcher==TubeRole.Stinger);
        }
    }
}
namespace AH16N {
    internal sealed partial class Rider {
        internal Transform RemoveTube(out StingerArt.Fold fold){
            var removed=tube;
            if(tubeOwner){Coat(cabinTube,null);tubeOwner=null;cabinTube=null;}
            ReleaseGloves();
            fold=stingerRig;
            fold?.Set(0);
            if(javelin)JavelinArt.SetCover(javelin,0);
            packedTube=null;
            tube=stinger=javelin=null;
            stingerRig=null;
            tubeStyle=equipped=-1;
            return removed;
        }
        internal void AttachTube(Transform received,StingerArt.Fold fold,bool aa){
            packedTube=null;
            tube=received;
            tubeStyle=equipped=aa?5:0;
            if(aa){stinger=tube;stingerRig=fold;}
            else javelin=tube;
            tube.SetParent(Root,true);
        }
        // Upright cradle between the seats. Turn the sight along the free
        // space in front of the next harness. Angles are in the rider frame.
        static readonly Q seatedAT=Q.AngleAxis(5.1f,V.forward)*Q.Euler(-91.35f,0,0)*Q.AngleAxis(76.8f,V.forward);
        static readonly Q seatedAA=Q.Euler(-90,0,0);
        static readonly V cradleAT=new V(.329f,.423f,-.092f);
        static readonly V cradleAA=new V(.303f,.382f,-.040f);
        internal const float PatientSole=.103f;
        static readonly Q lowAT=Q.AngleAxis(161,V.forward),lowAA=Q.AngleAxis(-98,V.forward);
        static void PatientRack(in Posture p,int side,bool aa,ref V home,ref Q rack){
            // The planted right sole is already replicated. Follow its plane
            // longitudinally, keeping both caps outside the bent knee. The
            // optics face clear and closed meshes extend 138 / 77 mm below
            // their axes. Allow for centimetre-quantized ankle positions
            // and the Javelin sight rolling close to the ground on a drag.
            float down=p.casualty;
            V n=p.rotR*V.up;
            if(down<1)n=V.Lerp(V.up,n,Person.E(.78f,1,down)).normalized;
            if(n.y<.76f)n=V.up;
            float x=side*((aa?.603f:.551f)+.17f*Clamp(.50f-p.footR.z,0,.30f));
            const float z=.051f;
            float floor=p.footR.y+((aa?.090f:.160f)-PatientSole-n.x*(x-p.footR.x)-n.z*(z-p.footR.z))/n.y;
            Q low=Q.LookRotation(new V(0,-n.z,n.y),n)*(aa?lowAA:lowAT);
            var rest=new V(x,floor,z);
            if(down>=1){home=rest;rack=low;return;}
            rack=Q.Slerp(rack,low,down);
            home=V.Lerp(home,rest,down);
            // Keep the rear cap up during the turn off the backpack.
            home.y=Max(home.y,floor+(aa?-StingerArt.Rear:-JavelinArt.Rear)*Max(0,V.Dot(rack*V.forward,n))/n.y);
        }
        internal static void TubeRack(in Posture p,int side,bool aa,Q chest,V center,out V home,out Q rack){
            bool inRack=p.cabinSeat&&p.seat>.22f;
            if(inRack&&p.seat>=.9999f){
                home=aa?cradleAA:cradleAT;rack=aa?seatedAA:seatedAT;return;
            }
            // The bay has less clearance behind the seat than the Owl bench.
            // Carry against the outside upright, then move back along the pack
            // while clearing the seat. Maintain space for the riser straps.
            float aisle=p.seat,strap=Max(p.secure,p.straps);
            float onBack=1-aisle;
            float swing=p.motion*p.stride;
            float down=Clamp01(p.plantedKnee+.45f*Max(0,p.motion-.53f));
            // The webbing sits at x = 0.175 m. Seat the cylinder against the
            // pack instead of suspending it at the cabin clearance offset.
            // Keep the full clearance until free of the seat and harness.
            float fit=onBack*(1-Clamp01(strap));
            float mount=Lerp(aa?.273f:.26f,aa?.211f:.248f,fit);
            home=center+chest*new V(side*mount,
                (aa?.274f:.18f)+.048f*down-(aa?.203f:.099f)*onBack+.008f*swing,
                Lerp(-.207f,-.042f,aisle)-.022f*strap+.011f*fit);
            rack=chest*Q.AngleAxis(side*(2.6f*onBack+2*swing),V.forward)*
                Q.Euler(-90+Clamp(-p.pitch*Lerp(.62f,1,aisle),-34,14)+2*swing,0,0);
            if(!aa)rack*=Q.AngleAxis(side*121,V.forward);
            // The long Stinger rides low in the aisle. Lift the sling with
            // the hip as the wearer kneels to keep the rear cap off the ground.
            float limit=Min(p.footL.y,p.footR.y)-.047f;
            float end=home.y+(aa?StingerArt.Rear:JavelinArt.Rear)*(rack*V.forward).y;
            home.y+=Max(0,limit-end)*(1-strap);
            if(p.casualty>0)PatientRack(in p,side,aa,ref home,ref rack);
            if(inRack){
                float stowed=Person.E(.22f,1,p.seat);
                home=V.Lerp(home,aa?cradleAA:cradleAT,stowed);
                rack=Q.Slerp(rack,aa?seatedAA:seatedAT,stowed);
            }
        }
        internal static void PickupRack(in Posture p,bool aa,out V home,out Q rack){
            var chest=Q.Euler(p.pitch,p.twist,p.lean);
            V pelvis=Dir(1);
            if(p.advance>0)pelvis=V.forward*(.019f*p.advance)+Q.Euler(6f*p.advance,-p.waist,0)*pelvis;
            TubeRack(in p,1,aa,chest,pelvis,out home,out rack);
        }
        internal int tubeStyle=-1;
        Transform packedTube;
        // Low ground bays have no clearance for an upright, backpack-
        // mounted launcher. Tilt the actual tube into the bay rather than
        // shrinking it. The diagonal fits the long Stinger and the wider
        // caps on the Javelin. Opposite passengers use staggered channels.
        static readonly Q bayLength=Q.LookRotation(new V(0,.54f,.842f));
        static readonly Q bayLeft=Q.LookRotation(new V(.842f,.54f,0));
        static readonly Q bayRight=Q.LookRotation(new V(-.842f,.54f,0));
        float rackWeight;
        Q bayAngle;
        V bayCenter;
        internal void CabinRack(MotorLayout layout,int seat,V pelvis,Q face,float ground,bool seated){
            float z=pelvis.z;
            rackWeight=seated?1:Person.E(-1.65f,-.81f,z);
            if(rackWeight<=0)return;
            var undo=Q.Inverse(face);
            V at;Q rotation;
            if(layout.Side){
                // In the two-place cabs the long axis runs along the
                // entryway. Keep the two slings on opposite sides.
                var settle=seated?1:Person.E(-.12f,.59f,z);
                at=new V((seat==0?.208f:-.208f),.636f+ground,Lerp(z,.948f,settle));
                rotation=bayLength;
            }else{
                bool right=(seat&1)!=0;
                float turn=seated?1:Person.E(-.49f,.36f,z);
                float shift=layout.SpareDoor?((seat>=2?.34f:.892f)+(right?.276f:0)-z):(right?.184f:-.184f);
                at=new V(0,(layout.SpareDoor?.714f:.78f)+ground,z+shift*turn);
                var cross=right?bayRight:bayLeft;
                rotation=turn>=1?cross:Q.Slerp(bayLength,cross,turn);
            }
            bayCenter=undo*(at-pelvis);
            bayAngle=undo*rotation;
        }
        internal void FitAirborneTube(bool aa){
            tubeStyle=aa?5:0;
            Equip(tubeStyle);
            AirObjects.Batch(tube);
        }
        // Eye, sight and both gloves are expressed in the same root frame.
        // Offset the shoulder rest before the grip solver, leaving the recoil
        // additive and the aiming axis exactly as the launcher requested.
        internal V ScopeOffset(){
            var eye=poseP[2]+poseR[2]*ViewSocket;
            var lens=AntiAir(tubeStyle)?StingerArt.Eyepiece:JavelinArt.Eyepiece;
            return Q.Inverse(tube.localRotation)*(eye-tube.localPosition)-lens;
        }
        internal bool SightedTube(){
            V rest=ScopeOffset();
            return rest.x*rest.x+rest.y*rest.y<.0004f&&rest.z<-.03f&&rest.z>-.111f&&
                V.Dot(poseR[2]*LensAxis,tube.localRotation*V.forward)>.998f;
        }
        void StowAirborne(in Posture p,ref V gun,ref Q gunRot){
            if(!tube)return;
            float work=p.launch.draw;
            V rifle=gun;Q rifleRot=gunRot;
            if(work>0){
                packedTube=null;
                Carry(in p.launch,ref gun,ref gunRot);
            }else if(!ReferenceEquals(packedTube,tube)){
                // The lid, sights and launcher gloves only change during
                // handling. The rack transform still follows every stride.
                packedTube=tube;
                stingerRig?.Set(0);
                if(javelin)JavelinArt.SetCover(javelin,0);
                ReleaseGloves();
            }
            var aa=AntiAir(tubeStyle);
            int side=Side(tubeStyle);
            if(work>.733f&&tube.localScale.x>0){
                float lockIn=Blend((work-.733f)/.244f);
                V shift=ScopeOffset()+V.forward*(aa?.078f:.071f);
                // The sight follows the shoulder during recovery, rather
                // than snapping to the uncorrected carry rig for one frame.
                float shock=Clamp01(p.launch.shock);
                shift+=new V(.001f,.005f,-.016f)*shock;
                tube.localPosition+=tube.localRotation*(lockIn*shift);
            }
            Q chest=poseR[1];
            V home;Q rack;
            if(rackWeight>=1){home=bayCenter;rack=bayAngle;}
            else{
                TubeRack(in p,side,aa,chest,poseP[1],out home,out rack);
                if(rackWeight>0){
                    home=V.Lerp(home,bayCenter,rackWeight);
                    rack=Q.Slerp(rack,bayAngle,rackWeight);
                }
            }
            rackWeight=0;
            if(!aa&&native&&work>.285f&&work<.88f){
                // Keep the handle within the lifting arm's reach while the
                // tube swings past the helmet. Do not move the aimed weapon.
                V shoulder=poseP[1]+chest*(Dir(10)-Dir(1));
                V reach=tube.localPosition+tube.localRotation*JavelinHands.Wrist(false)-shoulder;
                float d=reach.magnitude,range=lengths[10]+lengths[11]+.032f;
                if(d>range){
                    float cross=Blend((work-.285f)/.19f)*(1-Blend((work-.72f)/.16f));
                    tube.localPosition-=reach*((d-range)/d*cross);
                }
            }
            if(work<.26f){
                float merge=Blend(work/.26f);
                V from=work>0?V.Lerp(home,tube.localPosition,merge):home;
                Q q=work>0?Q.Slerp(rack,tube.localRotation,merge):rack;
                tube.SetLocalPositionAndRotation(from,q);
            }
            if(work>0){
                // Sling the actual rifle flat across the webbing, clear of
                // the hand transfer, instead of pointing it out of the chest.
                float amount=Blend(work/.445f);
                V lower=poseP[1]+chest*new V(.129f*side,.186f,.218f);
                gun=V.Lerp(rifle,lower,amount)+chest*new V(0,.013f,.045f)*Sin(PI*amount);
                gunRot=Q.Slerp(rifleRot,chest*Q.AngleAxis(side*13f,V.forward)*Q.Euler(0,-side*84,0),amount);
            }
        }
        void ExchangeHand(in Posture p,int a,int side,V upper,V hand,Q rot,V elbow,float curl){
            bool same=side==Side(tubeStyle);
            var m=p.launch;
            bool sky=AntiAir(tubeStyle);
            float t=sky?(same?Blend((m.draw-.028f)/.266f):Blend((m.draw-.462f)/.47f)):
                         Blend((m.draw-(same?.048f:.334f))/(same?.313f:.556f));
            if(t<.001f){AirHand(a,upper,hand,rot,elbow,curl);return;}
            if(same&&m.draw>.488f){
                // Raise the clavicle into the tube as the hands find the grips.
                // Limit travel so the sleeve cannot follow an unseated launcher.
                V lift=tube.localRotation*V.up;
                float clearance=V.Dot(tube.localPosition-upper,lift)-(sky?.127f:.188f);
                upper+=lift*(Blend((m.draw-.488f)/.492f)*Clamp(clearance,0,.056f));
            }
            V fingers=hand-AirWrist(side,hand,rot);
            ShoulderGrip(in m,side,ref hand,ref fingers,ref elbow);
            V wrist=hand-fingers;
            if(sky){
                // Keep the closed flight glove in place as it transfers grips.
                Q adjust=Q.Slerp(rot,tube.localRotation*Q.Euler(0,-side*(same?6:21),side*6),t);
                AirHand(a,upper,hand,adjust,elbow,curl);
                return;
            }
            // The field glove is the same mesh as the handle glove. Carry it
            // through the entire reach, following the wrist instead of swapping
            // to a second hand once the lock reaches the firing grip.
            var grip=Q.Slerp(rot,tube.localRotation,t);
            V palm=wrist-grip*new V(side*.032f,-.010f,-.061f);
            AirHand(a,upper,palm,grip,elbow,curl);
        }
    }
}
