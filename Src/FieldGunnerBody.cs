using UnityEngine;
using UnityEngine.Rendering;

namespace AH16N.Airborne {
    internal static partial class FieldGunner {
        // Both Ibis door fits share a fixed gunner baked into the bracket.
        // Its third material draws only the 3,814-vertex pilot. Never hide
        // the entire renderer or change the material shared by the pilots.
        internal sealed class WindowBody {
            const int Body=2;
            readonly Renderer mount;
            readonly Material original,cover;
            bool covered;
            internal WindowBody(Seat s){
                mount=s.point.Pylon;
                if(!mount||mount.name!="windowMount_"+s.Door)return;
                var filter=mount.GetComponent<MeshFilter>();
                var mesh=filter?filter.sharedMesh:null;
                if(!mesh||mesh.subMeshCount!=4||mesh.GetIndexCount(0)!=396||mesh.GetIndexCount(1)!=222||
                   mesh.GetIndexCount(Body)!=17637||mesh.GetIndexCount(3)!=3972)return;
                var slots=mount.sharedMaterials;
                if(slots.Length!=4||!slots[Body])return;
                original=slots[Body];
                if(!original.shader||original.shader.name!="Universal Render Pipeline/Lit")return;
                // This stock mesh is GPU-only. Preserve its geometry, LOD
                // and hardware slots. Leave colour, alpha and depth intact.
                cover=new Material(original){
                    name="Ibis occupied window",hideFlags=HideFlags.HideAndDontSave,
                    renderQueue=(int)RenderQueue.Transparent
                };
                cover.SetOverrideTag("RenderType","Transparent");
                cover.SetFloat("_Surface",1);
                cover.SetFloat("_SrcBlend",(float)BlendMode.Zero);
                cover.SetFloat("_DstBlend",(float)BlendMode.One);
                cover.SetFloat("_SrcBlendAlpha",(float)BlendMode.Zero);
                cover.SetFloat("_DstBlendAlpha",(float)BlendMode.One);
                cover.SetFloat("_ZWrite",0);
                foreach(var pass in new[]{"ShadowCaster","DepthOnly","DepthNormals","DepthNormalsOnly","MotionVectors","XRMotionVectors"})
                    cover.SetShaderPassEnabled(pass,false);
            }
            internal void Cover(bool value){
                if(covered==value||!mount||!cover)return;
                covered=value;
                var slots=mount.sharedMaterials;
                // Do not overwrite a later replacement on this aircraft.
                if(slots.Length<=Body||slots[Body]!=(value?original:cover))return;
                slots[Body]=value?cover:original;
                mount.sharedMaterials=slots;
            }
            internal void Release(){
                Cover(false);
                if(cover)Object.Destroy(cover);
            }
        }
    }
}
