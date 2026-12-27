using NuclearOption.SavedMission;
using UnityEngine;

namespace AH16N.Airborne {
    // No friendly strip exists in some custom missions. The empty, reusable
    // rack can otherwise send the transport straight back into cargo selection.
    // Share the native one-second decision callback until a runway opens.
    internal sealed class StripWait:MonoBehaviour {
        Aircraft air;
        Pilot pilot;
        SavedAircraft saved;
        float search;
        internal void Begin(Aircraft a,Pilot p,SavedAircraft mission){
            air=a;pilot=p;saved=mission;search=Time.time+12;
            Tick(p);
        }
        internal bool Tick(Pilot p){
            if(!air||air.Player!=null||air.disabled||air.SavedUnit!=saved||!air.IsServer||
               !pilot||pilot.dead||pilot!=p||pilot.currentState!=pilot.AITransportState||
               GameManager.gameState!=GameState.SinglePlayer){
                Destroy(this);return false;
            }
            if(Time.time>=search){
                search=Time.time+12;
                if(SortiePilot.PreferredField(air,air.GlobalPosition(),out _,out _)){
                    Destroy(this);
                    pilot.SwitchState(pilot.AILandingState);
                    return true;
                }
            }
            var mode=pilot.AITransportState;
            var course=air.transform.forward*2700+air.transform.right*1900;
            course.y=0;
            SortiePilot.aim(mode)=air.GlobalPosition()+course;
            SortiePilot.flyAlt(mode)=320;
            var control=air.GetInputs();
            control.throttle=Mathf.Clamp01(.55f+(117-air.speed)*.046f);
            control.customAxis1=1;
            mode.stateDisplayName="Waiting for runway";
            return true;
        }
    }
}
