using UnityEngine;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Team {
        // Team decisions run at the existing plan cadence. Use sight, muzzle,
        // cover and reload checks the soldiers already made this cycle.
        bool watching,accepting;
        Person readyMember;
        bool multipleReady;
        internal bool Relieved(Person p)=>guide==p&&moving&&distanceLeft>9f&&!goal.directFire&&
            readyMember!=null&&(readyMember!=p||multipleReady);
        float beganWatch,finishWatch,clearWatch;
        internal int lostContact,splitPair,passedTime;
        GlobalPosition firstMark;
        internal int relieved,coveredPass,earlyRelease,withdrew;
        bool LiveCrew=>pair!=null&&pair.Live&&!pair.Missing;
        int File(Person p,int index)=>LiveCrew?(p.crew==pair?1:0):index&1;
        bool ReadyPost(Person p,float now){
            return p.pace<.51f&&p.Follows&&now-p.track.updated<.86f&&
                   p.denies==0&&!p.stores.changing&&p.stores.Filled>0&&p.fear<.61f&&
                   (p.ready>.47f||p.Deployed||p.shelter==Person.Shelter.Look);
        }
        // The moving pair can use a low wall on its actual line of travel.
        // A straggler must close up first. No additional contact searches.
        internal bool StepIntoCover(Person p,float now){
            // A separated survivor still takes cover after a hit. Do not
            // require a second fire team to be standing and ready first.
            bool pinned=alarm>now&&p.fear>.074f;
            if(!moving||rallyCrew||p.regaining||!p.ClearOfLanding||
                now-p.lastPost<(pinned?1.98f:4.8f)||p.crew!=null&&LiveCrew||p.stores.changing)return false;
            if(!watching)return pinned;
            if(pinned&&p.fear>.53f)return true;
            for(int i=0;i<members.Length;i++)if(members[i]==p)return File(p,i)!=watchFile;
            return false;
        }
        void Watch(float now,bool contact){
            readyMember=null;multipleReady=false;
            if(!moving||!contact||rallyCrew){
                watching=accepting=false;return;
            }
            int present=0,active=0,set=0,covered=0,canAim=0;
            for(int j=0;j<members.Length;j++){
                var p=members[j];
                if(!Valid(p)||!p.ClearOfLanding||p.collect!=null||p.van!=null)continue;
                int bit=1<<File(p,j);
                present|=bit;
                if(p.vaulting||p.Shifting(now)||p.fear>.78f)continue;
                active|=bit;
                // A brief crouch or magazine change cannot provide cover, but
                // the partner is still present. Do not erase its pending turn.
                if(p.stores.changing||p.Hidden)continue;
                if(!p.Follows||!p.track.source.Valid(faction)||now-p.track.updated>.96f)continue;
                canAim|=bit;
                if(!ReadyPost(p,now))continue;
                if(readyMember!=null)multipleReady=true;
                readyMember=p;
                set|=bit;
                if(p.shelter==Person.Shelter.Look||p.Deployed)covered|=bit;
            }
            // A partner flanking around a corner, climbing, or crossing a gap
            // is still part of the pair. Keep the other file watching while
            // someone actually has sight. This never grants firing permission.
            if(canAim!=0)clearWatch=now+.67f;
            if(present!=3||(!watching&&(active!=3||canAim==0))||
                canAim==0&&now>=clearWatch){
                if(watching){
                    earlyRelease++;
                    if(present!=3)splitPair++;else lostContact++;
                }
                watching=accepting=false;
                return;
            }
            if(!watching){
                int prefer=covered!=0?covered:set!=0?set:canAim;
                watchFile=prefer==3?((advances+id)&1):prefer==1?0:1;
                watching=true;accepting=false;beganWatch=now;firstMark=center;
                changeFile=now+2.69f+.28f*((id+advances)%4);
                return;
            }
            int peer=1<<(watchFile^1);
            bool weak=(canAim&(1<<watchFile))==0;
            bool better=(covered&peer)!=0;
            float age=now-beganWatch;
            if(age<1.25f&&!weak)return;
            if((set&peer)!=0&&(weak||better||accepting||now>=changeFile)){
                relieved++;moves++;
                if(better)coveredPass++;
                for(int i=0;i<members.Length;i++){
                    var p=members[i];
                    if(!Valid(p)||File(p,i)!=watchFile||!p.Sheltered||p.fear>.43f||
                       p.stores.changing||p.shelter==Person.Shelter.Hide)continue;
                    p.LeaveShelter(now);withdrew++;
                }
                watchFile^=1;
                accepting=false;beganWatch=now;firstMark=center;
                changeFile=now+2.69f+.28f*((id+advances+relieved)%4);
                return;
            }
            if(accepting&&(canAim&peer)==0)accepting=false;
            if(!accepting&&(canAim&peer)!=0&&(weak||now>=changeFile||
                    Flat(center-firstMark).sqrMagnitude>6.9f*6.9f)){
                // Let the approaching pair settle before releasing the old post.
                accepting=true;finishWatch=now+2.16f;
            }
            if(accepting&&now>=finishWatch||age>6.78f){
                // No clean angle. Don't get stuck waiting on a blocked gun.
                watching=accepting=false;earlyRelease++;passedTime++;
            }
        }
    }
}
