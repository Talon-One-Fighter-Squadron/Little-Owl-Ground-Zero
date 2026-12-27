using System;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // Dimensions in door space. The undercut and raised rack follow the
    // wheel arches. A narrower crown keeps insulation behind sloping armour.
    internal readonly struct WellFit {
        readonly float low,waist,crown,top,threshold,pad,front,shoulder;
        internal readonly float chairRise;
        WellFit(float floor,float belt,float upper,float roof,float inset,float sill,float knee,float level,float rise){
            low=floor;waist=belt;crown=upper;top=roof;front=inset;threshold=sill;
            pad=knee;shoulder=level;chairRise=rise;
        }
        internal static WellFit For(MotorLayout fit){
            switch(fit.hull){
                case "truck2_MRAP":return new WellFit(.544f,1.078f,.986f,1.586f,.107f,.018f,.339f,1.01f,.316f);
                case "6x6_1_chassis":return new WellFit(.618f,1.088f,1.004f,1.525f,.144f,.006f,.70f,1.02f,.307f);
                case "AFV8_chassis":return new WellFit(.763f,1.097f,1.065f,1.362f,.17f,.049f,.631f,1.03f,.34f);
                // End inside the lower rubber surround, past both track recesses.
                case "linebreaker_IFV_chassis_LOD0":return new WellFit(.776f,1.08f,1.045f,1.338f,.451f,.078f,.648f,1.03f,.301f);
                case "lcv45_body":return new WellFit(.651f,.88f,.644f,1.195f,.208f,.235f,.474f,.742f,.30f);
                case "HLT_chassis":return new WellFit(.423f,.529f,.448f,1.166f,.221f,.054f,.498f,.911f,0);
                case "lighttruck1_chassis":return new WellFit(.448f,.528f,.453f,1.154f,.283f,.037f,.373f,.914f,0);
                default:return new WellFit(.422f,.509f,.435f,1.313f,.201f,.181f,.434f,.932f,0);
            }
        }
        internal V Shape(V v,bool scout,float depth){
            float y=LerpUnclamped(threshold,top,InverseLerp(0,1,v.y));
            if(v.y>1)y+=(v.y-1)*.93f;
            if(v.y<0)y+=v.y*.41f;
            float floorWidth=Lerp(low,waist,InverseLerp(threshold,pad,y));
            float half=Lerp(floorWidth,crown,InverseLerp(shoulder,top,y));
            float x=v.x*(scout?1f/Max(.55f,1-.306f*v.y):1f);
            return new V(x*(half/.516f),y,LerpUnclamped(front,depth+.039f,v.z));
        }
        // Keep the contact surface at its original height. Shorten the seat
        // supports beneath it so they finish on the wheel housings.
        internal V Chair(V p,MotorLayout bay){
            float t=bay.SpareDoor?.43f:.365f;
            if(p.y<t)p.y=LerpUnclamped(chairRise,t,p.y/t);
            if(bay.hull=="6x6_1_chassis"&&p.z<0)p.z*=Lerp(.56f,1,InverseLerp(.47f,.8f,p.y));
            if(bay.hull=="linebreaker_IFV_chassis_LOD0"&&p.z<0)p.z*=.916f;
            return p;
        }
    }

    internal static partial class AirObjects {
        // Fit once per distinct compartment, including all LODs, before
        // the first door opens. No extra materials, cameras or runtime ticks.
        static Transform Furnish(string key,string source,Transform root,V position,Func<V,V> map){
            Load();
            if(!shapes.ContainsKey(key)){
                var fitted=new Mesh[3];
                for(int j=0;j<fitted.Length;j++){
                    var mesh=fitted[j]=UnityEngine.Object.Instantiate(shapes[source][j]);
                    mesh.name=key+" "+j;
                    var verts=mesh.vertices;
                    for(int i=0;i<verts.Length;i++)verts[i]=map(verts[i]);
                    mesh.vertices=verts;
                    mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(true);
                }
                shapes.Add(key,fitted);
            }
            var t=Attach(key,root,position);t.name=source;return t;
        }
        internal static void Liner(MotorLayout bay,WellFit fit,Transform root,float depth){
            string source=bay.SpareDoor?"ScoutWell":"CabinTunnel";
            Furnish(source+"/"+bay.hull+"/"+bay.count,source,root,V.zero,p=>fit.Shape(p,bay.SpareDoor,depth));
        }
        internal static Transform Cushion(MotorLayout bay,WellFit fit,Transform root,V at){
            if(bay.Side)return Attach("Seat",root,at);
            return Furnish("Seat/"+bay.hull,"Seat",root,at,p=>fit.Chair(p,bay));
        }
    }
}
