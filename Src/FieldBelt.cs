using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N.Airborne {
    internal static partial class AirObjects {
        // Load only for the gunner's own view. Cache both meshes alongside
        // the other sights so the normal mission teardown owns their lifetime.
        internal static Mesh[] PeregrineFeed(int length){
            const string key="PeregrineFeedSight";
            if(shapes.TryGetValue(key,out var pair))return pair;
            Load();
            using(var stream=Data(key+".bytes"))
            using(var r=new BinaryReader(stream)){
                var pouch=ReadLevel(r,key);
                var link=ReadLevel(r,"Peregrine link");
                var copies=new CombineInstance[length];
                var bind=new Matrix4x4[length];
                int n=link.vertexCount;
                var weights=new BoneWeight[n*length];
                for(int i=0;i<length;i++){
                    copies[i].mesh=link;
                    bind[i]=Matrix4x4.identity;
                    for(int j=0;j<n;j++)weights[n*i+j]=new BoneWeight{boneIndex0=i,weight0=1};
                }
                // Exactly one rigid bone per cartridge. The links all use
                // the equipment atlas, so the entire strip is one draw.
                var strip=new Mesh{name="Peregrine belt"};
                strip.CombineMeshes(copies,true,false);
                Object.Destroy(link);
                strip.bindposes=bind;strip.boneWeights=weights;
                strip.bounds=new Bounds(new V(.025f,.078f,0),new V(.16f,.134f,.093f));
                pouch.UploadMeshData(true);strip.UploadMeshData(true);
                pair=new[]{pouch,strip};shapes.Add(key,pair);return pair;
            }
        }
    }
    internal sealed partial class FieldArms {
        const int BeltLength=11;
        Transform[] links;
        SkinnedMeshRenderer belt;
        int beltStart,beltRounds=-1;
        float beltAge=1,travelLeft,travelStart,beltLastReload;
        Transform FitBelt(Transform gun){
            var meshes=AirObjects.PeregrineFeed(BeltLength);
            var pouch=new GameObject("Peregrine pouch"){layer=gun.gameObject.layer};
            var socket=pouch.transform;
            socket.SetParent(gun,false);socket.localPosition=kit.feed;
            pouch.AddComponent<MeshFilter>().sharedMesh=meshes[0];
            pouch.AddComponent<MeshRenderer>().sharedMaterial=AirObjects.finish;
            var strip=new GameObject("Feed"){layer=pouch.layer};
            strip.transform.SetParent(socket,false);
            links=new Transform[BeltLength];
            for(int i=0;i<links.Length;i++){
                var t=links[i]=new GameObject("Link "+i){layer=pouch.layer}.transform;
                t.SetParent(socket,false);
            }
            belt=strip.AddComponent<SkinnedMeshRenderer>();
            belt.sharedMesh=meshes[1];belt.sharedMaterial=AirObjects.finish;
            belt.bones=links;belt.rootBone=socket;belt.localBounds=meshes[1].bounds;
            belt.quality=SkinQuality.Bone1;belt.enabled=false;
            return socket;
        }

        // 'shot' comes from the accepted-shot counter, not Fire being held.
        // The magazine delta permits several discharges in a replicated read.
        void StepBelt(float dt,bool shot,int rounds,float reload){
            if(!belt)return;
            const float stop=.30f;
            if(!shot&&reload==beltLastReload&&rounds==beltRounds&&beltAge>=stop)return;
            int debit=beltRounds-rounds;
            if(shot&&debit>0&&reload<.219f){
                beltStart=(beltStart+debit)%BeltLength;
                travelStart=Min(BeltLength,travelLeft+debit);
                beltAge=Min(.010f,dt*.6f);
            }else beltAge=Min(stop,beltAge+dt);
            // Stores.Filled is zero while a pouch is in the hand. Retain a
            // partial old belt until out of view and prime the returning one.
            if(reload<.219f||reload>=.732f)beltRounds=rounds;
            else if(reload>=.50f)beltRounds=BeltLength;
            beltLastReload=reload;
            float stroke=Min(.126f,.064f+.023f*Max(0,travelStart-1));
            travelLeft=travelStart*(1-Smooth(0,stroke,beltAge));
            bool show=beltRounds>0||travelLeft>0;
            if(belt.enabled!=show)belt.enabled=show;
            if(!show)return;

            // Free the belt before the pouch dips at .219. Re-thread only
            // after the pouch seats at .732, just ahead of the closing lid.
            float loose=Smooth(.158f,.215f,reload)-Smooth(.733f,.783f,reload);
            float feed=61*loose;
            float lift=Sin(PI*loose)*7.5f-6*loose;
            float seat=Smooth(.782f,.806f,reload)-Smooth(.806f,.842f,reload);
            for(int i=0;i<BeltLength;i++){
                var link=links[i];
                float index=Repeat(i+beltStart-travelLeft,BeltLength);
                float s=index*14-feed;
                bool hidden=s<0||index+.0001f<BeltLength-beltRounds-travelLeft;
                if(hidden){
                    // Park depleted links out of sight in the hollow channel.
                    link.localPosition=new V(-.022f,.0435f,0);
                    link.localScale=V.one*.001f;
                    continue;
                }
                link.localScale=V.one;
                // Arc length in mm. Rise straight through the 22 x 76 mm
                // opening, sweep a constant-radius bend, then level out over
                // the feed tray. No lateral movement inside the box or gate.
                float x=-22,y=43.5f+s,z=0,rollZ=90,pitchX=0;
                const float bend=39.5f,radius=24,top=bend+radius*PI*.5f;
                if(s>bend){
                    if(s<top){
                        float a=(s-bend)/radius;
                        x=2-radius*Cos(a);y=83+radius*Sin(a);
                        rollZ=90-a*Rad2Deg;
                    }else{
                        x=2+s-top;
                        float f=Clamp01((x-2)/41);
                        y=107-5.5f*SmoothStep(0,1,f);
                        rollZ=-46*f*(1-f);
                    }
                    float free=Smooth(bend,top,s)*(1-Smooth(top,top+41,s));
                    float age=Max(0,beltAge-.023f*Clamp01((119-s)/79));
                    float slap=beltAge>=stop?0:Exp(-age*17)*Sin(age*75);
                    y+=free*(7.2f*slap-1.9f*seat)+lift*Smooth(bend,top,s);
                    z=free*slap*1.5f;
                    rollZ+=free*(6*slap-8*loose);
                    pitchX=free*slap*3;
                }
                link.SetLocalPositionAndRotation(new V(x,y,z)*.001f,Q.Euler(pitchX,0,rollZ));
            }
        }
    }
}
