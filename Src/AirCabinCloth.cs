using UnityEngine;
using AH16N.Airborne;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Rider {
        // The sky reflection at the roof can make a helmet look sunlit
        // inside the cabin. Attenuate it across the physical doorway. Keep
        // the original skin, light probes, shadow passes and pose slot.
        internal Person passenger;
        internal Unit mirrorFrame;
        static readonly int finishKey=Shader.PropertyToID("_Smoothness");
        static MaterialPropertyBlock shelter;
        int shelterStep;

        void CabinExposure(){
            var p=passenger;
            if(p==null||formation==null)return;
            bool truck=p.state==State.Mount||p.state==State.Alight||p.state==State.Road;
            bool cabin=p.state==State.Seated||p.state==State.Rise||p.state==State.Aisle||
                p.state==State.Ramp||p.state==State.Climb||p.state==State.Board||p.state==State.Sit;
            if(!truck&&!cabin){if(shelterStep!=0)Shelter(0,false);return;}
            Vector3 at=Root.position;
            float distance=(at-observerPoint).sqrMagnitude;
            if(distance>=900){if(shelterStep!=0)Shelter(0,false);return;}
            Unit carrier;
            float inside;
            if(truck){
                carrier=p.van?.mount??mirrorFrame;
                var layout=p.van?.layout??(carrier&&carrier.definition?MotorLayout.Match(carrier.definition.jsonKey):null);
                if(!carrier||layout==null||!layout.Inside){Shelter(0,false);return;}
                float z=layout.To(carrier.transform.InverseTransformPoint(at)).z;
                inside=InverseLerp(-.39f,layout.Side?.38f:.72f,z);
            }else{
                var d=p.on?p.on:p.ride;
                carrier=d?d.plane:mirrorFrame;
                var bay=d?d.cabin:Cabin.Find(carrier as Aircraft);
                if(!carrier||bay==null||!bay.HeloRamp&&bay!=Cabin.Mercator){Shelter(0,false);return;}
                inside=InverseLerp(-.58f,1.15f,carrier.transform.InverseTransformPoint(at).z-bay.sill);
            }
            bool warm=FieldPassenger.CabinLit(carrier)||!truck&&MercatorLights.Lit(carrier);
            Shelter(SmoothStep(0,1,inside)*InverseLerp(900,400,distance),warm);
        }
        void Shelter(float amount,bool lamp){
            int step=RoundToInt(amount*32)*(lamp?-1:1);
            if(step==shelterStep||formation==null)return;
            shelterStep=step;
            if(shelter==null)shelter=new MaterialPropertyBlock();
            shelter.Clear();
            shelter.SetFloat(slotKey,poseSlot);
            if(step!=0){
                Color outdoor=props.GetColor(tintKey);
                Color shade=lamp?new Color(1.07f,.82f,.76f,1):new Color(.85f,.85f,.84f,1);
                float f=Abs(step)/32f;
                shelter.SetColor(tintKey,Color.Lerp(outdoor,outdoor*shade,f));
                shelter.SetFloat(finishKey,shader.GetFloat(finishKey)*Lerp(1,.38f,f));
            }
            uniform.SetPropertyBlock(shelter);
            if(middle)middle.SetPropertyBlock(shelter);
            if(coarse)coarse.SetPropertyBlock(shelter);
            DressEquipment(step,lamp);
        }

        // The field kit and the launcher are separate from the cloth shader.
        // Keep each pose index intact and restore the original instancing
        // block on exit. Never darken the shared world materials.
        MeshRenderer[] cabinKit,cabinTube,cabinLoose;
        Transform tubeOwner,looseOwner;
        static void Coat(MeshRenderer[] parts,MaterialPropertyBlock block){
            if(parts==null)return;
            foreach(var r in parts)if(r)r.SetPropertyBlock(block);
        }
        void DressEquipment(int step,bool lamp){
            if(kit==null)return;
            float amount=Abs(step)/32f;
            shelter.Clear();
            if(step!=0){
                // Multipliers are in linear space. Keep the strong sky specular
                // off the rail, receiver, glass housings and stored launcher.
                Color tint=lamp?new Color(.57f,.53f,.50f,1):new Color(.55f,.55f,.55f,1);
                shelter.SetColor(tintKey,Color.Lerp(Color.white,tint,amount));
                shelter.SetFloat(finishKey,Lerp(1,.34f,amount));
            }
            if(tubeOwner!=tube){
                if(tubeOwner)Coat(cabinTube,null);
                tubeOwner=tube;
                cabinTube=tube?tube.GetComponentsInChildren<MeshRenderer>(true):null;
            }
            Coat(cabinTube,step!=0?shelter:null);
            var single=kit.Grouped&&!kit.separateWeapon?null:kit.weapon;
            if(single!=looseOwner){
                if(looseOwner)Coat(cabinLoose,null);
                looseOwner=single;
                cabinLoose=single?single.GetComponentsInChildren<MeshRenderer>(true):null;
            }
            Coat(cabinLoose,step!=0?shelter:null);
            if(!kit.carried)return;
            if(cabinKit==null)cabinKit=kit.carried.GetComponentsInChildren<MeshRenderer>(true);
            shelter.SetFloat(slotKey,poseSlot);
            Coat(cabinKit,shelter);
        }
    }
}
