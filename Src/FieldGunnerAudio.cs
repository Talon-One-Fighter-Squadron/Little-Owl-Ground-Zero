using System.Collections.Generic;
using UnityEngine;

namespace AH16N.Airborne {
    internal static partial class FieldGunner {
        // The window uses a free camera. Its listener moves with the eye, but
        // the crew and this aircraft's machinery share a moving reference frame.
        static class CabinAudio {
            const float WindowBlend=.20f;
            struct Saved {
                internal AudioSource source;
                internal float doppler,blend;
            }
            static readonly List<Saved> loops=new List<Saved>(6);

            internal static void Enter(Aircraft aircraft){
                Collect(aircraft.engines);
                Collect(aircraft.engineStates);
            }
            static void Collect(List<IEngine> engines){
                if(engines==null)return;
                foreach(var engine in engines){
                    if(!(engine is RotorShaft||engine is DuctedFan||engine is TurbineEngine))continue;
                    var part=engine as Component;
                    if(!part||!part.TryGetComponent<AudioSource>(out var sound)||!sound.loop)continue;
                    // Ibis propulsion loops have a constant pan level. The window
                    // lies inside their full-volume radius. Keep some direction,
                    // leaving native RPM, clips, mixer and playback phase intact.
                    float doppler=sound.dopplerLevel,blend=sound.spatialBlend;
                    if(doppler==0&&blend<=WindowBlend)continue;
                    loops.Add(new Saved{source=sound,doppler=doppler,blend=blend});
                    if(doppler!=0)sound.dopplerLevel=0;
                    if(blend>WindowBlend)sound.spatialBlend=WindowBlend;
                }
            }
            internal static void Exit(){
                // A destroyed airframe or a native camera change can precede release.
                foreach(var saved in loops){
                    var sound=saved.source;
                    if(!sound)continue;
                    if(saved.doppler!=0&&sound.dopplerLevel==0)sound.dopplerLevel=saved.doppler;
                    if(saved.blend>WindowBlend&&Mathf.Approximately(sound.spatialBlend,WindowBlend))
                        sound.spatialBlend=saved.blend;
                }
                loops.Clear();
            }
        }
    }
}
