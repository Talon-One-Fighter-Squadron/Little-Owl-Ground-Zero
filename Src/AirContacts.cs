using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // Soft ambient contact survives inside a vehicle's cast shadow. Everything
    // uses the existing foot solver. There are no extra raycasts or per-person
    // materials. At most one small streamed mesh is visible to a camera.
    internal sealed class Contacts {
        struct Point {
            public V point,edge;
            public Point(V at,float x,float y,float opacity){point=at;edge=new V(x,y,opacity);}
        }
        const int max=1280;
        readonly Point[] points=new Point[4*max];
        readonly Mesh mesh;
        readonly MeshRenderer batch;
        readonly Material ground;
        V view;
        float range;
        int count,last=-1;
        const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        internal Contacts(Transform owner){
            var shader=Chute.ContactShader;
            if(!shader||!shader.isSupported)return;
            ground=new Material(shader){name="Near ground"};
            var obj=new GameObject("Contact shading");
            obj.transform.SetParent(owner,false);
            obj.layer=AirCargo.model.gameObject.layer;
            batch=obj.AddComponent<MeshRenderer>();
            batch.sharedMaterial=ground;batch.enabled=false;
            batch.receiveShadows=false;batch.shadowCastingMode=ShadowCastingMode.Off;
            batch.lightProbeUsage=LightProbeUsage.Off;
            batch.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            mesh=new Mesh{name="Footprints"};
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(max*4,new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,3));
            var ix=new int[max*6];
            for(int i=0;i<max;i++){
                int d=i*6,j=i*4;
                ix[d]=j;ix[d+1]=ix[d+3]=j+1;ix[d+2]=ix[d+5]=j+2;ix[d+4]=j+3;
            }
            mesh.SetIndices(ix,MeshTopology.Triangles,0,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        }
        internal void Begin(){
            count=0;range=0;
            var m=CameraStateManager.i;
            if(!batch||!m||!m.mainCamera)return;
            var cam=m.mainCamera;
            view=cam.transform.position;
            float d=Clamp(2540f/Max(cam.fieldOfView,1f),36,205);
            range=d*d;
        }
        internal float Shade(V x){
            if(range<=0)return 0;
            float d=(x-view).sqrMagnitude;
            return d>=range?0:1-Person.E(.41f*range,range,d);
        }
        internal void Stamp(V at,Q yaw,float width,float length,float opacity){
            if(opacity<.01f||count>=max)return;
            V a=yaw*V.right*width,b=yaw*V.forward*length;
            V o=at+V.up*.0048f;
            int i=4*count++;
            points[i]=new Point(o-a-b,-1,-1,opacity);
            points[i+1]=new Point(o-a+b,-1,1,opacity);
            points[i+2]=new Point(o+a-b,1,-1,opacity);
            points[i+3]=new Point(o+a+b,1,1,opacity);
        }
        internal void Commit(){
            if(!batch)return;
            bool has=count>0;
            if(has!=batch.enabled)batch.enabled=has;
            if(!has)return;
            var bounds=new Bounds(view,V.one*(2*Sqrt(range)+5));
            mesh.SetVertexBufferData(points,0,0,count*4,0,flags);
            if(count!=last){
                mesh.SetSubMesh(0,new SubMeshDescriptor(0,6*count,MeshTopology.Triangles){firstVertex=0,vertexCount=count*4,bounds=bounds},flags);
                last=count;
            }
            mesh.bounds=bounds;
        }
        internal void Clear(){
            if(mesh)Object.Destroy(mesh);
            if(ground)Object.Destroy(ground);
        }
    }
    internal sealed partial class Person {
        internal void Shadows(){
            if((medical&Triage.Sling)!=0)return;
            var data=Flight.action.contacts;
            var at=point;
            float density=data.Shade(at);
            if(density<=.01f)return;
            if(injury!=null&&!EvacWalking&&knee>.94f&&legReach>.1f&&Time.time>patientAt+.87f){
                // The walking solver's last stamps belong to an earlier
                // kneel. The seated casualty has two new contacts and a hip.
                data.Stamp(at,facing,.382f,.325f,density*.376f);
                data.Stamp(at+facing*new V(-.236f,leftPad,legReach),facing,.122f,.184f,density*.352f);
                data.Stamp(at+facing*new V(.131f,rightPad,legReach*.695f),facing,.127f,.221f,density*.412f);
                return;
            }
            data.Stamp(at,facing,.485f,.571f,density*(.083f+.047f*knee));
            for(int k=-1;k<=1;k+=2){
                ref var foot=ref (k<0?ref leftBoot:ref rightBoot);
                V pos=foot.pos;
                float strength=.418f;
                Q rate=foot.roll*foot.facing;
                if(swing==k){
                    float weight=Sin(PI*step);
                    strength*=1-.932f*weight;
                    pos=V.Lerp(pos,foot.to,Ease(step));
                    rate=Q.Slerp(rate,foot.land*foot.heading,step);
                }
                float toe=k<0?0:knee;
                V heel=new GlobalPosition(pos).ToLocalPosition()+rate*V.forward*(.039f+.073f*toe);
                data.Stamp(heel,rate,.142f-.02f*toe,.248f-.102f*toe,strength*density);
            }
            if(knee>.362f){
                V leg=facing*rig.AirBone(14);
                V floor=at+V.ProjectOnPlane(leg,rightBoot.roll*V.up);
                data.Stamp(floor,rightBoot.roll*facing,.161f,.186f,density*knee*.354f);
            }
        }
    }
}
