using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class FieldHUD {
        // Only the two short mono waveforms are shared. Playback follows the
        // local sight's lifetime and the game's existing interface volume.
        static AudioClip acquisitionTone,confirmedTone;
        AudioSource toneSource;
        internal int toneState; // 0 silent, 1 acquiring, 2 locked
        int pausedTone;

        static AudioClip SeekerTone(bool locked){
            if(locked&&confirmedTone)return confirmedTone;
            if(!locked&&acquisitionTone)return acquisitionTone;
            const int rate=24000;
            // Integral cycles across both loop seams. Acquisition has a soft
            // attack and release followed by a gap. Lock is a steady higher note.
            int samples=locked?rate/8:rate/4;
            int cycles=locked?108:132;
            var pcm=new float[samples];
            for(int i=0;i<samples;i++){
                float t=(float)i/rate;
                float phase=2*PI*cycles*i/samples;
                float pulse=locked?1:SmoothStep(0,1,t/.012f)*(1-SmoothStep(0,1,(t-.120f)/.036f));
                pcm[i]=pulse*(.4f*Sin(phase)+(locked?.018f:.056f)*Sin(2*phase));
            }
            var clip=AudioClip.Create(locked?"Seeker / lock":"Seeker / acquisition",samples,1,rate,false);
            clip.SetData(pcm,0);
            if(locked)confirmedTone=clip;else acquisitionTone=clip;
            return clip;
        }
        void StopActiveTone(){
            if(toneState!=0||pausedTone!=0)StopTone();
        }
        void UpdateTone(bool tracking,bool locked){
            if((!tracking&&!locked)||!root||!root.activeInHierarchy||!SoundManager.i){
                StopActiveTone();
                return;
            }
            if(Time.timeScale<=0||AudioListener.pause){
                if(toneState!=0){
                    toneSource.Pause();pausedTone=toneState;toneState=0;
                }
                return;
            }
            int wanted=locked?2:1;
            if(toneState==wanted)return;
            if(!toneSource){
                toneSource=root.AddComponent<AudioSource>();
                toneSource.playOnAwake=false;toneSource.loop=true;
                toneSource.spatialBlend=0;toneSource.dopplerLevel=0;
                toneSource.priority=100;toneSource.volume=.14f;
                toneSource.outputAudioMixerGroup=SoundManager.i.InterfaceMixer;
            }
            if(pausedTone==wanted)toneSource.UnPause();
            else{
                if(toneSource.clip)toneSource.Stop();
                toneSource.clip=SeekerTone(locked);
                toneSource.Play();
            }
            pausedTone=0;toneState=wanted;
        }
        void StopTone(){
            if(toneSource){toneSource.Stop();toneSource.clip=null;}
            pausedTone=toneState=0;
        }
        static void ReleaseTone(){
            if(acquisitionTone)Object.Destroy(acquisitionTone);
            if(confirmedTone)Object.Destroy(confirmedTone);
            acquisitionTone=confirmedTone=null;
        }
    }
}
