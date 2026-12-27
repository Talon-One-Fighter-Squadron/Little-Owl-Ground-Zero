using UnityEngine;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    // Eligibility comes from the simulation. Volume, distance and whether
    // a voice could actually play never feed back into an order or a shot.
    internal enum Report:byte { Move,Air,Fire,Hit,Lost,Clear,Count }
    internal sealed partial class AirSound {
        readonly float[] again=new float[(int)Report.Count];
        // One shouted sentence and one much shorter involuntary reaction.
        // No actor queue: a call that has gone stale is worse than silence.
        float wordsAfter,breathAfter;
        int warnings,gasps;
        internal int lines,cutShort;
        internal Noise lastLine;
        internal float lastSaid;
        // Each candidate already represents one game unit across all teams.
        // Advance its "last seen" time on local sight updates even when the
        // sound budget is full. A long hover must never restart a warning.
        internal int sightings,duplicates,held,spokenAir,spokenFire;
        Person speaker;
        Candidate pendingUnit;
        Report pending;
        bool details;
        float readyAt,rank,realAfter,realBreath;
        int stepsSaid,skyRoll,clearRoll;
        const float localRange=73f;
        internal void Contact(Person observer,Candidate threat,float now,bool air){
            if(observer==null||observer.state!=State.Field||!observer.rig.Exists||!CanHearField(observer,localRange))return;
            if((ear-observer.rig.SightRoot.position).sqrMagnitude>localRange*localRange)return;
            sightings++;
            ref float seen=ref(air?ref threat.heardAir:ref threat.heardPressure);
            float last=seen;seen=now;
            if(last>=0&&now-last<(air?16f:12f)){
                duplicates++;
                if(threat!=pendingUnit)return;
            }
            string key=air&&threat.unit&&threat.unit.definition?threat.unit.definition.jsonKey:null;
            Offer(observer,air?Report.Air:Report.Fire,now,
                key=="UtilityHelo1"||key=="AttackHelo1"||key==LittleOwl.Key,threat);
        }
        internal void Offer(Person actor,Report kind,float now,bool detail=false,Candidate unit=null){
            if(actor==null||!actor.rig.Exists||now<again[(int)kind]||now<wordsAfter||
               Time.unscaledTime<realAfter||!CanHearField(actor,localRange))return;
            float d2=(ear-actor.rig.SightRoot.position).sqrMagnitude;
            float radius=kind==Report.Hit?43:localRange;
            if(d2>radius*radius)return;
            // One brief reaction window for all teams. A more urgent warning
            // or a closer witness may take the floor, without delaying it.
            float value=(kind==Report.Hit?6:kind==Report.Fire?5:kind==Report.Air?4:
                         kind==Report.Clear?3:1)-d2/(radius*radius);
            if(speaker!=null&&rank>=value){held++;return;}
            if(speaker==null)readyAt=now+(kind==Report.Hit?.061f:kind==Report.Fire?.126f:.186f)+
                .105f*Abs(Sin(actor.id*2.78f+now));
            else if(kind==Report.Hit)readyAt=Min(readyAt,now+.067f);
            rank=value;pendingUnit=unit;speaker=actor;pending=kind;details=detail;
        }
        void SpeakIfReady(float now){
            if(speaker==null||now<readyAt)return;
            var actor=speaker;var target=pendingUnit;
            speaker=null;pendingUnit=null;
            if(now-readyAt>.33f||actor.team==null)return;
            if(target!=null&&(!target.Valid(actor.team.faction)||pending==Report.Air&&!target.flying))return;
            if(pending==Report.Move&&(actor.team.order!=Instruction.Advance||actor.team.alarm>now))return;
            Say(actor,pending,now,details);
        }
        void LockPriority(float until,float seconds){
            // The Owl's existing Stinger warning takes precedence.
            speaker=null;pendingUnit=null;
            wordsAfter=Max(wordsAfter,until+.57f);
            realAfter=Max(realAfter,Time.unscaledTime+seconds+.57f);
            for(int i=0;i<MaxShots;i++){
                var item=shots[i];
                if(item.busy&&item.sound>Noise.CallB){
                    item.volume=0;item.until=Min(item.until,Time.time+.113f);
                }
            }
        }
        internal void Say(Person actor,Report kind,float now,bool detail=false){
            if(kind==Report.Lost&&actor!=null&&actor.rig.Root){
                if(speaker==actor){speaker=null;pendingUnit=null;}
                // A speaking character who dies should not finish his sentence.
                for(int i=0;i<MaxShots;i++){
                    var v=shots[i];
                    if(!v.busy||v.follow!=actor.rig.Root||v.sound<Noise.CallA)continue;
                    v.volume=0;v.until=Min(v.until,now+.122f);cutShort++;
                }
            }
            bool death=kind==Report.Lost;
            if(now<again[(int)kind]||now<(death?breathAfter:wordsAfter)||Time.unscaledTime<(death?realBreath:realAfter)||actor==null||
                actor.team==null||!actor.rig.Root||actor.on||actor.state==State.Gone)return;
            if(!death&&(actor.state!=State.Field||!actor.body||actor.body.disabled||actor.health<=0))return;
            var at=actor.rig.Root;
            if(!Hear()||(ear-at.position).sqrMagnitude>(death?33*33:73*73))return;
            int order=kind==Report.Air?skyRoll:kind==Report.Clear?clearRoll:stepsSaid;
            bool alt=(order&1)!=0;
            Noise word;float gain=.604f,reach=73,cool;
            switch(kind){
                case Report.Move:
                    word=detail?(alt?Noise.ForwardAlt:Noise.Forward):Noise.Go;
                    gain=.51f;cool=detail?17.4f:22.6f;break;
                case Report.Fire:
                    word=(warnings&1)==0?Noise.Shelter:Noise.Down;
                    gain=.722f;cool=9.45f;break;
                case Report.Air:
                    word=detail?(alt?Noise.RotorAlt:Noise.Rotor):(alt?Noise.SkyAlt:Noise.Sky);
                    cool=16.43f;break;
                case Report.Hit:
                    word=Noise.Wound;reach=43;gain=.632f;cool=27.5f;break;
                case Report.Lost:
                    int index=(gasps*3+1)%5;
                    word=(Noise)((int)Noise.Breath0+index);
                    reach=33;gain=(index==4?.341f:.455f)*(now<wordsAfter?.47f:1);cool=3.82f;break;
                case Report.Clear:
                    word=alt?Noise.TakenAlt:Noise.Taken;gain=.494f;cool=12;break;
                default:return;
            }
            int n=started;
            Cue(word,at,at.position,gain,reach,actor.id);
            if(n==started)return;
            again[(int)kind]=now+cool;
            lines++;lastLine=word;lastSaid=now;
            if(kind==Report.Fire){warnings++;spokenFire++;}
            if(kind==Report.Move)stepsSaid++;
            if(kind==Report.Clear)clearRoll++;
            if(kind==Report.Air){skyRoll++;spokenAir++;}
            if(death){gasps++;breathAfter=now+cool;realBreath=Time.unscaledTime+cool;return;}
            float gap=Max(3.27f,clips[(int)word].length+1.39f)+.37f*Abs(Sin(actor.id+now));
            wordsAfter=now+gap;
            realAfter=Time.unscaledTime+gap;
        }
    }
    internal sealed partial class Team {
        float alarmSpeech;
        bool sawHostileFlag,askedMove;
        void MoveCall(Person s,float now){
            if(!askedMove||distanceLeft<7.2f||alarm>now)return;
            askedMove=false;
            Flight.action?.sound?.Offer(s,Report.Move,now,goal.field||goal.target);
        }
    }
}
