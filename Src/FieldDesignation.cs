using UnityEngine;
using V=UnityEngine.Vector3;
namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        internal static void SetCode(Person p,byte code){
            var k=Equip(p);
            if(code<1||code>4)code=1;
            if(k.code==code)return;
            k.code=code;
            if(k.tool==Laser){
                // Act follows immediately with this input's look direction.
                // Do not relabel a previous sighting across the normal delay.
                k.recheck=0;Change(k);
            }
        }
        internal static Unit CodedTarget(Aircraft plane,int code)=>FindMark(plane,code,null);
        internal static bool CodedSpot(Aircraft plane,int code,Unit target)=>
            target&&FindMark(plane,code,target)==target;
        // Explicit code selection never converts a remembered contact into
        // a live mark. A launch can pin its original target with "required".
        static Unit FindMark(Aircraft plane,int code,Unit required){
            if(!plane||plane.disabled||code<1||code>4||!plane.NetworkHQ)return null;
            var side=plane.NetworkHQ;
            V eye=plane.transform.position,axis=plane.transform.forward;
            Unit best=null;
            float score=0;
            void Accept(Unit u){
                if(!u||u==best||required&&u!=required||!side.IsTargetLased(u)||!Identified(side,u))return;
                if(required){best=u;return;}
                V delta=AirWatch.Centre(u)-eye;
                if(delta.sqrMagnitude>15000f*15000f)return;
                float dot=V.Dot(axis,delta.normalized);
                if(dot>score){best=u;score=dot;}
            }
            for(int i=0;i<active.Count;i++){
                var k=active[i];
                if(k.side!=side||k.tool!=Laser||k.code!=code||k.state!=Response.Paint)continue;
                Accept(k.spot);
                if(k.tracks!=null){Accept(k.Mark(1));Accept(k.Mark(2));}
                if(required&&best)return best;
            }
            if(required&&best||!AirNetwork.Playing)return best;
            for(int i=pilotCodes.Count-1;i>=0;i--){
                var sender=pilotCodes[i];
                if(sender.code!=code||sender.side!=side||sender.aircraft==plane.NetId)continue;
                var a=sender.plane?sender.plane:AirNetwork.Entity<Aircraft>(sender.aircraft);
                // Already at this sender's slot. Validate it once rather
                // than searching the pilot list again for every aircraft.
                if(!a||a==plane||a.disabled||a.NetworkHQ!=side||a.NetId!=sender.aircraft||ValidCode(a,i)!=code)continue;
                var d=a.GetLaserDesignator();
                if(!d)continue;
                var marks=d.GetLasedTargets();
                if(marks!=null)foreach(var u in marks){Accept(u);if(required&&best)return best;}
            }
            return best;
        }
    }
}
