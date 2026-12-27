using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // The animated well belongs to this instance only. Fold away all fittings
    // on closing, so a travelling carrier costs the stock external draw list.
    internal sealed class HatchDock {
        internal readonly GroundVehicle mount;
        internal readonly Transform root;
        internal readonly MotorLayout fit;
        readonly MeshFilter host;
        readonly MeshRenderer paint;
        readonly Mesh original;
        internal readonly HatchSkin skin;
        internal Transform bay,pivot,other,walkway,bridge;
        internal float opened,rise;
        bool showing,broken,disposed;
        internal bool Clear=>showing&&opened>=.9999f;
        internal bool Closed=>!showing&&opened<=.0001f;
        internal bool Failed=>broken||disposed||skin==null||skin.failed;
        internal HatchDock(GroundVehicle v){
            mount=v;root=v.transform;
            fit=MotorLayout.Match(v.definition.jsonKey);
            host=v.GetComponent<MeshFilter>();paint=v.GetComponent<MeshRenderer>();
            if(fit==null||!host||!paint||!host.sharedMesh||host.sharedMesh.name!=fit.hull)return;
            original=host.sharedMesh;
            skin=HatchSkin.Acquire(original,fit);
        }
        internal static Transform Part(string name,Transform up,V offset){
            var g=new GameObject(name);g.layer=up.gameObject.layer;
            g.transform.SetParent(up,false);g.transform.localPosition=offset;return g.transform;
        }
        static void Erase(Transform t){
            if(!t)return;
            t.gameObject.SetActive(false);
            Object.Destroy(t.gameObject);
        }
        internal void Release(){
            if(disposed)return;
            disposed=true;
            Conceal();
            Erase(bay);Erase(pivot);Erase(other);
        }
        void Conceal(){
            if(host&&original&&skin!=null&&host.sharedMesh==skin.body)host.sharedMesh=original;
            AirObjects.Set(bay,false);AirObjects.Set(pivot,false);AirObjects.Set(other,false);
            showing=false;
        }
        // Map the same rubber surround onto raked hatches. These two rotations
        // and a compensating scale shear Z by -slope * Y, keeping the floor level.
        void Trim(){
            Transform parent=bay;
            float turn=0;
            if(Abs(fit.slope)>.0001f){
                float s=fit.slope;
                float a=.5f*Atan2(-2*s,s*s);
                float y=Cos(a),z=Sin(a)-s*y;
                float m=Sqrt(y*y+z*z);
                parent=Part("Door rake",bay,V.zero);
                parent.localRotation=Q.Euler(Rad2Deg*Atan2(z,y),0,0);
                parent.localScale=new V(1,m,1/m);
                turn=-Rad2Deg*a;
            }
            var trim=AirObjects.Attach("EntrySeal",parent);
            trim.localRotation=Q.Euler(turn,0,0);
            trim.localScale=new V(fit.span,fit.high,1);
        }
        internal V Chair(int index){
            if(fit.SpareDoor)return new V((index&1)==0?-.625f:.625f,fit.Cushion,.414f+fit.separation*(1-index/2)+(index>=2?.046f:0f));
            // Leave room for the pressed door liner, its rake and the rear handles.
            if(fit.Side)return new V(-.188f,fit.Cushion,.663f+.676f*(1-index));
            int file=index&1;
            float end=fit.count>4?3:fit.count>2?1:0;
            return new V(file==0?-.768f:.768f,fit.Cushion,.597f+fit.separation*(end-index/2));
        }
        internal Q SitYaw(int index)=>Q.Euler(0,fit.Side||(index&1)==0?90:-90,0);
        Transform Skin(Mesh mesh,int side){
            bool leafHinged=fit.split||fit.Side||fit.SpareDoor;
            V hinge=fit.From(V.right*(leafHinged?side*fit.span*.5f:0));
            var pin=Part("Passenger hinge",root,hinge);
            var face=Part("Outer face",pin,-hinge);
            face.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=face.gameObject.AddComponent<MeshRenderer>();
            draw.sharedMaterial=paint.sharedMaterial;draw.renderingLayerMask=paint.renderingLayerMask;
            draw.shadowCastingMode=paint.shadowCastingMode;draw.receiveShadows=paint.receiveShadows;
            draw.lightProbeUsage=paint.lightProbeUsage;
            if(paint.HasPropertyBlock()){
                var props=new MaterialPropertyBlock();paint.GetPropertyBlock(props);draw.SetPropertyBlock(props);
            }
            float w=fit.span*(fit.split?.5f:1);
            var back=AirObjects.Attach("DoorBack",pin,fit.From(new V(fit.split?side*w*.5f:0,0,fit.Side?.156f:.048f))-hinge);
            back.localRotation=fit.inward*Q.Euler(-Rad2Deg*Atan(fit.slope),0,0);
            back.localScale=new V(w,fit.high*Sqrt(1+fit.slope*fit.slope),1);
            return pin;
        }
        void Build(){
            bay=Part("Passenger well",root,fit.sill);
            bay.localRotation=fit.inward;
            Trim();
            float deep=fit.Side?1.75f:fit.SpareDoor?1.273f:Chair(0).z+.453f;
            var cabin=AirObjects.Attach(fit.SpareDoor?"ScoutWell":"CabinTunnel",bay,new V(0,0,.053f));
            cabin.localScale=new V(fit.Side?1.174f:fit.SpareDoor?2.024f:2.256f,fit.Roof,deep);
            for(int i=0;i<fit.count;i++){
                var chair=AirObjects.Attach("Seat",bay,Chair(i)-V.up*.525f);
                chair.localRotation=SitYaw(i);
                if(fit.Side||fit.SpareDoor){
                    chair.localPosition=Chair(i)-V.up*(fit.Cushion+.011f);
                    chair.localScale=new V(1,(fit.Cushion+.011f)/.525f,fit.SpareDoor?.526f:1);
                }
            }
            pivot=Skin(skin.leaf,1);
            if(fit.split)other=Skin(skin.second,-1);
            walkway=AirObjects.Attach("LowerStep",bay);
            if(fit.Platform>0){
                walkway.localPosition=V.back*fit.Platform;
                bridge=AirObjects.Attach("LowerStep",bay);
                bridge.localScale=new V(fit.span*.876f,1,fit.Platform+.018f);
            }
        }
        internal void Tick(bool extend,float fall,float dt){
            if(Failed||!skin.ready)return;
            if(!mount||mount.disabled||!host||!paint||host.sharedMesh!=(showing?skin.body:original)){
                Conceal();broken=true;return;
            }
            if(Closed&&!extend||extend&&Clear&&Abs(rise-fall)<.001f)return;
            if(!showing){
                rise=fall;
                if(!bay)Build();
                AirObjects.Set(bay,true);AirObjects.Set(pivot,true);AirObjects.Set(other,true);
                host.sharedMesh=skin.body;showing=true;
            }
            rise=MoveTowards(rise,fall,dt*.26f);
            opened=MoveTowards(opened,extend?1:0,dt/(extend?1.06f:.95f));
            if(opened<=0){Conceal();return;}
            float rake=Atan(fit.slope)*Rad2Deg;
            float length=fit.reach-fit.Platform;
            float angle=Atan2(rise,length)*Rad2Deg;
            float v=SmoothStep(0,1,InverseLerp(0,.771f,opened));
            float foot=SmoothStep(0,1,InverseLerp(.511f,1,opened));
            Q h=fit.inward*Q.Euler(-rake,0,0);
            if(fit.Side||fit.split||fit.SpareDoor){
                var axis=h*V.up;
                pivot.localRotation=Q.AngleAxis(-(fit.Side?79:103)*v,axis);
                if(other)other.localRotation=Q.AngleAxis(103*v,axis);
            }else pivot.localRotation=Q.Euler(-(90+angle-rake)*v,0,0);
            AirObjects.Set(walkway,foot>.002f);
            if(bridge)AirObjects.Set(bridge,foot>.002f);
            if(foot>.002f){
                walkway.localRotation=Q.Euler(-angle,0,0);
                walkway.localScale=new V(fit.span*.876f,1,Sqrt(rise*rise+length*length)*foot);
            }
        }
    }
}
