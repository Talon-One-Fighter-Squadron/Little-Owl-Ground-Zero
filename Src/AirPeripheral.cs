using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AH16N.Airborne {
    internal static partial class AirObjects {
        // The field units all use the same cloth tint and finish. Put those
        // constants on one copy per source material so no per-person override
        // is required on the neck seals. Leave shared game materials alone.
        static readonly Dictionary<Material,Material> necks=new Dictionary<Material,Material>(2);
        static readonly Dictionary<Material,Material> sleeves=new Dictionary<Material,Material>(2);
        static readonly List<MeshRenderer> batchParts=new List<MeshRenderer>(8);
        internal static void Batch(Transform part,MaterialPropertyBlock cloth=null){
            if(!part||!SystemInfo.supportsInstancing)return;
            var group=cloth!=null?necks:sleeves;
            part.GetComponentsInChildren(true,batchParts);
            foreach(var renderer in batchParts){
                var source=renderer.sharedMaterial;
                if(!source||source.renderQueue>(int)RenderQueue.GeometryLast)continue;
                if(!group.TryGetValue(source,out var finish)){
                    finish=new Material(source){hideFlags=HideFlags.HideAndDontSave,enableInstancing=true};
                    finish.name="Airborne / "+source.name;
                    if(cloth!=null){
                        finish.SetColor("_BaseColor",cloth.GetColor("_BaseColor"));
                        finish.SetColor("_EmissionColor",cloth.GetColor("_EmissionColor"));
                        finish.SetFloat("_Smoothness",cloth.GetFloat("_Smoothness"));
                        finish.SetFloat("_Metallic",cloth.GetFloat("_Metallic"));
                    }
                    finish.renderQueue=(int)RenderQueue.Geometry+(cloth!=null?5:6);
                    group[source]=finish;
                }
                if(cloth!=null)renderer.SetPropertyBlock(null);
                renderer.sharedMaterial=finish;
            }
            batchParts.Clear();
        }
        static void ReleaseBatches(){
            foreach(var entry in necks.Values)if(entry)Object.Destroy(entry);
            foreach(var entry in sleeves.Values)if(entry)Object.Destroy(entry);
            necks.Clear();sleeves.Clear();batchParts.Clear();
        }
    }
}
