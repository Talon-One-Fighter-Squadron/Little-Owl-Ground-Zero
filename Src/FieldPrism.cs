using UnityEngine;
using static UnityEngine.Mathf;
using U=UnityEngine.Object;

namespace AH16N.Airborne {
    internal sealed partial class FieldArms {
        // The coating rides on the same physical rim as the local optic feed.
        static Mesh pupil;
        static Material lensCoat;
        MeshRenderer fore,feedGlass;
        static Texture2D coating;
        static float eyeRelief=-1;
        // Match Art/prism.py. Scale the eye relief with the housing so the
        // angular aperture stays constant without changing camera zoom.
        const float TernPrismScale=.58f;
        static readonly Vector3 TernPrismShift=new Vector3(0,.0611f,.002f);
        bool CompactPrism=>kit.vertical;
        static readonly Vector3 CloveShift=new Vector3(0,.019f,.116f);
        Vector3 PrismOffset=>TernPrismShift+Vector3.right*(kit.sight.x*(1-TernPrismScale))+
            (kit.job==Job.Grenadier?CloveShift:Vector3.zero);
        Vector3 PrismSight(float half){
            if(kit.job==Job.Gunner){
                // Half is the 2x half-angle tangent. The 4x cone is half as wide.
                float relief=Clamp(.0142f/(half*.258f),.129f,.215f);
                return new Vector3(-kit.sight.x,-kit.sight.y,.024f+relief);
            }
            var pos=new Vector3(-kit.sight.x,-.2126132f,.075148f+Clamp(.062f/half,.148f,.248f));
            return CompactPrism?pos*TernPrismScale-PrismOffset:pos;
        }
        internal static bool Prism(Gear kit)=>kit.key=="Kite"||kit.key=="Kestrel"||
            kit.key=="Clove"||kit.key=="Peregrine";
        static void ReleaseGlass(){
            if(pupil)U.Destroy(pupil);
            if(lensCoat)U.Destroy(lensCoat);
            if(coating)U.Destroy(coating);
            pupil=null;lensCoat=null;coating=null;eyeRelief=-1;
        }
        void MountGlass(Transform gun,float lateral){
            if(!gun)return;
            bool heron=kit.job==Job.Marksman;
            if(gun.childCount>0)fore=gun.GetChild(heron?1:0).GetComponent<MeshRenderer>();
            if(!pupil){
                // The game's Unlit variants can force opaque alpha. Use the
                // same transparent variant as the local marker effects.
                Shader shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!shader||!shader.isSupported)return;
                // Radius along U, alignment to the eye along V. Dark glass at
                // rest clears from the center as the shooter shoulders the rifle.
                const int w=128,h=32,n=96;
                coating=new Texture2D(w,h,TextureFormat.RGBA32,false){name="Prism coating",wrapMode=TextureWrapMode.Clamp};
                var rgba=new Color32[w*h];
                for(int row=0;row<h;row++)for(int col=0;col<w;col++){
                    float r=col/(w-1f),a=row/(h-1f);
                    float edge=Smooth(.49f,1.02f,r);
                    float black=Smooth(a*.95f-.18f,a*.95f+.06f,r);
                    var paint=Color.Lerp(new Color(.069f,.042f,.083f),new Color(.047f,.103f,.125f),edge);
                    paint=Color.Lerp(paint,new Color(.17f,.115f,.148f),Smooth(.91f,1,r));
                    paint.a=Lerp(1f,.012f+.34f*edge*edge+.62f*black,Smooth(0,.78f,a));
                    rgba[row*w+col]=paint;
                }
                coating.SetPixels32(rgba);coating.Apply(false,true);
                lensCoat=new Material(shader){name="Field / coated glass"};
                RescueWake.SetTransparent(lensCoat);
                lensCoat.renderQueue=3035;
                lensCoat.SetTexture("_BaseMap",coating);lensCoat.SetColor("_BaseColor",Color.white);
                var xyz=new Vector3[n+1];var uv=new Vector2[n+1];
                var colors=new Color32[n+1];var tri=new int[n*3];
                colors[0]=new Color32(255,255,255,255);
                for(int j=0;j<n;j++){
                    float angle=j*(2*PI/n);
                    xyz[j+1]=new Vector3(Cos(angle),Sin(angle),0)*.02385f;
                    colors[j+1]=colors[0];uv[j+1]=Vector2.right;
                    tri[j*3+1]=(j+1)%n+1;tri[j*3+2]=j+1;
                }
                pupil=new Mesh{name="Prism glass",vertices=xyz,uv=uv,colors32=colors,triangles=tri};
                pupil.RecalculateNormals();pupil.UploadMeshData(true);
            }
            var g=new GameObject("Ocular"){layer=gun.gameObject.layer};
            g.transform.SetParent(gun,false);
            g.transform.localPosition=new Vector3(lateral,.2126132f,-.0698f);
            if(heron){
                g.transform.localPosition=new Vector3(0,.195f,-.0976f);
                g.transform.localScale=Vector3.one*(.01932f/.02385f);
            }else if(kit.job==Job.Gunner){
                g.transform.SetParent(cover,false);
                g.transform.localPosition=new Vector3(lateral,kit.sight.y,-.022f)-kit.SecondHome;
                feedGlass=cover.GetChild(0).GetComponent<MeshRenderer>();
                g.transform.localScale=Vector3.one*(.0142f/.02385f);
            }else if(CompactPrism){
                g.transform.localPosition=g.transform.localPosition*TernPrismScale+PrismOffset;
                g.transform.localScale=Vector3.one*TernPrismScale;
            }
            g.AddComponent<MeshFilter>().sharedMesh=pupil;
            g.AddComponent<MeshRenderer>().sharedMaterial=lensCoat;
            ocular=g.transform;
            FocusGlass(0);
        }
        void FocusGlass(float aim){
            // The local barrel lies under the prism's optical path. Cull it
            // behind the dark ocular while transitioning to the focused view.
            // The actor, muzzle socket and external model remain unchanged.
            bool heron=kit.job==Job.Marksman;
            bool obscured=aim<(heron?.896f:.81f);
            if(fore&&fore.enabled!=obscured)fore.enabled=obscured;
            if(feedGlass&&feedGlass.enabled!=obscured)feedGlass.enabled=obscured;
            if(!lensCoat)return;
            float relief=Smooth(heron?.896f:.80f,.997f,aim);
            if(eyeRelief==relief)return;
            eyeRelief=relief;
            lensCoat.SetTextureOffset("_BaseMap",new Vector2(0,relief));
        }
    }
}
