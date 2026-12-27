using UnityEngine;
using System.Collections.Generic;

namespace AH16N {
    internal sealed partial class Rider {
        // The cockpit pass uses its own projection. Playing that second
        // pass on top of a field soldier offsets the head, gear and hands.
        // Move only visuals inherited from the aircraft, and remember the
        // exact set for re-entry. Never change a unit's collision layers.
        static readonly List<Renderer> scanUniform=new List<Renderer>(96);
        List<GameObject> flightView;
        internal void InWorld(){
            if(!Root)return;
            Root.GetComponentsInChildren(true,scanUniform);
            foreach(var r in scanUniform){
                if(!r)continue;
                var go=r.gameObject;
                if(go.layer!=PhysicsLayers.CockpitAndExternal||go.TryGetComponent<Collider>(out _))continue;
                if(flightView==null)flightView=new List<GameObject>(64);
                flightView.Add(go);go.layer=PhysicsLayers.Default;
            }
            scanUniform.Clear();
        }
        internal void InCabin(){
            if(flightView==null)return;
            foreach(var go in flightView)if(go&&go.layer==PhysicsLayers.Default)go.layer=PhysicsLayers.CockpitAndExternal;
            flightView.Clear();
        }
    }
}
