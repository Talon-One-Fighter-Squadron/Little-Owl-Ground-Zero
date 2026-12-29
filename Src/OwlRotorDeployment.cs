using HarmonyLib;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class RotorVisual {
        // Carry the same visual shutter across the cradle-to-aircraft boundary.
        // Geometry is purely cosmetic. No powered shaft or collider in the bay.
        internal sealed class Deployment {
            readonly Ribbon[] trails=new Ribbon[6];
            Ribbon aftTrail;
            Transform[] blades;
            MeshRenderer[] spars;
            MeshRenderer fanRenderer;
            Material bladeBase,tailBase;
            Finish vane,foil;
            Texture2D film;
            bool ready,turning;
            internal void Prepare(Aircraft model,MeshRenderer[] spans,MeshRenderer tail,Transform[] joints){
                try{
                    var arm=model.GetComponentInChildren<SwashRotor>(true);
                    var row=AccessTools.Field(typeof(SwashRotor),"segments")?.GetValue(arm) as System.Array;
                    if(row==null||row.Length==0||!tail)return;
                    var section=new Surface(row.GetValue(0));
                    var fan=new Surface(model.GetComponentInChildren<DuctedFan>(true));
                    film=Density();
                    blades=joints;spars=spans;fanRenderer=tail;
                    bladeBase=spans[0].sharedMaterial;tailBase=tail.sharedMaterial;
                    foil=new Finish(section,film);vane=new Finish(fan,film);
                    for(int i=0;i<6;i++)trails[i]=new Ribbon(joints[i],spans[i*5],foil.wash,false);
                    aftTrail=new Ribbon(tail.transform,tail,vane.wash,true);
                    ready=true;
                }catch(System.Exception error){
                    Release();
                    LittleOwl.Log?.LogWarning("Owl deployment retaining solid blades. "+error.Message);
                }
            }
            internal void Spin(Transform hub,float speed){
                if(!ready||!Finite(speed))return;
                float rear=6.18f*speed;
                if(speed<=65&&rear<=350&&!turning)return;
                float light=LevelInfo.i?Lerp(.33f,1f,Clamp01(LevelInfo.i.GetAmbientLight()*2)):1f;
                float mix=SmoothStep(0,1,InverseLerp(65,305,speed));
                float tailMix=SmoothStep(0,1,InverseLerp(350,1470,rear));
                foil.Set(mix,light,Lerp(.29f,.095f,InverseLerp(280,505,speed)));
                vane.Set(tailMix,light,Lerp(.2f,.061f,InverseLerp(1220,2900,rear)));
                if((mix>0)!=turning){
                    turning=mix>0;
                    foreach(var s in spars)s.sharedMaterial=turning?foil.spar:bladeBase;
                }
                for(int i=0;i<6;i++){
                    if(turning)trails[i].Lift(blades[i],hub,3.794f,speed);
                    else trails[i].Hide();
                }
                if(tailMix>0){fanRenderer.sharedMaterial=vane.spar;aftTrail.Fan(null,rear);}
                else{fanRenderer.sharedMaterial=tailBase;aftTrail.Hide();}
            }
            internal void Release(){
                ready=false;
                foreach(var arm in trails)arm?.Release();
                aftTrail?.Release();vane?.Release();foil?.Release();
                if(film)Destroy(film);
            }
        }
    }
}
