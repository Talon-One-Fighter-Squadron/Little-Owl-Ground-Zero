using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldControl {
        internal static bool PositionFlash(Transform lip)=>view!=null&&view.PositionFlash(lip);
    }
    internal sealed partial class FieldArms {
        internal bool PositionFlash(Transform lip){
            if(!root||!root.gameObject.activeSelf||active!=HandItem.Weapon)return false;
            var gun=props[0];
            lip.SetPositionAndRotation(gun.TransformPoint(kit.Barrel(who.stores.shots)),gun.rotation);
            return true;
        }
        // Only the local ejection port gets this detail. Analytic flight
        // uses the existing shot counter, no additional physics or packets.
        struct Casing {
            internal Transform piece;
            internal V speed;
            internal GlobalPosition start;
            internal Q turn;
            internal float spin,age;
        }
        Casing[] cases;
        int slot;
        void CastCase(Transform gun,int shots,V travel){
            if(cases==null)cases=new Casing[6];
            ref var c=ref cases[slot];
            slot=(slot+1)%cases.Length;
            bool large=kit.job==Job.Grenadier||kit.job==Job.Cannon;
            if(!c.piece){
                c.piece=AirObjects.FirstPerson("Case",root);
                c.piece.localScale=large?new V(2.8f,2.8f,1.64f):V.one*(kit.heavy?1.61f:1);
            }
            float u=Sin(shots*5.331f);
            // Local sockets on the port side of each receiver. Use the
            // rolled weapon frame even when the camera is level.
            bool heron=kit.job==Job.Marksman;
            V port=kit.job==Job.Cannon?new V(kit.Barrel(shots).x,.044f,.132f):heron?new V(.024f,.108f,.066f):
                kit.job==Job.Gunner?new V(.037f,.114f,.148f):
                kit.tern?new V(.023f,.107f,.080f):new V(.043f,.104f,.046f);
            c.start=gun.TransformPoint(port).ToGlobalPosition();
            c.speed=travel+gun.rotation*(kit.job==Job.Cannon?new V((shots&1)==0?1.15f:-1.15f,-1.4f,-.21f):
                kit.job==Job.Gunner?new V(1.64f+.24f*u,.61f+.13f*u,-.20f-.13f*u):
                new V((heron?1.64f:2.18f)+.37f*u,
                (heron?1.15f:.91f)+.33f*u,-.11f-.32f*u));
            c.turn=gun.rotation;c.spin=1331+u*390;c.age=0;
            c.piece.SetPositionAndRotation(c.start.ToLocalPosition(),c.turn);
            AirObjects.Set(c.piece,true);
        }
        void StepCases(float dt,bool visible){
            for(int i=0;i<cases.Length;i++){
                ref var c=ref cases[i];if(!c.piece||!c.piece.gameObject.activeSelf)continue;
                float a=c.age+=dt;
                if(!visible||a>.225f){AirObjects.Set(c.piece,false);continue;}
                c.piece.SetPositionAndRotation(c.start.ToLocalPosition()+a*(c.speed-V.up*(4.905f*a)),
                    c.turn*Q.Euler(984*a,c.spin*a,721*a));
            }
        }
    }
}
