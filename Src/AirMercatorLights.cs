using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Deck {
        // Let the wash appear as the door starts moving, before the much
        // stricter angle and clearance checks for cargo release.
        internal static bool RampParted(CargoRamp r)=>r&&r.isActiveAndEnabled&&
            (r.IsOpen()||Abs(RampDrive.at(r))>1f);
    }

    // One set of practical lights for the compartment, including standard
    // freight. Racking or removing troop seats must not move the lamps.
    [DefaultExecutionOrder(865)]
    internal sealed class MercatorLights:MonoBehaviour {
        const float Full=8.5f;
        Aircraft plane;
        UnitPart floor;
        CargoRamp ramp;
        Transform rail;
        Light[] lamps;
        float nextCheck,demand,output;

        internal static void Bind(Aircraft a,UnitPart support){
            if(!a||!AirNetwork.Playing||GameManager.IsHeadless)return;
            if(!a.TryGetComponent<MercatorLights>(out var rig))
                rig=a.gameObject.AddComponent<MercatorLights>();
            rig.plane=a;
            rig.floor=support;
            rig.ramp=null;
            rig.nextCheck=0;
        }

        internal static bool Lit(Unit c)=>c&&c.TryGetComponent<MercatorLights>(out var rig)&&rig.output>.28f;
        void Fit(){
            var bay=Cabin.Mercator;
            rail=new GameObject("C-75 / red cargo lighting").transform;
            rail.gameObject.SetActive(false);
            rail.SetParent(plane.transform,false);
            lamps=new Light[4];
            // At full spread the inner cone fits between the side walls.
            // The soft outer edge dies off across the outer bench and wall.
            for(int i=0;i<lamps.Length;i++){
                var t=new GameObject("Aisle lamp "+(i+1)).transform;
                t.SetParent(rail,false);
                t.localPosition=new V(0,bay.deck+3.72f,bay.sill+3.13f+4.76f*i);
                t.localRotation=Q.Euler(90,0,0);
                var light=lamps[i]=t.gameObject.AddComponent<Light>();
                light.type=LightType.Spot;
                light.shadows=LightShadows.None;
                light.bounceIntensity=0;
                light.range=5.15f;
                light.spotAngle=124;
                light.innerSpotAngle=103;
                light.color=new Color(1f,.224f,.155f);
                light.intensity=0;
            }
        }

        CargoRamp RearDoor(){
            // The animated ramp can be a separate body. Read the hardpoint
            // reference the same way as Deck.Fit rather than walking the hull.
            var slots=plane.weaponManager?plane.weaponManager.hardpointSets:null;
            int bay=Cabin.Mercator.slot;
            var points=slots!=null&&slots.Length>bay?slots[bay]?.hardpoints:null;
            var doors=points!=null&&points.Count>0?points[0]?.bayDoors:null;
            if(doors!=null)foreach(var door in doors)if(door is CargoRamp rear)return rear;
            return null;
        }

        float Visible(Camera cam){
            if(!cam||!cam.isActiveAndEnabled)return 0;
            V p=plane.transform.InverseTransformPoint(cam.transform.position);
            float zoom=Clamp(55/Max(1,cam.fieldOfView),1,2);
            if(p.sqrMagnitude>91*91*zoom*zoom||floor.IsDetached())return 0;
            var bay=Cabin.Mercator;
            // The closed hull hides the whole rig from an exterior camera.
            // With the ramp open keep the same wash through the doorway.
            bool inside=Abs(p.x)<3.54f&&p.y>bay.deck-.1f&&p.y<bay.deck+4.56f&&
                p.z>bay.sill&&p.z<bay.sill+bay.size.z;
            if(!inside){
                if(p.z>bay.sill+.3f)return 0;
                if(!ramp)ramp=RearDoor();
                if(!Deck.RampParted(ramp))return 0;
            }
            float reach=1-InverseLerp(52,91,p.magnitude/zoom);
            return Full*SmoothStep(0,1,reach)*(FieldView.Night?.14f:1);
        }
        void LateUpdate(){
            float now=Time.unscaledTime;
            if(output==0&&now<nextCheck)return;
            if(!plane||!floor||plane.disabled||!plane.networked||!AirNetwork.Playing){
                if(output>0||demand>0)Dark();
                nextCheck=now+.32f;
                return;
            }
            if(now>=nextCheck){
                var manager=CameraStateManager.i;
                demand=Visible(manager?manager.mainCamera:null);
                nextCheck=now+(demand>0?.073f:.153f);
            }
            if(output==demand)return;
            if(!rail)Fit();
            output=MoveTowards(output,demand,Full*Time.unscaledDeltaTime*5);
            foreach(var light in lamps)light.intensity=output;
            AirObjects.Set(rail,output>0);
        }
        void Dark(){
            demand=output=nextCheck=0;
            AirObjects.Set(rail,false);
        }
        void OnDisable()=>Dark();
        void OnDestroy(){
            if(rail)Destroy(rail.gameObject);
        }
    }
}
