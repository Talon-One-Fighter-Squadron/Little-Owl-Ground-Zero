using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldPassenger {
        // The passenger's local cabin owns a single fixed practical. Lights
        // are never added to AI traffic, open benches, trays or exterior rails.
        static Light wash;
        static float fullWash;
        internal static bool CabinLit(Unit u)=>wash&&Carrier==u&&wash.intensity>fullWash*.3f;
        static void DropLamp(){
            if(wash){wash.enabled=false;Object.Destroy(wash.gameObject);}
            wash=null;fullWash=0;
        }
        static void UpdateLamp(float dt){
            if(!wash){
                if(!Seated)return;
                float reach;
                V at;
                if(localHatch!=null&&localHatch.fit.Inside){
                    var fit=localHatch.fit;
                    float roof=WellFit.For(fit).Shape(V.up,false,1).y;
                    float mid=localHatch.Chair(0).z+.453f;
                    // The middle overhead lamp is just short of the half rib.
                    at=fit.From(new V(0,roof*.857f,Lerp(fit.Side?.25f:.14f,mid,.45f)));
                    reach=fit.Side?1.64f:fit.count>4?3.32f:2.34f;
                    fullWash=fit.Side?.53f:fit.count>4?2.05f:1.19f;
                }else if(Carrier is Aircraft plane){
                    var fit=Cabin.Find(plane);
                    if(fit==null||!fit.HeloRamp)return;
                    bool wide=fit==Cabin.Tarantula;
                    at=new V(0,fit.deck+(wide?2.15f:1.55f),wide?Clamp(Round(cabinEye.z/2)*2,-4,4):-.62f);
                    reach=wide?3.4f:2.25f;
                    fullWash=wide?1.25f:.41f;
                }else return;
                var lamp=HatchDock.Part("Cabin / red courtesy",cabin,at);
                wash=lamp.gameObject.AddComponent<Light>();
                wash.type=LightType.Point;wash.shadows=LightShadows.None;
                wash.color=new Color(1f,.248f,.167f);wash.range=reach;
                wash.intensity=0;wash.bounceIntensity=0;
            }
            float target=Seated?fullWash*(FieldView.Night?.12f:1):0;
            wash.intensity=MoveTowards(wash.intensity,target,fullWash*dt*2.18f);
            if(!Seated&&wash.intensity<=0)DropLamp();
        }
    }
}