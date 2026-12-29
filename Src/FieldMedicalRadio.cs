using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldMedical {
        static AudioClip tone;
        static AudioSource handset;
        static float silence;
        static AudioClip BuildTone(){
            // A short two-tone attention call and the squelch closing.
            // Original mono sound, generated once when a local pilot needs it.
            const int rate=22050;
            var pcm=new float[rate*37/100];
            uint noise=17;
            for(int i=0;i<pcm.Length;i++){
                float time=(float)i/rate;
                noise=unchecked(noise*1664525u+1013904223u);
                float hiss=((noise>>8)*(2f/16777216f)-1);
                float u=time<.168f?time:time-.168f;
                float hz=time<.168f?685:927;
                float gain=InverseLerp(.024f,.03f,u)*(1-InverseLerp(.123f,.146f,u));
                float wave=2*PI*hz*u;
                pcm[i]=gain*(.35f*Sin(wave)+.053f*Sin(2*wave))+
                    .104f*hiss*Exp(-111*Abs(time-.327f))+.035f*hiss*Exp(-123*Abs(time-.018f));
            }
            var clip=AudioClip.Create("CASEVAC / radio",pcm.Length,1,rate,false);
            clip.SetData(pcm,0);
            return clip;
        }
        static void RadioTone(){
            if(silence>Time.unscaledTime||!Flight.action||!SoundManager.i||AudioListener.pause||
               !GameManager.GetLocalAircraft(out var a)||!a||a.disabled||FieldControl.Active||
               (Cabin.Find(a)!=Cabin.Ibis&&Cabin.Find(a)!=Cabin.Tarantula&&!a.GetComponent<Transport>()&&
                !a.GetComponent<RescueWinch>()))return;
            silence=Time.unscaledTime+16;
            if(!tone)tone=BuildTone();
            if(!handset){
                var g=new GameObject("CASEVAC / headset");
                g.transform.SetParent(Flight.action.transform,false);
                handset=g.AddComponent<AudioSource>();handset.playOnAwake=false;
                handset.spatialBlend=0;handset.dopplerLevel=0;handset.priority=88;
                handset.volume=.34f;handset.clip=tone;
                handset.outputAudioMixerGroup=SoundManager.i.InterfaceMixer;
            }
            if(!handset.isPlaying)handset.Play();
        }
        static void ClearTone(){
            if(handset){handset.Stop();Object.Destroy(handset.gameObject);}
            if(tone)Object.Destroy(tone);
            handset=null;tone=null;silence=0;
        }
    }
}
