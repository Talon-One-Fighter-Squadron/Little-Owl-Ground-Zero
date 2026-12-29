using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using U=UnityEngine.Object;

namespace AH16N.Airborne {
    // A local visual, with no hitbox or gameplay radius. Stamp the mesh once
    // when a destination is picked. Only its origin and opacity change later.
    internal sealed class OrderFootprint {
        const int Sectors=48, Rows=4;
        const HideFlags Temporary=HideFlags.HideAndDontSave;
        readonly V[] points=new V[1+Sectors*Rows];
        readonly bool[] supported=new bool[Sectors];
        readonly int[] indices=new int[3*Sectors*(1+2*(Rows-1))];
        static readonly int Base=Shader.PropertyToID("_BaseColor");
        MeshRenderer view;
        Mesh mesh;
        Material ink;
        Texture2D profile;
        GlobalPosition origin;
        Color tint;

        internal void Hide(){if(view&&view.enabled)view.enabled=false;}
        internal void Dispose(){
            if(view)U.Destroy(view.gameObject);
            if(mesh)U.Destroy(mesh);
            if(ink)U.Destroy(ink);
            if(profile)U.Destroy(profile);
        }
        bool Prepare(Color accent){
            if(view)return true;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader||!shader.isSupported)return false;
            // One radial opacity ramp for both the ground wash and the
            // upward fade. Keep a dark keyline for bright concrete.
            const int width=128;
            profile=new Texture2D(width,1,TextureFormat.RGBA32,false,true){
                name="Orders / rim",wrapMode=TextureWrapMode.Clamp,hideFlags=Temporary};
            for(int i=0;i<width;i++){
                float r=(i+.5f)/width/.8f;
                float band=SmoothStep(0,1,(r-.888f)/.032f);
                float light=Lerp(1,.054f,SmoothStep(0,1,(r-.829f)/.047f))+.946f*band;
                float opacity=Lerp(.12f,.25f,Min(1,r));
                opacity=Lerp(opacity,.88f,SmoothStep(0,1,(r-.84f)/.092f));
                opacity*=1-SmoothStep(0,1,(r-1)/.246f);
                profile.SetPixel(i,0,new Color(light,light,light,opacity));
            }
            profile.Apply(false,true);
            ink=new Material(shader){name="Orders / destination",hideFlags=Temporary,renderQueue=3034};
            RescueWake.SetTransparent(ink);
            ink.SetTexture("_BaseMap",profile);
            ink.SetTexture("_EmissionMap",profile);
            ink.EnableKeyword("_EMISSION");
            ink.SetColor("_EmissionColor",accent*1.75f);
            tint=accent*.17f;
            var normal=new V[points.Length];
            var uv=new Vector2[points.Length];
            normal[0]=V.up;
            for(int i=1;i<points.Length;i++){
                int row=(i-1)/Sectors+1;
                normal[i]=V.up;
                uv[i]=new Vector2(row==Rows?1:.8f*row/(Rows-1),.5f);
            }
            mesh=new Mesh{name="Orders / ground contour",hideFlags=Temporary};
            mesh.MarkDynamic();mesh.vertices=points;mesh.normals=normal;mesh.uv=uv;
            var go=new GameObject("Orders / ground"){layer=PhysicsLayers.Default,hideFlags=Temporary};
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            view=go.AddComponent<MeshRenderer>();view.enabled=false;view.sharedMaterial=ink;
            view.shadowCastingMode=ShadowCastingMode.Off;view.receiveShadows=false;
            view.lightProbeUsage=LightProbeUsage.Off;view.reflectionProbeUsage=ReflectionProbeUsage.Off;
            view.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            return true;
        }
        internal bool Show(Camera camera,GlobalPosition point,Color accent){
            // Use the same dry surface as the order authority, even when
            // the first sight ray hit a vehicle above the ground.
            if(!AirNetwork.PilotGround(point.ToLocalPosition(),out var site))return false;
            if(view&&view.enabled&&(site-origin).sqrMagnitude<.0001f)return Place();
            if(!Prepare(accent))return false;
            origin=site;
            V center=origin.ToLocalPosition();
            V delta=camera.transform.position-center;
            float distance=Max(.01f,delta.magnitude);
            float unit=distance*Tan(.5f*Deg2Rad*camera.fieldOfView)/540;
            float shallow=1-SmoothStep(0,1,Abs(delta.y)/distance/.52f);
            // Freeze the physical footprint at placement. Its low translucent
            // lip gives a few pixels of thickness even at grazing angles.
            float radius=Clamp(unit*Lerp(28,54,shallow),.19f,48);
            float lip=Min(unit*5.4f*shallow,Min(radius*.12f,.95f));
            float gap=Min(.115f,.016f+radius*.006f);
            points[0]=V.up*gap;
            float rise=radius/(Rows-1)*.84f+.14f;
            for(int i=0;i<Sectors;i++){
                float angle=i*(2*PI/Sectors);
                var axis=new V(Sin(angle),0,Cos(angle))*(radius/(Rows-1));
                var at=center;
                int n=i+1;
                supported[i]=true;
                for(int row=1;row<Rows;row++,n+=Sectors){
                    var start=center+axis*row;start.y=at.y+rise;
                    if(!Transport.Support(start,2*rise,out at,out _)){
                        supported[i]=false;break;
                    }
                    points[n]=at-center+points[0];
                }
                if(supported[i])points[n]=points[n-Sectors]+V.up*lip;
            }
            // Leave breaks over sharp drops, walls or absent ground.
            int count=0;
            float seam=.16f+radius*.12f;
            for(int i=0;i<Sectors;i++){
                int j=(i+1)%Sectors;
                if(!supported[i]||!supported[j])continue;
                int a=i+1,b=j+1;
                int before=count;
                for(int row=0;row<Rows;row++,a+=Sectors,b+=Sectors){
                    if(Abs(points[a].y-points[b].y)>seam){count=before;break;}
                    indices[count++]=row==0?0:a-Sectors;indices[count++]=a;indices[count++]=b;
                    if(row==0)continue;
                    indices[count++]=a-Sectors;indices[count++]=b;indices[count++]=b-Sectors;
                }
            }
            if(count==0)return false;
            mesh.vertices=points;
            mesh.SetTriangles(indices,0,count,0);
            Fade(1);view.enabled=true;
            return Place();
        }
        internal bool Place(){
            if(!view||!view.enabled)return false;
            view.transform.position=origin.ToLocalPosition();
            return true;
        }
        internal void Fade(float opacity){
            tint.a=opacity;ink.SetColor(Base,tint);
        }
    }
}
