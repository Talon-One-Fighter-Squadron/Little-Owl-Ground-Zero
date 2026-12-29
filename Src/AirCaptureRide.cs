using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    // Only look at friendly reports. Share one short-lived assessment among
    // the column. No traffic, overlap queries or new soldier sensors.
    internal sealed partial class Flight {
        struct Defense {
            internal Airbase site;
            internal FactionHQ side;
            internal float until;
            internal int pressure;
        }
        readonly Defense[] reports=new Defense[12];
        int reportHead;
        internal int Defenders(FactionHQ side,Airbase site,float now){
            if(!site||!site.center||!side)return 0;
            foreach(var r in reports)
                if(r.site==site&&r.side==side&&r.until>now)return r.pressure;
            var pin=site.center.position.ToGlobalPosition();
            float t=Time.timeSinceLevelLoad;
            int score=0;
            foreach(var entry in side.trackingDatabase){
                var plot=entry.Value;
                if(plot==null||t-plot.lastSpottedTime>8f)continue;
                var delta=plot.lastKnownPosition-pin;
                if(delta.sqrMagnitude>265*265||!plot.TryGetUnit(out var u)||!u||u.disabled||
                   u.NetworkHQ==side||!u.NetworkHQ||!u.NetworkHQ.faction||
                   FactionHelper.EmptyOrNoFactionOrNeutral(u.NetworkHQ.faction.factionName))continue;
                // The opposing foot grid sleeps when this entire column is
                // mounted. Match only already reported IDs to active bodies.
                int weight=0;
                if(u is Container body){
                    if(outboard.TryGetValue(body,out var soldier)&&soldier.body==body&&
                       soldier.state==State.Field&&soldier.capturing&&!soldier.on)weight=1;
                }else if(u is GroundVehicle car)weight=world.For(car)?.armed==true||DropEscort.Armed(car)?3:1;
                else if(u is Building&&world.For(u)?.armed==true)weight=3;
                if(weight==0)continue;
                score+=delta.sqrMagnitude>193*193||t-plot.lastSpottedTime>4f?1:weight;
                if(score>=8){score=8;break;}
            }
            reports[reportHead]=new Defense{site=site,side=side,until=now+.95f,pressure=score};
            reportHead=(reportHead+1)%reports.Length;
            return score;
        }
    }
    internal sealed partial class Truck {
        // The squad keeps the flag as its real objective. Only the driver's
        // parking position changes. Do not send a close vehicle backwards.
        internal static float CaptureStop(int pressure,bool armored)=>
            (armored?49f:69f)+Min(8,pressure)*16f;
        static bool Assault(Goal g)=>g.task==Directive.Attack&&g.field&&g.contested&&!g.target;
        float nextReport,plannedStop;
        bool BreakApproach(float now){
            if(plannedStop<=0||now<nextReport||!OurDrive()||shiftCount!=0||
               root.up.y<.967f||mount.IsSlung()||!Assault(destination))return false;
            var pin=destination.At;
            float dist=Flat(root.position-pin).magnitude;
            if(dist>255f)return false;
            nextReport=now+.62f;
            float need=CaptureStop(Flight.action.Defenders(side,destination.field,now),CanPush(destination));
            if(need<plannedStop+13f||dist>need+14f||dist<plannedStop+9f)return false;
            var stop=root.position+V.ClampMagnitude(Flat(mount.rb.linearVelocity)*.53f,11f);
            if(!LandingRoutes.Parking(stop,out var safe)||!LandingRoutes.FootPass(safe,pin))return false;
            plannedStop=dist;
            return true;
        }
    }
}
