using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // Origin is on the ground below the middle leaf. Positive Z faces out.
    // The two outer leaves stack in front, leaving the rear handles clear.
    internal static class FieldBarricadeArt {
        internal enum Part { Base,Top,Left,LeftTop,Right,RightTop,Legs,Slides,Shoes,Folded,Open,Distant }
        static readonly Mesh[] meshes=new Mesh[(int)Part.Distant+1];
        static readonly V pivot=new V(0,.342f,-.068f);
        static float Ease(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));

        // A common rigid pose for the moving pieces and the two combined
        // meshes. Never scale armour, boots or handles to change their size.
        internal static void Placement(Part part,float t,out V point,out Q turn){
            turn=Q.identity;
            point=V.zero;
            if(part>=Part.Legs){
                float swing=Ease(.035f,.594f,t);
                float angle=48*swing;
                turn=Q.Euler(angle,0,0);
                point=pivot;
                if(part==Part.Legs)return;
                float length=.283f+(.322f/Cos(48*Deg2Rad)-.283f)*Ease(.486f,.736f,t);
                point+=turn*(V.down*length);
                if(part==Part.Shoes)turn=Q.identity;
                return;
            }
            if(part==Part.Top||part==Part.LeftTop||part==Part.RightTop){
                float delay=part==Part.Top?0:part==Part.RightTop?.064f:.114f;
                float lift=Ease(.286f+delay,.851f+delay,t);
                point.y=.598f*lift;
            }
            if(part==Part.Base||part==Part.Top)return;
            bool right=part==Part.Right||part==Part.RightTop;
            int side=right?1:-1;
            // The outermost leaf clears the other one's arc first.
            float open=right?Ease(0,.538f,t):Ease(.283f,.833f,t);
            turn=Q.Euler(0,-side*180*(1-open),0);
            var pin=new V(side*.265f,0,right?.096f:.048f);
            point+=pin+turn*(new V(side*.522f,0,0)-pin);
        }
        static void Draw(Transform node,Part part,Material surface,bool hand){
            int i=(int)part;
            if(!meshes[i])meshes[i]=FieldSignals.ScreenMesh(part);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=meshes[i];
            var r=node.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=surface;
            r.receiveShadows=true;
            r.shadowCastingMode=hand?ShadowCastingMode.Off:ShadowCastingMode.On;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            if(hand)r.allowOcclusionWhenDynamic=false;
        }
        internal static Transform Create(Transform parent,bool held){
            Material surface=FieldSignals.ScreenSurface();
            if(!surface)return null;
            int layer=parent?parent.gameObject.layer:0;
            Transform Child(Transform p,string name){
                var go=new GameObject(name){layer=layer};
                go.transform.SetParent(p,false);return go.transform;
            }
            var root=Child(parent,held?"Folded screen":"Field screen");
            if(held){Draw(root,Part.Folded,surface,true);return root;}
            var moving=Child(root,"Deployment");
            for(int i=0;i<(int)Part.Folded;i++){
                var part=(Part)i;
                Draw(Child(moving,part.ToString()),part,surface,false);
            }
            var fixedFrame=Child(root,"Locked");
            var far=Child(fixedFrame,"Distant");
            Draw(fixedFrame,Part.Open,surface,false);
            Draw(far,Part.Distant,surface,false);
            var lod=fixedFrame.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[]{
                new LOD(.043f,new Renderer[]{fixedFrame.GetComponent<MeshRenderer>()}),
                new LOD(.001f,new Renderer[]{far.GetComponent<MeshRenderer>()})
            });
            lod.RecalculateBounds();
            fixedFrame.gameObject.SetActive(false);
            Pose(root,0);
            return root;
        }
        internal static void Pose(Transform root,float unfold){
            if(!root||root.childCount<2)return;
            var moving=root.GetChild(0);
            bool locked=unfold>=1;
            if(moving.gameObject.activeSelf==locked){
                moving.gameObject.SetActive(!locked);
                root.GetChild(1).gameObject.SetActive(locked);
            }
            if(locked)return;
            for(int i=0;i<(int)Part.Folded;i++){
                Placement((Part)i,unfold,out var point,out var turn);
                moving.GetChild(i).SetLocalPositionAndRotation(point,turn);
            }
        }
        internal static void Hands(float deploy,out V at,out Q rotation,out V left,out Q leftTurn,out V right,out Q rightTurn){
            // Animate the handle midpoint. The pack swings below the hands,
            // then moves forward and down with them until the ground handoff.
            float load=Ease(0,.085f,deploy);
            float raise=Ease(.057f,.216f,deploy);
            float press=Ease(.206f,.45f,deploy);
            float drive=Ease(.169f,.369f,deploy);
            float free=Ease(.45f,.612f,deploy);
            float stow=Ease(.53f,.788f,deploy);
            float swing=Sin(PI*free);
            V middle=new V(-.014f*load+.027f*raise-.013f*press,
                -.228f-.041f*load+.105f*raise-.417f*press,
                .367f-.038f*load+.045f*raise+.165f*drive-.063f*press);
            rotation=Q.Euler(-11-6*load+22*raise-13*press,-5+8*raise-3*press,3-9*load+9*raise-3*press);
            at=middle-rotation*new V(0,.505f,-.118f);
            V spacing=rotation*V.right*.154f;
            V withdraw=new V(.075f*swing+.062f*free,.136f*free-.153f*stow,-.164f*free-.087f*stow);
            left=middle-spacing+new V(-withdraw.x,withdraw.y,withdraw.z);
            right=middle+spacing+withdraw;
            leftTurn=rotation*Q.Euler(4+18*free,9+18*free,4+27*free);
            rightTurn=rotation*Q.Euler(4+18*free,-9-18*free,-4-27*free);
        }
        internal static void Release(){
            for(int i=0;i<meshes.Length;i++){
                if(meshes[i])U.Destroy(meshes[i]);
                meshes[i]=null;
            }
            // The material and both maps belong to FieldSignals.ReleaseArt.
        }
    }

    // Use the existing atlas and shape builder. Dimensions below are mm.
    internal static partial class FieldSignals {
        internal static Material ScreenSurface()=>surface||Atlas()?surface:null;
        internal static Mesh ScreenMesh(FieldBarricadeArt.Part part)=>new Shape(false).Screen(part);
        sealed partial class Shape {
            internal Mesh Screen(FieldBarricadeArt.Part part){
                if(part==FieldBarricadeArt.Part.Distant){
                    Shell(OD,new V(0,640,0),new V(1550,1280,68));
                    for(int s=-1;s<=1;s+=2){
                        Shell(Gunmetal,new V(s*265,640,0),new V(28,1280,76));
                        Shell(Gunmetal,new V(s*205,181,-247),new V(26,482,29),0,Q.Euler(48,0,0));
                    }
                }else if(part==FieldBarricadeArt.Part.Folded||part==FieldBarricadeArt.Part.Open){
                    float t=part==FieldBarricadeArt.Part.Open?1:0;
                    for(int i=0;i<(int)FieldBarricadeArt.Part.Folded;i++){
                        int start=vertices.Count;
                        var section=(FieldBarricadeArt.Part)i;
                        ScreenSection(section);
                        FieldBarricadeArt.Placement(section,t,out var p,out var r);
                        for(int j=start;j<vertices.Count;j++)vertices[j]=p+r*vertices[j];
                    }
                }else ScreenSection(part);
                return Upload("Ballistic screen / "+part);
            }
            void ScreenSection(FieldBarricadeArt.Part part){
                if(part>=FieldBarricadeArt.Part.Legs){
                    for(int s=-1;s<=1;s+=2){
                        int x=s*205;
                        if(part==FieldBarricadeArt.Part.Legs){
                            Shell(Gunmetal,new V(x,-119,0),new V(33,250,32),4);
                            Shell(OD,new V(x,-118,-16),new V(20,195,3));
                            Shell(Metal,new V(x,-235,0),new V(40,24,38),4);
                            Round(Steel,new V(x,-235,-20),5,4,count:6);
                        }else if(part==FieldBarricadeArt.Part.Slides){
                            Shell(Metal,new V(x,125,0),new V(22,250,21));
                            Shell(Rubber,new V(x,16,0),new V(28,25,27),4);
                        }else{
                            Shell(Rubber,new V(x,-13,0),new V(99,14,83),10);
                            Shell(Metal,new V(x,-4,0),new V(83,9,70),5);
                            Round(Gunmetal,new V(x,0,0),13,49,across);
                            Round(Steel,new V(x,0,0),6,54,across,6,6);
                        }
                    }
                    return;
                }
                bool upper=part==FieldBarricadeArt.Part.Top||part==FieldBarricadeArt.Part.LeftTop||
                    part==FieldBarricadeArt.Part.RightTop;
                bool middle=part==FieldBarricadeArt.Part.Base||part==FieldBarricadeArt.Part.Top;
                int half=middle?262:253;
                float z=upper?-21:14;
                float thickness=upper?20:42;
                float front=z+thickness*.5f,rear=z-thickness*.5f;
                // Five stiffened fabric cells per leaf, with a double bound
                // edge and small interruptions along the stitched seams.
                Shell(Gunmetal,new V(0,341,z),new V(half*2,642,thickness-4),9);
                for(int k=0;k<5;k++){
                    float y=98+k*120;
                    Shell(k==2?Nylon:OD,new V(0,y,z),new V(half*2-42,115,thickness),9);
                    Shell(Olive,new V(0,y+50,front),new V(half*2-68,4,3));
                    Shell(Web,new V(0,y-47,rear),new V(half*2-72,5,3));
                    for(int s=-1;s<=1;s+=2){
                        float x=(half-37)*s;
                        Shell(Web,new V(x,y,rear),new V(16,116,3));
                        for(int j=0;j<4;j++){
                            float h=y-33+22*j;
                            Face(new V(x-1,h-6,rear-2),new V(x-1,h+6,rear-2),
                                new V(x+1,h+6,rear-2),new V(x+1,h-6,rear-2),Tan);
                        }
                    }
                }
                Shell(Rubber,new V(0,upper?672:11,z),new V(half*2,upper?20:22,thickness+6),6);
                for(int s=-1;s<=1;s+=2){
                    int x=s*(half-11);
                    Shell(Metal,new V(x,341,z),new V(22,656,thickness+5),4);
                    // Flexible overlap covers the pivot clearance when
                    // locked. It travels up with its own panel.
                    if(middle)Shell(Rubber,new V(s*265,341,z),new V(15,656,12),3);
                    Shell(Gunmetal,new V(x,341,front+3),new V(9,572,3));
                    for(int i=0;i<3;i++){
                        float h=51+290*i;
                        Round(Gunmetal,new V(x,h,rear-3),7,5,count:8);
                        Round(Steel,new V(x,h,rear-6),4,2,count:6);
                        Shell(Steel,new V(x+s*7,h+16+i*3,rear-3),new V(1.6f,8+i*3,1));
                    }
                }
                if(upper)return;
                // Rear rails and latch plates retain the sliding upper panel.
                for(int s=-1;s<=1;s+=2){
                    int x=s*(half-11);
                    Shell(Gunmetal,new V(x,341,-38),new V(22,642,7),4);
                    Shell(Metal,new V(x,625,-39),new V(22,55,10),5);
                    Shell(Rubber,new V(x,624,-42),new V(15,35,6),3);
                    Shell(Amber,new V(x,632,-46),new V(10,6,3));
                }
                Shell(Gunmetal,new V(0,16,-22),new V(half*2,21,32),5);
                Shell(Metal,new V(0,651,-40),new V(half*2-38,18,10),4);
                if(!middle){
                    int inward=part==FieldBarricadeArt.Part.Left?1:-1;
                    int depth=inward>0?48:96;
                    for(int k=0;k<2;k++){
                        int h=143+367*k;
                        Shell(Metal,new V(inward*237,h,(depth+32)*.5f),new V(32,28,depth-24),4);
                        Round(OD,new V(inward*257,h,depth),16,30,vertical);
                    }
                    return;
                }
                // Fixed cross members bridge the rail channels behind the
                // sliding panel. Handles and leg pivots stay on the base.
                foreach(int h in new[]{342,422,588})
                    Shell(Gunmetal,new V(0,h,-43),new V(513,26,12),4);
                Shell(Rubber,new V(0,507,-43),new V(66,169,10),6);
                Shell(Web,new V(0,507,-49),new V(44,174,5),3);
                Shell(Metal,new V(0,520,-52),new V(58,58,8),6);
                Shell(Gunmetal,new V(0,521,-58),new V(44,44,9),4);
                Shell(Amber,new V(0,529,-64),new V(30,6,4));
                Round(Steel,new V(0,511,-65),6,4,count:6);
                for(int s=-1;s<=1;s+=2){
                    int hinge=s<0?48:96;
                    for(int k=0;k<2;k++){
                        int h=143+367*k;
                        for(int j=-1;j<=1;j+=2){
                            Shell(Metal,new V(s*247,h+29*j,(hinge+32)*.5f),new V(29,24,hinge-24),4);
                            Round(Gunmetal,new V(s*265,h+29*j,hinge),14,25,vertical);
                        }
                        Round(Steel,new V(s*265,h,hinge),7,89,vertical);
                    }
                    int foot=s*205;
                    Shell(Gunmetal,new V(foot,342,-53),new V(48,53,35),6);
                    Round(Metal,new V(foot,342,-68),19,51,across);
                    Round(Steel,new V(foot,342,-68),8,55,across,8,6);
                    // Two U handles with ribbed overmould and captive pins.
                    int grip=s*154;
                    for(int k=-1;k<=1;k+=2){
                        float h=505+k*83;
                        Shell(Metal,new V(grip,h,-82),new V(27,23,82),4);
                        Round(Gunmetal,new V(grip,h,-118),19,24,vertical);
                        Round(Steel,new V(grip,h,-137),6,4,count:6);
                    }
                    Round(Rubber,new V(grip,505,-118),18,148,vertical,18,12);
                    for(int i=-4;i<=4;i++)Round(Gunmetal,new V(grip,505+i*14,-118),19,4,vertical);
                }
            }
        }
    }
}
