using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // Only the contact sounds are individual events. Each one is a short
    // premix, so pausing the exchange also pauses all the following contacts.
    internal static class SectionSound {
        internal static void Reload(Person actor,float from,float to,int count,bool helped,bool spent){
            if(to<=from)return;
            void Hit(float t,Noise cue,float gain){
                if(from>=t||to<t)return;
                if(ReferenceEquals(actor,FieldControl.local)&&FieldView.Active&&Flight.action)
                    Flight.action.sound?.Cue(cue,null,actor.point,gain,24,
                        actor.id*718+actor.steps+RoundToInt(t*1000),true,true);
                else actor.Foley(cue,gain);
            }
            if(actor.role==Job.Grenadier){
                Hit(.105f,Noise.CylinderOpen,.31f);
                Hit(.192f,Noise.CylinderOut,.30f);
                if(to>=.255f&&from<.741f){
                    int k=Clamp(count,1,6);
                    for(int i=0;i<k;i++)
                        Hit(.255f+.486f*(i+.78f)/k,(Noise)((int)Noise.RoundIn0+i%3),.33f);
                }
                Hit(.845f,Noise.CylinderClose,.432f);
            }else if(actor.role==Job.Gunner){
                Hit(.084f,Noise.TrayLift,.356f);
                Hit(.219f,Noise.BoxOff,.338f);
                Hit(helped?.437f:.528f,Noise.Sling,.21f);
                Hit(.658f,Noise.FeedLay,.285f);
                Hit(.732f,Noise.BoxOn,.367f);
                Hit(.815f,Noise.TrayClose,.428f);
                if(spent)Hit(.877f,Noise.Charge,.386f);
            }else if(actor.role==Job.Cannon){
                Hit(.094f,Noise.Catch,.363f);
                Hit(.206f,Noise.DrumOff,.398f);
                Hit(.425f,Noise.DrumOn,.448f);
                Hit(.574f,Noise.DrumOff,.371f);
                Hit(.802f,Noise.DrumOn,.429f);
                Hit(.886f,Noise.Clamp,.417f);
            }
        }
    }
    internal sealed partial class FieldArms {
        float audioPhase;
        // A network guest receives the camera's accepted reload clock. It
        // never runs Stores.Tick. Use the same smoothed time as the left arm,
        // without adding events to the wire or repeating late contacts.
        void MirrorSectionAudio(in FieldControl.Reading reading){
            if(!reading.loading){audioPhase=0;return;}
            if(kit.job!=Job.Gunner&&kit.job!=Job.Cannon&&kit.job!=Job.Grenadier)return;
            if(loadTime<audioPhase-.3f)audioPhase=0;
            if(loadTime<=audioPhase)return;
            SectionSound.Reload(who,Max(audioPhase,loadTime-.132f),loadTime,loadCount,reading.set,reading.spent);
            audioPhase=loadTime;
        }
    }
}
