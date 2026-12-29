using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // Item identity outlives the weapon pose, vehicle, crew and visual detail level.
    // A partly spent magazine goes back in a free pocket. Only actual shots reduce
    // live ammunition. The assistant can pass an item, never conjure another one.
    internal sealed class Stores {
        internal readonly int capacity;
        internal readonly int[] remaining;
        internal int mounted=0,hand=-1,pocket=-1,replenish;
        internal int shots,issued,complete,tactical,empty,assisted,interrupted;
        internal float progress,span,heat,lastReport=-20;
        internal readonly Job job;
        internal bool changing,spent,partner,held;
        float duckAt=-10f;
        internal void Duck(float now){
            if(!changing||held||now-duckAt<.78f)return;
            // Retain the same magazine, hands and sound phase during the flinch.
            duckAt=now;interrupted++;
        }
        internal float lastHot;
        internal bool hot;
        internal int Filled=>mounted<0?0:remaining[mounted];
        internal int Total{get{int total=0;foreach(var n in remaining)total+=n;return total;}}
        internal bool Dry=>Filled==0&&Fullest()<0;
        internal bool Match=>Total+shots==issued+remaining.Length*capacity;
        internal Stores(Job job){
            this.job=job;
            int n;
            switch(job){
                case Job.Marksman:capacity=5;n=8;break;
                case Job.Grenadier:capacity=6;n=5;break;
                case Job.Gunner:capacity=75;n=4;break;
                case Job.Cannon:capacity=12;n=4;break;
                case Job.Automatic:capacity=40;n=6;break;
                default:capacity=26;n=6;break;
            }
            remaining=new int[n];
            for(int i=0;i<n;i++)remaining[i]=capacity;
        }
        int Fullest(){
            int best=-1;
            for(int i=0;i<remaining.Length;i++)
                if(i!=mounted&&remaining[i]>0&&(best<0||remaining[i]>remaining[best]))best=i;
            return best;
        }
        internal bool Start(bool withHelper){
            if(changing||mounted<0||Filled==capacity)return false;
            pocket=Fullest();
            if(pocket<0||remaining[pocket]<=Filled){pocket=-1;return false;}
            replenish=remaining[pocket]-Filled;
            spent=Filled==0;
            partner=withHelper&&(job==Job.Cannon||job==Job.Gunner);
            float length=job==Job.Cannon?5.47f:job==Job.Gunner?4.87f:job==Job.Marksman?3.04f:
                job==Job.Grenadier?3.68f:job==Job.Automatic?2.62f:2.18f;
            span=length*(partner?.756f:1)*(spent?1.057f:1);
            progress=0;held=false;changing=true;duckAt=-10f;
            return true;
        }
        internal void Hold(bool on){
            if(on&&!held&&changing)interrupted++;
            held=on;
        }
        internal void LoseHand(){
            if(!partner)return;
            partner=false;span/=.756f;
        }
        internal void Cool(float now){
            if(heat==0)return;
            heat=Max(0,heat-Max(0,now-lastHot)*(job==Job.Cannon?.168f:job==Job.Gunner?.114f:.218f));
            lastHot=now;
            if(hot&&heat<.44f)hot=false;
        }
        internal bool Use(float now){
            Cool(now);
            if(hot||changing||Filled==0)return false;
            remaining[mounted]--;shots++;lastReport=lastHot=now;
            heat=Min(1,heat+(job==Job.Gunner?.028f:job==Job.Cannon?.097f:job==Job.Marksman?.115f:.025f));
            hot=heat>=1;
            return true;
        }
        internal void Tick(Person soldier,float dt){
            if(!changing||held)return;
            bool drum=job==Job.Grenadier,crew=job==Job.Gunner||job==Job.Cannon;
            float delay=Time.time-duckAt;
            if(delay<.29f)dt*=1-Person.E(0,.071f,delay)+Person.E(.159f,.29f,delay);
            float before=progress;
            progress=Min(1,progress+dt/span);
            bool Cross(float u)=>before<u&&progress>=u;
            bool section=crew||drum;
            if(section)SectionSound.Reload(soldier,before,progress,replenish,partner,spent);
            if(Cross(.219f)){
                hand=mounted;mounted=-1;
                if(!section)soldier.Foley(Noise.Eject,.48f);
            }
            if(Cross(.43f)){hand=-1;if(!section)soldier.Foley(spent?Noise.Shell:Noise.Cloth,.32f);}
            if(pocket>=0&&Cross(partner?.437f:.528f)){
                hand=pocket;pocket=-1;
                if(!section)soldier.Foley(Noise.Sling,.373f);
            }
            if(Cross(.732f)){
                mounted=hand;hand=-1;
                if(!section)soldier.Foley(Noise.Seat,.49f);
            }
            if(!section&&spent&&Cross(.877f))soldier.Foley(Noise.Slide,.54f);
            if(Cross(1)){
                complete++;
                if(spent)empty++;else tactical++;
                if(partner)assisted++;
                // The column takes a few frames to settle back under the
                // shooter's eye after a feed change at high elevation.
                if(crew)soldier.gripFire=Max(soldier.gripFire,Time.time+.074f);
                changing=held=partner=false;progress=0;span=0;
            }
        }
    }

    internal sealed partial class Person {
        internal Stores stores;
        internal float ready,shouldering,response,tuck,glance;
        internal V gaze;
        internal float punch,settle;
        internal bool wantShoulder;
        internal V Nose=>rig.MuzzleGrip.TransformPoint(rig.kit.Barrel(stores.shots+1));
        internal V FiredNose=>rig.MuzzleGrip.TransformPoint(rig.kit.Barrel(stores.shots));
        internal V Vector=>rig.MuzzleGrip.forward;
        internal float LowStand=>WalkHeight(pace,Min(1,tuck));
        internal void Reload(bool withHelper=false){
            if(!stores.Start(withHelper))return;
            // Keep game events and both rendered hands on one clock.
            if(directControlled&&rig.kit.tern)stores.span=stores.spent?2.01f:1.73f;
            else if(directControlled&&role==Job.Marksman)stores.span=stores.spent?2.78f:2.55f;
            if(role!=Job.Gunner&&role!=Job.Cannon&&role!=Job.Grenadier)Foley(Noise.Handle,.348f);
        }
        // One origin for recoil, the visible pose and the muzzle query.
        internal void ActionPose(ref Posture p,float height,float dt){
            var kit=rig.kit;
            bool changing=stores.changing;
            float t=stores.progress;
            float work=changing?E(0,.151f,t)*(1-E(stores.spent?.895f:.861f,1,t)):0;
            // Losing a sight line for a single observation does not instantly
            // lower the stock. The actual fire gates still require a current sight.
            // Carry the stock through a short track or stride interruption.
            // The separate observe and wantShoulder gates still govern every shot.
            bool retain=ready>.36f&&Time.time<shoulderUntil&&pace<2.64f&&!changing&&
                V.Dot(direction,gaze)>.54f&&
                !Sheltered&&!RaisingOrder&&!stationKeeping&&!ride&&van==null&&collect==null&&
                team!=null&&team.order!=Instruction.Recall&&team.order!=Instruction.Ride;
            bool up=wantShoulder||changing||retain;
            float into=up?3.17f:2.13f;
            if(kit.heavy)into*=.812f;
            ready=MoveTowards(ready,up?1:0,dt*into);
            shouldering=Ease(ready);
            response=MoveTowards(response,wantShoulder||retain?1:0,dt*3.84f);
            if(ready>0||wantShoulder){
                V to=Q.Inverse(facing)*gaze;
                if(to.sqrMagnitude<=.01f)to=V.forward;
                float az=Clamp(Atan2(to.x,to.z)*Rad2Deg,-27,27);
                float el=Clamp(Atan2(-to.y,Max(.01f,Sqrt(to.x*to.x+to.z*to.z)))*Rad2Deg,-67,32);
                float load=kit.heavy?1:role==Job.Marksman?.73f:.32f;
                float attack=punch>0?E(0,.033f,Time.time-reportAt):1;
                float impulse=punch*attack;
                bool seatedStock=!changing&&response==1&&shouldering==1&&!stationKeeping&&
                    collect==null&&pull<=0&&!ride&&van==null;
                float live=Ease(response);
                p.pitch=Lerp(p.pitch,7.4f+4*load+el*.393f+1.4f*p.stride-impulse*3,shouldering);
                p.twist=Lerp(p.twist,(5f+Min(5f,Max(-el,0)*.092f))+az*.94f+1.4f*p.stride,shouldering);
                p.nod=Lerp(p.nod,4+el*.53f-p.pitch*.66f+9*work,shouldering);
                p.look=Lerp(p.look,az-p.twist-6*work,shouldering);
                p.lean+=.91f*shouldering-3.4f*work;
                // The shoulder solve determines the entire grip at full aim.
                V grip=default;
                if(!seatedStock){
                    var lift=Q.Euler(el*.61f,az*.72f,-2);
                    V seat=Q.Euler(0,p.twist,0)*new V(.137f,.438f+Sin(p.time*2.8f)*.0029f,-.003f);
                    grip=seat+lift*new V(0,-.09f,.202f-.044f*impulse);
                    grip+=new V(0,.012f*p.stride,.033f*Abs(el/62));
                }
                float bank=(kit.heavy?3.5f:kit.sight.x==0?8f:5f)+1.1f*p.stride;
                Q look=Q.Euler(el-impulse*(3.2f+2.3f*load),az+settle*attack*1.55f,bank);
                p.shoulder=shouldering;
                if(!changing&&live==1){
                    p.inHand=grip;p.aim=look;p.handheld=1;
                }else{
                    V cradle=new V(.096f,.321f+.009f*p.stride,.239f);
                    Q drop=Q.Euler(kit.heavy?8:18,-29,kit.heavy?-17:-31);
                    if(p.guard>0&&!changing){
                        float draw=p.lift*p.guard;
                        drop=Q.Slerp(drop,Q.Euler(7,-5,-4),draw);
                        cradle=V.Lerp(cradle,new V(.106f,.342f+.008f*p.stride,.214f),draw);
                    }
                    float swap=changing?Max(work,1-live):1-live;
                    p.inHand=V.Lerp(grip,cradle,swap)+new V(.019f,.011f,.029f)*Sin(PI*swap);
                    p.aim=Q.Slerp(look,drop,swap);
                    p.handheld=1-swap;
                }
                p.line=shouldering*p.handheld;
                bool right=kit.sight.x==0;
                // Lift into the pocket, then tip the head over. Do not swing the
                // neck with muzzle climb, or re-pose fixed mounts and launchers.
                p.seating=E(.31f,.93f,shouldering);
                p.kickBack=Min(.009f,.009f*impulse);
                p.restBore=impulse==0&&settle==0?look:Q.Euler(el,az,bank);
                p.eyeFrame=Q.Euler(el,az,right?-16f:-11f)*(right?Rider.AtStock:Rider.AtSight);
                // Move the cheek, eye and stock together. The helmet extends
                // forward of the neck, so raising the barrel needs a little
                // extra chin tuck to keep the butt at the collar.
                float sky=E(4,52,-el);
                p.cheek=new V(.019f,-.045f-.008f*sky,-.031f)*p.line;
                p.lean-=5.91f*p.line;
                if(changing){
                    p.inHand+=new V(.02f,-.017f,-.007f)*Sin(PI*E(.63f,.761f,t));
                    p.aim*=Q.Euler(-4.3f*Sin(PI*E(.61f,.78f,t)),7*Sin(PI*t),2.9f*Sin(t*PI*2));
                }
            }
            punch=MoveTowards(punch,0,dt*(role==Job.Marksman?4.7f:role==Job.Cannon&&Deployed?6.85f:10.8f));
            settle=MoveTowards(settle,0,dt*7);
            if(changing)p.exchange=stores;
        }
    }
}
