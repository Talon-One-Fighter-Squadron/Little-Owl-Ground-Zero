using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AH16N.Airborne {
    internal sealed partial class Deck {
        // On handoff the kinematic field body already exists, while a boot
        // can still be on the lip. A single overlapping box can kick a heavy
        // hinged door into the ground. Keep all exterior contacts, weapons,
        // damage and terrain collisions, and release only pairs we own.
        static readonly AccessTools.FieldRef<CargoRamp,AeroPart> leaf=
            AccessTools.FieldRefAccess<CargoRamp,AeroPart>("rampPart");
        struct LipPair {
            internal BoxCollider walker;
            internal Collider surface;
            internal float after;
        }
        Collider[] leafSurfaces;
        List<LipPair> lipPairs;
        float lipCheck,doorwayUntil;
        internal void StepAcross(Person p){
            if(!ramp||!p.body||!p.body.TryGetComponent<BoxCollider>(out var box)||!box.enabled)return;
            var panel=leaf(ramp);
            if(!panel)return;
            if(leafSurfaces==null)leafSurfaces=panel.GetComponentsInChildren<Collider>(true);
            // Early teams may pass the same opening again on their way to
            // their marker. While the file moves, their kinematic hit boxes
            // must not actuate the door. Only this transport's own hinged
            // panel is paired. An interrupted unload expires independently.
            if(walkOut)doorwayUntil=Time.time+4.25f;
            foreach(var surface in leafSurfaces){
                if(!surface||surface.isTrigger||!surface.enabled||!surface.gameObject.activeInHierarchy||
                   surface.attachedRigidbody!=panel.rb||Physics.GetIgnoreCollision(box,surface))continue;
                Physics.IgnoreCollision(box,surface,true);
                if(lipPairs==null)lipPairs=new List<LipPair>(walkOut?Mathf.Max(4,seats.Length):4);
                lipPairs.Add(new LipPair{walker=box,surface=surface,after=Time.time+.54f});
            }
        }
        void ReleaseLip(float now,bool closing=false){
            if(lipPairs==null||lipPairs.Count==0||(!closing&&now<lipCheck))return;
            lipCheck=now+.12f;
            // Constant time while the file is flowing. No per-soldier
            // proximity searches. Release on taxi, liftoff or cancellation.
            if(!closing&&now<doorwayUntil&&!stopped&&ramp&&ramp.enabled&&
               plane&&!plane.disabled&&plane.rb&&plane.rb.linearVelocity.sqrMagnitude<1.44f)return;
            for(int i=lipPairs.Count-1;i>=0;i--){
                var pair=lipPairs[i];
                if(!closing&&now<pair.after)continue;
                if(!SkidRelease.Clear(pair.walker,pair.surface)){
                    if(!closing&&now<pair.after+1.5f)continue;
                    // Cancellation, a disabled deck, or a walker still in the
                    // doorway. Keep rechecking on that body until separation.
                    if(!pair.walker.TryGetComponent<SkidRelease>(out var guard)){
                        guard=pair.walker.gameObject.AddComponent<SkidRelease>();
                        guard.walker=pair.walker;guard.pending=new List<Collider>(2);
                    }
                    guard.pending.Add(pair.surface);
                }
                lipPairs.RemoveAt(i);
            }
        }
    }
}
