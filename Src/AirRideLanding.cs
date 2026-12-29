using NuclearOption.Networking;
using UnityEngine;

namespace AH16N.Airborne {
    internal sealed partial class Truck {
        RideLanding landing;
        internal void WatchLanding(){
            var chute=mount.GetComponentInChildren<CargoDeploymentSystem>();
            if(!chute||chute.transform==root||!chute.transform.IsChildOf(root))return;
            landing=chute.gameObject.AddComponent<RideLanding>();
            landing.wagon=this;
        }
        internal bool LandingCurrent(RideLanding item)=>ReferenceEquals(landing,item)&&boarded>0&&
            !Trip&&!offload&&mount&&mount.NetworkHQ==side;
    }

    // The stock parachute clears its temporary hold immediately before
    // destroying its GameObject. Remember an explicit stop on this drop only.
    // Do not hold the vehicle simply because it landed with passengers.
    internal sealed class RideLanding:MonoBehaviour {
        internal Truck wagon;
        UnitCommand.Command command;
        GlobalPosition destination;
        Player owner;
        float until;
        int heldFrame;
        bool playerHold;

        internal void Forget()=>until=0;
        internal void Request(){
            var v=wagon.mount;
            if(!wagon.LandingCurrent(this)||!v.UnitCommand||!v.GetHoldPosition())return;
            command=v.UnitCommand.GetCommandCached();
            owner=v.Networkowner;
            destination=v.GetDestination();
            heldFrame=Time.frameCount;
            until=Time.time+(Truck.Still(v)&&Truck.OnRoadSurface(v)?9f:120f);
        }
        // Only a passenger chute owns this observer. A native hold toggle
        // does not change UnitCommand.time. Allow the single frame in which
        // LandSequence releases the parking brake and destroys the chute.
        void Update(){
            var v=wagon.mount;
            if(!v||v.disabled||!AirNetwork.Authority||!v.IsServer||wagon.boarded==0){
                Forget();enabled=false;return;
            }
            bool held=v.GetHoldOrderedByPlayer();
            if(held&&!playerHold)Request();
            playerHold=held;
            if(until==0)return;
            if(Time.time>until||Time.frameCount-heldFrame>1){Forget();return;}
            if(v.GetHoldPosition())heldFrame=Time.frameCount;
        }
        void OnDestroy(){
            if(until==0||Time.time>until||Time.frameCount-heldFrame>1||!AirNetwork.Authority||
               !Flight.action||!wagon.LandingCurrent(this)||!Flight.action.trucks.Contains(wagon))return;
            var v=wagon.mount;
            if(!v.IsServer||v.disabled||!v.rb||!v.UnitCommand||v.IsSlung()||v.GetHoldPosition()||
               v.Networkowner!=owner||!v.gameObject.activeInHierarchy||!Truck.Still(v)||!Truck.OnRoadSurface(v))return;
            var latest=v.UnitCommand.GetCommandCached();
            if(latest.time!=command.time||latest.player!=command.player||
               latest.isUnitGroupCommand!=command.isUnitGroupCommand||
               (latest.position-command.position).sqrMagnitude>.01f||
               (v.GetDestination()-destination).sqrMagnitude>.01f)return;
            v.SetHoldPosition(true,true);
        }
    }
}
