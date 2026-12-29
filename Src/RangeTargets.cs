using NuclearOption.SavedMission;
using UnityEngine;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        // Suppress autonomous target choice only. The player's usual sight,
        // launcher, ammunition and damage checks still apply.
        internal bool rangeSafe;
    }
    internal static class RangeTargets {
        const string MissionName="GZ - Launcher Range";
        static bool Active=>GameManager.gameState==GameState.SinglePlayer&&MissionManager.CurrentMission?.Name==MissionName;

        internal static void Prepare(FootDetail detail){
            if(!Active||detail.saved.faction!="Boscali")return;
            var row=detail.saved;
            if(!(row.type=="GZ_Foot_AT"&&row.UniqueName=="GZ Training - Javelin")&&
               !(row.type=="GZ_Foot_AA"&&row.UniqueName=="GZ Training - Stinger"))return;
            foreach(var soldier in detail.roster)soldier.rangeSafe=true;
            // The mission runner creates all initial units before starting its
            // first objective. Attach once per runner, even on mission restart.
            var runner=MissionManager.Runner;
            if(runner==null)return;
            runner.OnObjectiveStart-=SetTargets;
            runner.OnObjectiveStart+=SetTargets;
        }
        static void SetTargets(Objective objective){
            MissionManager.Runner.OnObjectiveStart-=SetTargets;
            if(!Active||objective.SavedObjective.UniqueName!="Mission Start")return;
            var mission=MissionManager.CurrentMission;
            // Native mission outcomes set the two targets' ammo to zero and
            // reveal them. Only the tank and empty VTOL need their motion held.
            foreach(var row in mission.vehicles){
                if(row.faction!="Primeva"||row.type!="MBT1"||row.UniqueName!="GZ Training - Tank"||
                   !(row.Unit is GroundVehicle car)||!car||car.disabled)continue;
                car.SetHoldPosition(true,true);
                car.StowTurrets(true);
            }
            foreach(var row in mission.aircraft){
                if(row.faction!="Primeva"||row.type!="QuadVTOL1"||row.UniqueName!="GZ Training - VTOL"||
                   row.playerControlled||!(row.Unit is Aircraft plane)||!plane||plane.Player||plane.disabled||!plane.rb)continue;
                foreach(var pilot in plane.pilots)if(pilot)pilot.SwitchState(null);
                var body=plane.rb;
                var previous=body.constraints;
                body.linearVelocity=Vector3.zero;
                body.angularVelocity=Vector3.zero;
                body.constraints=RigidbodyConstraints.FreezeAll;
                // Let normal physics take the aircraft down when hit.
                plane.onDisableUnit+=unit=>{if(body)body.constraints=previous;};
            }
        }
    }
}
