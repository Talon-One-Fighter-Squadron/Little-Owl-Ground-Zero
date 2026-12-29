using HarmonyLib;
using UnityEngine;
using Effect=ParticleEffectManager.PrefabEffect;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldGunner {
        static AccessTools.FieldRef<BulletSim,Effect[]> effects;
        // BulletSim has one private effect array per firing gun. The other
        // window may have the exact same WeaponInfo, so compare by array.
        internal static void ContactEffect(Effect effect,V point,Q rotation,Unit owner,Effect[] set){
            if(guns.Count!=0&&owner is Aircraft&&set!=null&&set.Length>=4){
                foreach(var entry in guns){
                    var s=entry.Value;
                    if(!ReferenceEquals(s.air,owner)||!s.linked||s.occupant==0||!s.gun)continue;
                    var sim=simulation(s.gun);
                    if(!sim||!ReferenceEquals(effects(sim),set))continue;
                    int surface=ReferenceEquals(set[0],effect)?0:ReferenceEquals(set[1],effect)?1:
                        ReferenceEquals(set[2],effect)?2:ReferenceEquals(set[3],effect)?3:-1;
                    if(surface<0||!s.muzzle)break;
                    float d2=(point-s.muzzle.position).sqrMagnitude;
                    if(d2<=110*110||d2>=36000000f)break;
                    // A guest replays a shot with newly sampled spread.
                    // Use the actual surface contact from the host instead.
                    if(!AirNetwork.Authority){
                        if(s==mine)return;
                        break;
                    }
                    if(s==mine){ShowContact(surface,point,rotation*V.forward);return;}
                    if(s.crewLink!=null&&s.gunner&&s.gunner.HQ==s.air.NetworkHQ){
                        s.impactTicket=s.ticket;s.hitSurface=surface;
                        s.hitPoint=point.ToGlobalPosition().AsVector3();
                        s.hitFacing=rotation*V.forward;
                    }
                    break;
                }
            }
            effect.Play(point,rotation);
        }

        // Use this gun's own terrain, concrete, armor or water effect.
        // No shared prefab edits, raycasts, damage feedback or HUD objects.
        static void ShowContact(int surface,V point,V outgoing){
            var s=mine;
            if(s==null||!s.gun)return;
            var sim=simulation(s.gun);
            if(!sim)return;
            var set=effects(sim);
            if(set==null||surface<0||surface>=set.Length)return;
            var fx=set[surface];
            if(fx==null||!fx.gameObject)return;
            fx.Play(point,Q.LookRotation(outgoing));
            var cam=FieldView.Lens;
            if(!cam||!FieldView.Active||fx.systems==null||fx.systems.Length==0)return;
            var ps=fx.systems[0];
            if(!ps||!ps.gameObject.activeInHierarchy)return;
            V to=point-cam.transform.position;
            float z=V.Dot(to,cam.transform.forward);
            if(z<110)return;
            // One short-lived particle using the native system's texture,
            // colour and curves. Clamp its footprint, even at extreme range.
            float width=z*Tan(cam.fieldOfView*Deg2Rad*.5f)*.017f;
            float size=Clamp(width,1.1f,surface==2?4.5f:8f);
            var extra=new ParticleSystem.EmitParams{
                position=point.ToGlobalPosition().AsVector3(),
                velocity=outgoing*(surface==3?3f:1.25f),
                startSize=size,startLifetime=surface==2?.24f:.40f
            };
            ps.Emit(extra,1);
        }
    }
}
