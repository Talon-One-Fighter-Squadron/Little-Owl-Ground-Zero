using UnityEngine;
using UnityEngine.Rendering;
using Q=UnityEngine.Quaternion;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Part=AH16N.Airborne.FieldStandModel.Part;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // The level pan bearing and the three independently extending legs share
    // a fixed base. Only the fork and the optical bench follow the target.
    internal sealed class FieldStandModel {
        internal enum Part { Spider,Fork,Optic,Sleeve,Slide,Shank,Pad }
        static readonly Mesh[,] meshes=new Mesh[2,7];
        static readonly Material[] ink=new Material[2];
        readonly bool preview;
        readonly Transform root,fork,optic;
        readonly Transform[] legs=new Transform[12];
        readonly Renderer[] parts=new Renderer[15];
        float initialYaw,lastOpen=-1;
        V lastUp;
        bool colour;

        static Material Wire(bool valid){
            int i=valid?1:0;
            if(ink[i])return ink[i];
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            bool lit=!shader||!shader.isSupported;
            if(lit)shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader||!shader.isSupported)return null;
            var m=new Material(shader){name=valid?"Tripod / clear":"Tripod / blocked",
                enableInstancing=true,hideFlags=HideFlags.HideAndDontSave};
            var c=valid?Color.white:new Color(1,.012f,.008f);
            m.SetColor("_BaseColor",c);
            if(lit){m.SetColor("_EmissionColor",c);m.EnableKeyword("_EMISSION");}
            return ink[i]=m;
        }
        internal FieldStandModel(bool preview){
            this.preview=preview;
            var finish=preview?Wire(false):FieldSignals.ScreenSurface();
            if(!finish)return;
            int row=preview?1:0,count=0;
            Transform Piece(Part kind,Transform parent){
                if(!preview&&kind==Part.Optic){
                    var head=FieldSignals.Model(FieldSignals.Laser,parent);
                    if(head){parts[count++]=head.GetComponent<MeshRenderer>();return head.transform;}
                }
                int k=(int)kind;
                if(!meshes[row,k])meshes[row,k]=FieldSignals.StandMesh(kind,preview);
                var o=new GameObject("LRF / "+kind);
                if(parent)o.transform.SetParent(parent,false);
                o.AddComponent<MeshFilter>().sharedMesh=meshes[row,k];
                var r=o.AddComponent<MeshRenderer>();
                parts[count++]=r;
                r.sharedMaterial=finish;
                r.shadowCastingMode=preview?ShadowCastingMode.Off:ShadowCastingMode.On;
                r.receiveShadows=!preview;
                r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                return o.transform;
            }
            root=Piece(Part.Spider,null);
            root.gameObject.SetActive(false);
            fork=Piece(Part.Fork,root);
            fork.localPosition=V.up*1.18f;
            optic=Piece(Part.Optic,fork);
            for(int i=0;i<12;i+=4){
                legs[i]=Piece(Part.Sleeve,root);
                legs[i+1]=Piece(Part.Slide,legs[i]);
                legs[i+2]=Piece(Part.Shank,legs[i]);
                legs[i+3]=Piece(Part.Pad,root);
            }
            if(!preview){
                var lod=root.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.003f,parts)});
                lod.localReferencePoint=V.up*.62f;lod.size=1.36f;
            }
        }
        static float Ease(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
        internal void Lens(bool hide){
            if(root&&root.gameObject.activeSelf==hide)root.gameObject.SetActive(!hide);
        }
        internal void Show(V foot,V normal,float yaw,float pitch,float unfold,bool valid){
            if(!root)return;
            if(preview&&colour!=valid){
                colour=valid;
                var m=Wire(valid);
                foreach(var r in parts)r.sharedMaterial=m;
            }
            if(preview||lastOpen<0)initialYaw=yaw;
            Q baseTurn=Q.Euler(0,initialYaw,0);
            root.SetPositionAndRotation(foot,baseTurn);
            fork.localRotation=Q.Euler(0,yaw-initialYaw,0);
            optic.localRotation=Q.Euler(pitch,0,0);
            float t=preview?1:Clamp01(unfold);
            V up=Q.Inverse(baseTurn)*normal.normalized;
            if(up.y<.001f)up=V.up;
            if(lastOpen==t&&lastUp==up)return;
            lastOpen=t;lastUp=up;
            for(int i=0;i<3;i++){
                int k=i*4;
                Q facing=Q.Euler(0,i*120,0);
                V ray=facing*V.forward;
                V pivot=V.up*.934f+ray*.061f;
                // The sole centre lies on the support plane. Offset the ball
                // joint along the normal so the whole rubber tread lies flat.
                V contact=ray*.43f;
                contact.y=-V.Dot(up,contact)/Max(.35f,up.y);
                V span=contact+up*.027f-pivot;
                float delay=.027f*i;
                float swing=Ease(.018f+delay,.52f+delay,t);
                float latch=Ease(.52f+delay,.69f+delay,t);
                float slide=Ease(.23f+delay,.79f+delay,t);
                float toe=Ease(.46f+delay,.94f+delay,t);
                V axis=V.SlerpUnclamped(V.down,span.normalized,swing+.047f*(swing-latch));
                float travel=(span.magnitude-.552f)*.5f;
                float length=.552f+travel*(slide+toe);
                legs[k].SetLocalPositionAndRotation(pivot,Q.FromToRotation(V.down,axis)*facing);
                legs[k+1].localPosition=V.down*(.507f+travel*slide);
                legs[k+2].localPosition=V.down*length;
                legs[k+3].SetLocalPositionAndRotation(pivot+axis*length,
                    Q.FromToRotation(V.up,V.Slerp(V.up,up,toe))*facing);
            }
            if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
        }
        internal void Destroy(){
            if(!root)return;
            root.gameObject.SetActive(false);
            U.Destroy(root.gameObject);
        }
        internal static void Release(){
            for(int i=0;i<2;i++){
                if(ink[i])U.Destroy(ink[i]);ink[i]=null;
                for(int j=0;j<meshes.GetLength(1);j++){
                    if(meshes[i,j])U.Destroy(meshes[i,j]);
                    meshes[i,j]=null;
                }
            }
        }
    }

    // Reuse the field kit's metal, rubber and enamel finishes. All dimensions
    // below are millimetres in the local frame of the corresponding joint.
    internal static partial class FieldSignals {
        internal static Mesh StandMesh(Part part,bool wire)=>new Shape(wire).Stand(part,wire);
        sealed partial class Shape {
            internal Mesh Stand(Part part,bool wire){
                instrument=!wire;
                mounted=part!=Part.Optic;
                partCentre=part==Part.Spider?967:part==Part.Fork?-68:part==Part.Sleeve?-237:part==Part.Pad?0:212;
                partSpan=part==Part.Spider?200:part==Part.Fork?260:part==Part.Pad?94:540;
                if(wire)StandOutline(part);
                else if(part==Part.Optic)FieldLocator();
                else if(part==Part.Spider){
                    Round(Gunmetal,new V(0,934,0),51,46,vertical,42,18);
                    Round(OD,new V(0,955,0),46,22,vertical,36,18);
                    Round(Metal,new V(0,980,0),24,42,vertical,24,14);
                    Round(Rubber,new V(0,998,0),33,12,vertical,33,18);
                    Round(Gunmetal,new V(0,1012,0),46,18,vertical,46,24);
                    Round(Gunmetal,new V(0,1023,0),47,6,vertical,45,24);
                    for(int i=0;i<3;i++){
                        Q q=Q.Euler(0,i*120,0);
                        for(int s=-1;s<=1;s+=2){
                            Shell(Olive,q*new V(s*21,934,51),new V(9,43,54),4,q);
                            Round(Metal,q*new V(s*27,934,61),11,6,q*across,10,10);
                            Round(Steel,q*new V(s*30,934,61),6,4,q*across,6,6);
                        }
                    }
                    for(int j=0;j<24;j++){
                        Q q=Q.Euler(0,15*j,0);
                        Shell(j%6==0?Amber:Ivory,q*new V(0,1010,46),new V(2,j%3==0?12:6,1),0,q);
                    }
                }else if(part==Part.Fork){
                    Shell(OD,new V(0,-145,0),new V(242,61,18),14,vertical);
                    // Reinforced corners and a recessed channel in the yoke.
                    Shell(Gunmetal,new V(0,-145,-30),new V(159,6,2),2);
                    for(int side=-1;side<=1;side+=2){
                        Shell(OD,new V(side*100,-129,0),new V(20,20,39),3,Q.Euler(0,0,45));
                        Shell(Gunmetal,new V(side*114,-86,-27),new V(8,76,2),2);
                        Round(Metal,new V(side*114,-129,-27),5,3,count:10);
                        Round(Black,new V(side*114,-129,-29),2.6f,1.5f,count:6);
                    }
                    Round(Gunmetal,new V(0,-130,0),33,11,vertical,28,16);
                    for(int s=-1;s<=1;s+=2){
                        Shell(Tan,new V(s*114,-65,0),new V(15,158,42),6);
                        Shell(Olive,new V(s*114,-98,0),new V(18,102,54),6);
                        Shell(Gunmetal,new V(s*124,-97,0),new V(3,78,23),1);
                        Round(Gunmetal,new V(s*112,0,0),24,30,across,24,16);
                        Round(Alloy,new V(s*130,0,0),18,9,across,18,16);
                        Round(Rubber,new V(s*138,0,0),14,9,across,14,12);
                        Round(Steel,new V(s*143,0,0),7,4,across,7,6);
                    }
                    // Pan lock and a fluted rubber thumb wheel.
                    Round(Metal,new V(0,-132,-37),7,33);
                    Round(Rubber,new V(0,-132,-57),15,17,count:12);
                    Shell(Ivory,new V(0,-132,-66),new V(16,2,1));
                }else if(part==Part.Pad){
                    Round(Rubber,new V(0,-21,0),34,12,vertical,35,12);
                    Round(OD,new V(0,-11,0),34,9,vertical,23,12);
                    Round(Gunmetal,V.zero,15,18,vertical,11,10);
                    Round(Steel,V.zero,5,33,across,5,6);
                }else if(part==Part.Sleeve){
                    Round(Gunmetal,V.zero,17,32,across,17,14);
                    Round(OD,new V(0,-237,0),16,461,vertical,16,12);
                    Round(Tan,new V(0,-31,0),19,33,vertical,18,12);
                    Round(SleeveGrip,new V(0,-139,0),18,167,vertical,18,12);
                    Round(Rubber,new V(0,-56,0),18,12,vertical,19,12);
                    Round(Rubber,new V(0,-222,0),17,11,vertical,19,12);
                    Round(Gunmetal,new V(0,-229,0),17,4,vertical,17,12);
                    FieldLatch(-457,19);
                }else{
                    bool middle=part==Part.Slide;
                    int r=middle?13:10;
                    Round(middle?Metal:Gunmetal,new V(0,212,0),r,420,vertical,r,10);
                    if(middle)FieldLatch(15,16);
                    else Round(Rubber,new V(0,21,0),13,27,vertical,12,10);
                }
                return Upload("Tripod / "+part+(wire?" outline":""));
            }
            void FieldLatch(float y,float r){
                Round(Gunmetal,new V(0,y,0),r,34,vertical,r,12);
                Round(Metal,new V(0,y+11,0),r+1,4,vertical,r+1,12);
                Shell(Olive,new V(0,y-5,r),new V(17,30,12),3);
                Round(Steel,new V(0,y-12,r+4),4,21,across,4,6);
                Shell(Rubber,new V(0,y+5,r+7),new V(13,31,5),2);
            }

            // Thin round strokes follow the housing chamfers, lens rims and
            // telescoping tubes. They stay depth-tested by the world.
            void StandOutline(Part part){
                void Edge(V p,V q)=>Rod(Ivory,p,q,1.85f);
                void RingAt(float y,float r)=>Loop(Ivory,V.up*y,r,1.85f,vertical);
                void Struts(float start,float end,float r){
                    for(int j=0;j<3;j++){
                        V p=Q.Euler(0,j*120,0)*V.forward*r;
                        Edge(p+V.up*start,p+V.up*end);
                    }
                }
                if(part==Part.Spider){
                    RingAt(913,50);RingAt(955,45);RingAt(1016,46);
                    Struts(955,1016,29);
                    for(int j=0;j<3;j++)Edge(V.up*934,Q.Euler(0,j*120,0)*new V(0,934,65));
                }else if(part==Part.Fork){
                    Edge(new V(-114,-145,0),new V(114,-145,0));
                    for(int s=-1;s<=1;s+=2){
                        Loop(Ivory,new V(s*126,0,0),23,1.85f,across);
                        for(int k=-1;k<=1;k+=2)Edge(new V(s*114,-145,k*21),new V(s*114,0,k*21));
                    }
                }else if(part==Part.Optic){
                    void Rim(float x,float y,float z){
                        for(int s=-1;s<=1;s+=2){
                            Edge(new V(14-x,s*y,z),new V(x-14,s*y,z));
                            Edge(new V(s*x,14-y,z),new V(s*x,y-14,z));
                            for(int k=-1;k<=1;k+=2)Edge(new V(s*(x-14),k*y,z),new V(s*x,k*(y-14),z));
                        }
                    }
                    Rim(93,39,77);Rim(88,39,-56);Rim(73,36,-102);
                    for(int s=-1;s<=1;s+=2){
                        Loop(Ivory,new V(s*50,0,92),28,1.85f,Q.identity);
                        Loop(Ivory,new V(s*31,3,-88),20,1.85f,Q.identity);
                        for(int k=-1;k<=1;k+=2){
                            Edge(new V(s*79,k*39,77),new V(s*74,k*39,-56));
                            Edge(new V(s*74,k*39,-56),new V(s*59,k*36,-102));
                        }
                    }
                }else if(part==Part.Pad){
                    RingAt(-22,34);RingAt(-11,27);Struts(-20,4,13);
                }else if(part==Part.Sleeve){
                    Struts(0,-466,16);RingAt(-18,18);RingAt(-457,19);
                }else{
                    bool middle=part==Part.Slide;
                    Struts(0,420,middle?13:10);RingAt(15,middle?16:13);
                }
            }
        }
    }
}
