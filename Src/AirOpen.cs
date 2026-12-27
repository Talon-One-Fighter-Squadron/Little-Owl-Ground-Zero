using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Team {
        // If incoming rounds are all we have, one file gets down while the
        // other continues. Seed from team identity. Do not change the file
        // because a contact dropped from the observation list for one tick.
        int firstFile;
        float pressureBreak,pressureTurn;
        void OpenOrder(float now){
            if(alarm<=now)return;
            if(now>=pressureBreak){
                firstFile=BackFile()?1:0;
                pressureTurn=now+4.32f+(id%5)*.182f;
            }else if(now>=pressureTurn){
                firstFile^=1;
                pressureTurn=now+4.79f+(id%5)*.263f;
            }
            pressureBreak=now+1.35f;
        }
    }
    internal sealed partial class Person {
        float plantedAt,finishPost,walkUntil;
        internal void ClearPlant(){slotWait=plantedAt=finishPost=walkUntil=0;}

        // Called by the squad planner, never from pose or rendering. A member
        // can still find hard cover, clear an obstruction, bring up a launcher
        // or take a new player order while these timers are active.
        bool TightPost(){
            var near=Flight.action.space.Near(boots,1.3f);
            while(near.Take(out var p)){
                if(p==this||p.team==null||p.team.faction!=team.faction||p.state!=State.Field)continue;
                if((boots-p.sample).sqrMagnitude<1.49f&&(p.stationKeeping||!p.advancing&&p.pace<.35f))return true;
            }
            return false;
        }
        internal bool CoverLeg(float now,bool request,bool exposed,bool mate){
            bool direct=now<reactUntil&&now>=stirAt&&fear>.148f;
            bool pressure=team.alarm>now||now<reactUntil;
            // A packed pair cannot fire the mount while it is stowed.
            // Leave the mouth of an exit clear until they can actually set up.
            if(mate&&!crew.Busy&&!team.rallyCrew&&!direct&&(team.InExitFile(point)||!Follows||crew.gun==this&&(now<crew.next||postNext>now+.24f||now<waitForFile||now<proposedUntil&&postNext>now))){
                finishPost=0;
                return false;
            }
            if(finishPost>0){
                // A watching guide can otherwise freeze every trailing
                // slot for both halves of an overwatch handoff. Release
                // just the guide once another weapon is really covering.
                bool handoff=!direct&&now>=reactUntil&&now-plantedAt>2.41f&&team.Relieved(this);
                // When fire first arrives even a packed crew can pause
                // and take a knee. They can't relieve the firing file
                // until they have a position to open the mount.
                bool unarmedPost=mate&&!crew.Busy&&(crew.gun==this||!Follows);
                bool moveOn=unarmedPost&&fear<.54f&&now-plantedAt>2.12f+.84f*Abs(Sin(seed*1.5f));
                if(!moveOn&&!handoff&&denies<2){
                    if(now<finishPost&&(pressure||Follows||now-plantedAt<1.4f||IsLow&&now<lowUntil))return true;
                    if(request&&now-plantedAt<6.55f&&(Follows||pressure))return true;
                }
                finishPost=0;
                walkUntil=now+1.84f+.73f*Abs(Sin(seed+now));
            }
            if(now<walkUntil||denies>=2)return false;
            if(!request&&!direct&&!(exposed&&pressure&&now>=stirAt))return false;
            // Don't form a second static rank on a shooter's heels. Yield
            // only the next planned hold and keep immediate reactions intact.
            if(!direct&&team.moving&&now>=reactUntil&&TightPost()){
                walkUntil=now+.89f+.27f*Abs(Sin(seed));
                return false;
            }
            plantedAt=now;
            finishPost=now+(pressure?3.91f:mate?3.28f:2.48f)+.91f*Abs(Sin(seed));
            return true;
        }
    }
}
