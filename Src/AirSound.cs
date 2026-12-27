using System;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal enum Noise:byte {
        Buckle0,Buckle1,Deck0,Deck1,Deck2,Dirt0,Dirt1,Dirt2,Cloth,Pack,Tug,Sling,Pin,Load,Stitch,Blossom,
        Release,Grass,Touch,Scrape,Handle,Rumble,Door,Wind,Rustle,
        Eject,Seat,Lock,Slide,Drum,Ratchet,Belt,Belt2,Foot,Tripod,Fold,Cover,Link,Brass,Shell,
        Heron,Clove,KiteBolt,KestrelBolt,Condor,Condor2,Small0,Small1,Small2,Small3,Burst0,Burst1,Burst2,Burst3,Distant,CallA,CallB,
        Go,Forward,Sky,Rotor,Shelter,Down,Wound,Breath0,Breath1,Breath2,Breath3,Breath4,Taken,SkyAlt,RotorAlt,ForwardAlt,TakenAlt,End
    }

    // Airborne owns a small effects bus inside the existing Owl clip cache.
    // The listener is the game camera in world space. Zoom cannot increase range.
    internal sealed partial class AirSound {
        sealed class Voice {
            internal AudioSource source;
            internal AudioLowPassFilter filter;
            internal Transform follow;
            internal GlobalPosition point;
            internal Noise sound;
            internal float since,until,volume,priority;
            internal bool busy;
        }
        const int MaxShots=14;
        readonly Voice[] shots=new Voice[MaxShots];
        readonly Voice[] loops=new Voice[4];
        readonly AudioClip[] clips=new AudioClip[(int)Noise.End];
        readonly float[] nextFar=new float[(int)Noise.End];
        readonly Transform pool;
        V ear,bestWind,bestSilk,bestCabin;
        float wind,cloth,cabin,open,weather,nextRefresh;
        bool inside;
        int lastFrame=-1,scans,lastLoad=0;
        static readonly string[] labels=Enum.GetNames(typeof(Noise));
        internal int started,distant,grouped,occluded,maskCount,tailSwaps;
        internal AirSound(Transform parent){
            pool=new GameObject("Airborne / effects").transform;
            pool.SetParent(parent,false);
            for(int i=0;i<4;i++)loops[i]=Make(true);
            for(int i=0;i<MaxShots;i++)shots[i]=Make(false);
            for(int i=(int)Noise.Rumble;i<=(int)Noise.Rustle;i++)Read((Noise)i);
        }
        AudioClip Read(Noise cue){
            int k=(int)cue;
            if(cue==Noise.CallA||cue==Noise.CallB)return Transport.FieldCall(cue==Noise.CallA);
            if(!clips[k])clips[k]=OwlAudio.Get("Wing"+labels[k]);
            return clips[k];
        }
        Voice Make(bool sustain){
            var g=new GameObject(sustain?"Environment":"Foley");
            g.transform.SetParent(pool,false);
            var a=g.AddComponent<AudioSource>();
            a.playOnAwake=false;a.loop=sustain;a.volume=0;
            a.outputAudioMixerGroup=SoundManager.i.EffectsMixer;
            a.priority=sustain?175:145;
            a.spatialBlend=1;a.dopplerLevel=0;a.spread=sustain?68:13;
            a.rolloffMode=AudioRolloffMode.Linear;a.maxDistance=5600;a.minDistance=1;
            var f=g.AddComponent<AudioLowPassFilter>();f.enabled=false;f.lowpassResonanceQ=1;
            return new Voice{source=a,filter=f};
        }
        // Keep the engine listener and the game's own volume sliders in control.
        // Keep the exact emitter for nearby foley. A distant listener should
        // never force a renderer to wake for an inaudible footstep.
        internal bool CanHearField(Person person,float range){
            if(!Hear())return false;
            float margin=range+4;
            return person.state!=State.Field||(ear-person.point).sqrMagnitude<=margin*margin;
        }
        bool Hear(){
            if(Time.frameCount==lastFrame)return true;
            var m=CameraStateManager.i;
            if(!m||!m.mainCamera)return false;
            ear=m.mainCamera.transform.position;
            inside=m.currentState==m.cockpitState;
            lastFrame=Time.frameCount;scans=0;
            return true;
        }
        static float Attenuate(float dist,float reach){
            float near=reach>500?13:reach>80?5f:2.6f;
            return (1-Person.E(reach*.71f,reach,dist))*(near/Max(dist,near));
        }
        static void Filter(Voice v,float cutoff){
            bool enabled=cutoff<21000;
            if(enabled)v.filter.cutoffFrequency=cutoff;
            if(v.filter.enabled!=enabled)v.filter.enabled=enabled;
        }
        static bool IsReport(Noise n){
            return n==Noise.Heron||n==Noise.Clove||n>=Noise.Condor&&n<=Noise.Distant;
        }
        // The quiet part of a long report can outlast several more shots.
        // Protect the initial attack, never steal a call and prefer the fading
        // part of the least audible effect under pressure. No extra sources.
        Voice Allocate(float now,float priority,bool closeShot){
            Voice old=null,tail=null;
            float low=priority*.74f,quiet=priority*1.24f;
            for(int i=0;i<shots.Length;i++){
                var v=shots[i];
                if(!v.busy||v.until<=now)return v;
                if(v.sound>=Noise.CallA)continue;
                float left=v.until-now;
                if(v.priority<low&&left<.121f){old=v;low=v.priority;}
                if(!closeShot)continue;
                float age=now-v.since;
                bool report=IsReport(v.sound);
                if(age<(report?.315f:.146f))continue;
                if(!report&&age<.235f&&v.sound!=Noise.Brass&&v.sound!=Noise.KiteBolt&&v.sound!=Noise.KestrelBolt)continue;
                float score=v.priority*(report?.079f:.39f)*Clamp01(left*5.2f)/Max(1f,age*3f);
                if(score<quiet){tail=v;quiet=score;}
            }
            if(tail!=null){tailSwaps++;return tail;}
            return old;
        }
        internal void Cue(Noise n,Transform anchor,V at,float gain,float range,int variation,bool stay=false){
            if(gain<=0||!Hear()||Time.timeScale<=0||AudioListener.pause)return;
            V offset=at-ear;
            float d2=offset.sqrMagnitude;
            if(d2>range*range){distant++;return;}
            int key=(int)n;
            float now=Time.time;
            bool far=d2>(range>500?22500:range>80?900:121);
            if(far&&now<nextFar[key]){grouped++;return;}
            float dist=Sqrt(d2);
            float volume=gain*Attenuate(dist,range);
            if(volume<.0015f){distant++;return;}
            float priority=volume*(range>80?1.52f:1f);
            bool closeShot=IsReport(n)&&d2<900f;
            var slot=Allocate(now,priority,closeShot);
            if(slot==null){grouped++;if(closeShot)maskCount++;return;}
            var clip=Read(n);
            if(!clip)return;
            if(far)nextFar[key]=now+(range>500?.078f:.18f);
            var a=slot.source;
            bool cover=false;
            if(dist>3.9f&&scans<3){
                scans++;
                cover=Physics.Raycast(ear,offset,dist-.25f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
            }
            if(cover)occluded++;
            float cut=cover?1500f:inside?2950f:dist>70?Lerp(12800,2900,InverseLerp(70,680,dist)):22000;
            Filter(slot,cut);
            slot.volume=gain*(cover?.36f:inside?.68f:1f);
            slot.follow=stay?null:anchor;
            slot.point=at.ToGlobalPosition();slot.priority=priority;slot.sound=n;
            a.transform.position=at;
            a.clip=clip;
            a.pitch=n>=Noise.CallA?1:1+.046f*Sin((49*variation+key)*2.628f);
            a.volume=slot.volume*Attenuate(dist,range);
            // A nearby attack gets first claim on an audible slot. The quieter
            // decay returns to ambient priority after its initial transient.
            // Give the attack of a nearby report precedence over its fading tail.
            // Retain the channel budget and the normal game mixer / falloff.
            a.priority=closeShot?(d2<144f?55:88):n>=Noise.CallA?105:range>500?115:152;
            a.maxDistance=range*10;
            slot.since=now;slot.until=now+clip.length/a.pitch;
            slot.busy=true;started++;a.Play();
            if(n==Noise.CallA||n==Noise.CallB)LockPriority(slot.until,clip.length);
        }
        internal void DeckMix(Deck d,float nearDoor){
            if(!Hear())return;
            V h=d.plane.transform.TransformPoint(new V(0,d.cabin.deck+.84f,d.cabin.sill*.42f));
            float k=Attenuate((ear-h).magnitude,20);
            if(k<=cabin)return;
            cabin=k;open=nearDoor;bestCabin=h;
            weather=Clamp01(.23f+d.plane.speed/56);
        }
        internal void Gust(V at,float speed,float strained,float sail){
            if(!Hear())return;
            float dist=(ear-at).magnitude;
            if(dist>48)return;
            float w=Attenuate(dist,32f)*Clamp01(speed/33)*strained;
            if(w>wind){wind=w;bestWind=at;}
            float s=sail*Attenuate(dist,43f);
            if(s>cloth){cloth=s;bestSilk=at;}
        }
        void Bed(int index,Noise n,float level,V pos,float pitch,float dt){
            Voice v=loops[index];
            AudioSource src=v.source;
            if(level<.0008f&&!src.isPlaying)return;
            if(level>.0008f)src.transform.position=pos;
            src.volume=Lerp(src.volume,level*(inside?.55f:1f),1-Exp(-dt*8));
            v.volume=src.volume;
            if(level<.0008f&&src.volume<.0009f){src.Stop();src.volume=0;return;}
            Filter(v,inside?3200f:22000);
            src.pitch=Lerp(src.pitch,pitch,1-Exp(-dt*4));
            if(!src.isPlaying){src.clip=Read(n);if(src.clip)src.Play();}
        }
        internal void Tick(float dt){
            if(!Hear())return;
            // Decode each clip once; stagger first-use work under the ramp cycle.
            if(lastLoad<clips.Length&&Time.unscaledTime>=nextRefresh){
                Read((Noise)lastLoad++);nextRefresh=Time.unscaledTime+.013f;
            }
            Bed(0,Noise.Rumble,cabin*(.143f-.052f*open),bestCabin,1,dt);
            Bed(1,Noise.Door,cabin*weather*open*.19f,bestCabin,.92f+weather*.08f,dt);
            Bed(2,Noise.Wind,wind*.264f,bestWind,.91f+wind*.107f,dt);
            Bed(3,Noise.Rustle,cloth*.142f,bestSilk,.98f,dt);
            wind=cabin=cloth=0;
            float now=Time.time;
            SpeakIfReady(now);
            for(int i=0;i<MaxShots;i++){
                var v=shots[i];if(!v.busy)continue;
                var a=v.source;
                if(v.until<=now){v.follow=null;v.busy=false;continue;}
                if(v.since+.205f<=now&&v.since+.205f>now-dt&&IsReport(v.sound))a.priority=123;
                else if(v.since+.085f<=now&&v.since+.085f>now-dt&&IsReport(v.sound)&&a.priority==55)a.priority=88;
                if(v.follow)v.point=v.follow.position.ToGlobalPosition();
                V p=v.point.ToLocalPosition();
                a.transform.position=p;
                float target=v.volume*Attenuate((p-ear).magnitude,a.maxDistance*.1f);
                a.volume=Lerp(a.volume,target,1-Exp(-dt*26f));
            }
        }
    }
    internal sealed partial class Person {
        internal void Foley(Noise n,float gain=.39f,float range=24f,bool stationary=false){
            if(!Flight.action)return;
            var bus=Flight.action.sound;
            if(bus==null||!bus.CanHearField(this,range))return;
            var r=rig.SightRoot;
            if(r)bus.Cue(n,r,r.position,gain,range,id*718+steps,stationary);
        }
        uint spoken;
        void Once(int index,bool at,Noise n,float level=.38f,float range=25f){
            uint flag=1u<<index;
            if(!at||(spoken&flag)!=0)return;
            spoken|=flag;
            Foley(n,level,range);
        }
    }
}
