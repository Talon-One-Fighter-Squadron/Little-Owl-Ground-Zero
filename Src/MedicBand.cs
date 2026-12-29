using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Rider {
        bool medicBand;
        MeshRenderer sleeveMark;
        MaterialPropertyBlock sleevePose;
        internal void MedicSleeves(bool on){
            if(medicBand==on)return;
            medicBand=on;
            if(sleeveMark)sleeveMark.enabled=on;
            if(!on||!native||pendingUniform!=null||!uniform)return;
            if(formation!=null)formation.SetBand(this,true);
            else RenderBand();
        }
        bool AttachBand(){
            if(sleeveMark)return true;
            var dye=sharedUniform?.dye;
            if(dye==null||!dye.Bands())return false;
            var o=new GameObject("Medic / woven armbands"){layer=uniform.gameObject.layer};
            o.transform.SetParent(uniform.transform,false);
            o.AddComponent<MeshFilter>().sharedMesh=dye.wrap;
            sleeveMark=o.AddComponent<MeshRenderer>();
            sleeveMark.localBounds=poseBounds;
            sleeveMark.allowOcclusionWhenDynamic=false;
            sleeveMark.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            sleeveMark.shadowCastingMode=windowShadowOnly?ShadowCastingMode.ShadowsOnly:ShadowCastingMode.Off;
            var lod=o.AddComponent<LODGroup>();
            lod.SetLODs(new[]{new LOD(.078f*Airborne.AirObjects.ScreenDetail(),new Renderer[]{sleeveMark})});
            lod.size=1.8f;lod.localReferencePoint=V.zero;
            return true;
        }
        void RenderBand(){
            if(pendingUniform!=null||!AttachBand())return;
            if(sleevePose==null||!sleeveMark.sharedMaterial||sleeveMark.sharedMaterial.shader!=shader.shader){
                sleevePose=new MaterialPropertyBlock();
                sleeveMark.sharedMaterial=sharedUniform.dye.SoloBand(shader.shader,palaKit);
            }
            sleevePose.SetMatrixArray(skin,joints);
            sleeveMark.SetPropertyBlock(sleevePose);
        }
        sealed partial class PalaDye {
            internal Mesh wrap;
            Texture2D bindWrap,tape;
            Material soloB,soloP;
            void ReleaseBand(){
                if(wrap)U.Destroy(wrap);
                if(tape)U.Destroy(tape);
                if(bindWrap)U.Destroy(bindWrap);
                if(soloB)U.Destroy(soloB);
                if(soloP)U.Destroy(soloP);
            }
            // Intersect a radial line with the installed sleeve. Only the
            // outermost surface of a folded pocket should lift the strap.
            float Radius(int arm,float t,float d){
                float x=Cos(t),y=Sin(t),best=0;
                for(int i=0;i<sleeves.Count;i+=3){
                    var a=sleeves[i];if(a.arm!=arm)continue;
                    var b=sleeves[i+1];var c=sleeves[i+2];
                    float u=a.across*x-a.outward*y, v=b.across*x-b.outward*y-u, w=c.across*x-c.outward*y-u;
                    float h=d-a.down,j=b.down-a.down,k=c.down-a.down,det=v*k-w*j;
                    if(Abs(det)<.0000001f)continue;
                    float f=(-u*k-w*h)/det,g=(v*h+j*u)/det;
                    if(f<-.001f||g<-.001f||f+g>1.001f)continue;
                    float dist=x*(a.outward*(1-f-g)+f*b.outward+g*c.outward)+
                        y*(a.across*(1-f-g)+f*b.across+g*c.across);
                    if(dist<.125f)best=Max(best,dist);
                }
                return best;
            }
            // Closed rolled hems, two arms in one shared mesh. Each vertex
            // rides an upper-arm joint in the existing formation buffer.
            internal bool Bands(){
                if(wrap)return true;
                if(sleeves.Count==0)return false;
                const int n=24;
                var pos=new List<V>();var uv=new List<P>();var tri=new List<int>();
                var bone=new List<Color32>();
                var inv=basis.inverse;
                float[] rows={-.037f,-.037f,-.034f,-.030f,0,.030f,.034f,.037f,.037f};
                float[] rise={-.005f,.0025f,.004f,.0018f,.003f,.0018f,.004f,.0025f,-.005f};
                foreach(int arm in new[]{4,10}){
                    V start=bind[arm],axis=(bind[arm+1]-start).normalized;
                    V outer=V.ProjectOnPlane(arm==4?V.left:V.right,axis).normalized;
                    V tangent=V.Cross(axis,outer);
                    float[,] radius=new float[n,3];
                    for(int j=0;j<n;j++){
                        float t=2*PI*(j/(float)n-.5f);
                        for(int m=0;m<3;m++){
                            float len=.113f+.03f*(m-1);
                            float r=Max(Radius(arm,t,len),Radius(arm,t,len-.009f),Radius(arm,t,len+.009f));
                            radius[j,m]=r<.024f?.066f:r;
                        }
                    }
                    for(int j=0;j<=n;j++){
                        float u=j/(float)n,t=2*PI*(u-.5f);
                        V outDir=outer*Cos(t)+tangent*Sin(t);
                        float R(int m){
                            float r=radius[j%n,m];
                            return Max(r,(radius[(j+1)%n,m]+radius[(j+n-1)%n,m])*.32f+.36f*r);
                        }
                        float lo=R(0),hi=R(2),mid=Max(R(1),(lo+hi)*.5f);
                        for(int k=0;k<rows.Length;k++){
                            float y=rows[k];
                            float r=Lerp(mid,y<0?lo:hi,Abs(y)/.037f);
                            V p=start+axis*(.113f+y)+outDir*(r+.003f+rise[k]);
                            int i=pos.Count,prev=i-rows.Length;
                            pos.Add(inv.MultiplyPoint3x4(p));
                            uv.Add(new P(u,Clamp01(.5f-y/.074f)));
                            bone.Add(new Color32((byte)arm,16,0,0));
                            if(k==0||j==0)continue;
                            tri.Add(prev-1);tri.Add(i-1);tri.Add(i);
                            tri.Add(prev-1);tri.Add(i);tri.Add(prev);
                        }
                    }
                }
                wrap=new Mesh{name="Medic / bound tape"};
                wrap.SetVertices(pos);wrap.SetTriangles(tri,0);wrap.SetUVs(0,uv);
                wrap.RecalculateNormals();wrap.RecalculateTangents();wrap.bounds=poseBounds;
                wrap.UploadMeshData(true);
                bindWrap=new Texture2D(256,(bone.Count+255)/256,TextureFormat.RGBA32,false,true);
                var pixels=bindWrap.GetPixelData<Color32>(0);
                for(int i=0;i<bone.Count;i++)pixels[i]=bone[i];
                bindWrap.Apply(false,true);
                tape=new Texture2D(384,64,TextureFormat.RGBA32,true,false){name="Medic / woven twill",wrapModeV=TextureWrapMode.Clamp};
                var dye=tape.GetPixelData<Color32>(0);
                for(int j=0;j<64;j++)for(int i=0;i<384;i++){
                    int x=Abs(i-192),y=Abs(j-32);
                    int nap=((i*41+j*71+i*j*29)&15)-7+(((i+j)&3)==0?5:-1);
                    int v=91+nap;
                    if(y>=29)v-=36;
                    else if(y>24)v-=15;
                    else if(y==23||y==24)v+=i%6<4?16:-11;
                    if(x>170)v-=12;
                    bool mark=(x<19&&y<6)||(x<6&&y<19);
                    dye[j*384+i]=mark?new Color32((byte)(157+nap),(byte)(42+nap),(byte)(36+nap),255):
                        new Color32((byte)(v-7),(byte)v,(byte)(v-9),255);
                }
                tape.Apply(true,true);return true;
            }
            internal Material SoloBand(Shader sh,bool pala){
                if(pala)return soloP?soloP:soloP=MakeBand(sh,true);
                return soloB?soloB:soloB=MakeBand(sh,false);
            }
            internal Material MakeBand(Shader sh,bool pala){
                var m=new Material(sh){name="Woven sleeve marker",enableInstancing=true};
                m.SetTexture(uniforms[0],tape);m.SetTexture(binding,bindWrap);
                m.SetColor(tintKey,pala?new Color(.63f,.50f,.55f):new Color(.85f,.84f,.81f));
                m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",.105f);
                m.SetFloat("_BumpScale",0);m.SetFloat("_OcclusionStrength",0);
                return m;
            }
        }
    }
}
