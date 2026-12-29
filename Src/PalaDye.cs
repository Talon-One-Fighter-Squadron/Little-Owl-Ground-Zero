using System;
using System.Collections.Generic;
using UnityEngine;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Rider {
        readonly bool palaKit;
        internal bool UniformPending=>pendingUniform!=null;
        // Fit the sleeve markings to the original garment, before skinning,
        // so the fabric bends with the arms in every pose and at every LOD.
        // Only a small list of sleeve triangles survives mesh construction.
        sealed partial class PalaDye {
            struct Patch {
                public P uv;
                public int arm;
                public float down,across,outward;
            }
            List<Patch> sleeves=new List<Patch>(640);
            Texture2D fabric;
            bool attempted;
            internal PalaDye(Mesh mesh,Texture2D weights){
                var skin=weights.GetPixelData<Color32>(0);
                var indices=mesh.triangles;var vertices=mesh.vertices;var uv=mesh.uv;
                if(uv.Length!=vertices.Length)return;
                for(int i=0;i<indices.Length;i+=3){
                    int a=indices[i],b=indices[i+1],c=indices[i+2];
                    int arm=Joint(skin[a]);
                    if((arm!=4&&arm!=10)||arm!=Joint(skin[b])||arm!=Joint(skin[c]))continue;
                    V start=bind[arm],axis=(bind[arm+1]-start).normalized;
                    float Depth(int id)=>V.Dot(basis.MultiplyPoint3x4(vertices[id])-start,axis);
                    float x=Depth(a),y=Depth(b),z=Depth(c);
                    if(Max(x,Max(y,z))<.06f||Min(x,Min(y,z))>.17f)continue;
                    V outDir=V.ProjectOnPlane(arm==4?V.left:V.right,axis).normalized;
                    V along=V.Cross(axis,outDir);
                    Patch Sample(int id,float depth){
                        V local=basis.MultiplyPoint3x4(vertices[id])-start-axis*depth;
                        return new Patch{arm=arm,uv=uv[id],down=depth,across=V.Dot(local,along),outward=V.Dot(local,outDir)};
                    }
                    sleeves.Add(Sample(a,x));sleeves.Add(Sample(b,y));sleeves.Add(Sample(c,z));
                }
            }
            static int Joint(Color32 w){
                int a=255-w.b-w.a;
                return a>=w.b&&a>=w.a?w.r&15:w.b>=w.a?w.r>>4:w.g&15;
            }
            internal Texture2D Fabric(Texture original){
                if(attempted)return fabric;
                if(!original||sleeves.Count==0)return null;
                attempted=true;
                int w=original.width,h=original.height;
                if(w<64||w>2048||h<64||h>2048)return null;
                var previous=RenderTexture.active;
                var temp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                try{
                    // One private in-memory colour map shared by the faction.
                    // Never mutate the game material or export a texture.
                    Graphics.Blit(original,temp);
                    RenderTexture.active=temp;
                    fabric=new Texture2D(w,h,TextureFormat.RGBA32,true,false){
                        name="Ground Zero / PALA sleeve",hideFlags=HideFlags.HideAndDontSave,
                        filterMode=FilterMode.Trilinear,anisoLevel=original.anisoLevel,wrapMode=original.wrapMode};
                    fabric.ReadPixels(new Rect(0,0,w,h),0,0,false);
                    var pixels=fabric.GetPixelData<Color32>(0);
                    P scale=new P(w,h);
                    for(int k=0;k<sleeves.Count;k+=3){
                        Patch a=sleeves[k],b=sleeves[k+1],c=sleeves[k+2];
                        P u=P.Scale(a.uv,scale),v=P.Scale(b.uv,scale),s=P.Scale(c.uv,scale);
                        int x0=Max(0,FloorToInt(Min(u.x,Min(v.x,s.x)))),y0=Max(0,FloorToInt(Min(u.y,Min(v.y,s.y))));
                        int x1=Min(w-1,FloorToInt(Max(u.x,Max(v.x,s.x)))),y1=Min(h-1,FloorToInt(Max(u.y,Max(v.y,s.y))));
                        if(x1-x0>w/3||y1-y0>h/3)continue;
                        v-=u;s-=u;
                        float det=v.x*s.y-v.y*s.x;
                        if(Abs(det)<.001f)continue;
                        float inv=1/det;
                        for(int j=y0;j<=y1;j++)for(int i=x0;i<=x1;i++){
                            float dx=i+.5f-u.x,dy=j+.5f-u.y;
                            float r=(dx*s.y-dy*s.x)*inv,t=(dy*v.x-dx*v.y)*inv;
                            if(r<0||t<0||r+t>1)continue;
                            float d=a.down+(b.down-a.down)*r+(c.down-a.down)*t;
                            if(d<.08f||d>.151f||d>.122f&&d<.135f)continue;
                            int index=j*w+i;
                            var color=pixels[index];
                            int l=(color.r+color.g*2+color.b)/4;
                            pixels[index]=new Color32((byte)Min(248,110+l),(byte)(18+l/5),(byte)(19+l/5),color.a);
                        }
                    }
                    fabric.Apply(true,true);
                }catch(Exception ex){
                    if(fabric)U.Destroy(fabric);fabric=null;LittleOwl.Log.LogWarning("Keeping standard sleeve "+ex.Message);
                }finally{
                    RenderTexture.active=previous;RenderTexture.ReleaseTemporary(temp);
                }
                return fabric;
            }
            internal void Release(){if(fabric)U.Destroy(fabric);fabric=null;ReleaseBand();}
        }
    }
}
