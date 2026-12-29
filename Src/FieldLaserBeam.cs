using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using U=UnityEngine.Object;

namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        // A depth-tested near-infrared trace. Pool only currently visible
        // friendly designations and give the observer's own beam priority.
        static readonly LineRenderer[] beams=new LineRenderer[6];
        static Material traceMaterial;
        static int beamsUsed;
        internal static bool BeamVisible=>beamsUsed>0;
        static void ReleaseBeams(){
            for(int i=0;i<beams.Length;i++){
                if(beams[i])U.Destroy(beams[i].gameObject);
                beams[i]=null;
            }
            if(traceMaterial)U.Destroy(traceMaterial);
            traceMaterial=null;beamsUsed=0;
        }
        static void TraceBeam(int n,V start,V end,bool own){
            if(!traceMaterial){
                var shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!shader||!shader.isSupported)return;
                traceMaterial=new Material(shader){name="IR scatter",hideFlags=Transient};
                RescueWake.SetTransparent(traceMaterial);
                traceMaterial.SetFloat("_DstBlend",(float)BlendMode.One);
                traceMaterial.SetColor(baseColour,new Color(.02f,.03f,.02f,.28f));
                traceMaterial.SetColor(luminous,new Color(.73f,1.44f,.81f));
                traceMaterial.EnableKeyword("_EMISSION");
                traceMaterial.renderQueue=3036;
            }
            var line=beams[n];
            if(!line){
                var o=new GameObject("Designator / IR"){hideFlags=Transient};
                beams[n]=line=o.AddComponent<LineRenderer>();
                line.useWorldSpace=true;line.sharedMaterial=traceMaterial;
                line.positionCount=2;line.shadowCastingMode=ShadowCastingMode.Off;
                line.receiveShadows=false;line.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }
            line.startWidth=own?.00056f:.021f;
            line.endWidth=own?.039f:.085f;
            line.SetPosition(0,start);line.SetPosition(1,end);
            if(!line.enabled)line.enabled=true;
        }
        internal static void ShowBeams(){
            int n=0;
            if(spots>0&&FieldView.Night){
                FactionHQ side;
                if(FieldControl.Active)side=FieldControl.local.team.faction;
                else GameManager.GetLocalHQ(out side);
                var p=FieldControl.local;
                var k=p?.signals;
                var cam=FieldView.Lens;
                if(cam&&FieldControl.Emitting&&k!=null&&k.tool==Laser&&k.side==side&&k.state==Response.Paint&&k.spot){
                    var t=cam.transform;
                    V start=t.TransformPoint(.039f,-.029f,.123f);
                    for(int j=0;j<k.Marks;j++)TraceBeam(n++,start,MarkPoint(k,j),true);
                }
                for(int i=0;i<active.Count&&n<beams.Length;i++){
                    k=active[i];
                    if(k.owner==p||k.side!=side||k.tool!=Laser||k.state!=Response.Paint||!k.spot)continue;
                    V from=FieldStand.IsRemote(k.owner)?FieldStand.Origin(k.owner):k.hand?k.hand.position:k.owner.Eye;
                    for(int j=0;j<k.Marks&&n<beams.Length;j++)TraceBeam(n++,from,MarkPoint(k,j),false);
                }
            }
            for(int i=n;i<beamsUsed;i++)if(beams[i])beams[i].enabled=false;
            beamsUsed=traceMaterial?n:0;
        }
    }
}
