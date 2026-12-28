using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        internal Chute chute;
        internal bool nearRamp;
        void ClearDoorView(){
            if(!nearRamp)return;
            nearRamp=false;rig.InWorld();
        }
        internal V velocity,wind;
        internal GlobalPosition hip;
        internal Q launchAttitude;
        internal float requested,reach,bloom,cord,above,impact;
        float evaluate,forecast,groundY,randomPhase,carrySwing,carryVelocity,opening;
        float tension,jerk,relief,pendulum;
        float bodyArc,legArc,bodyBank;
        V suspend;
        internal Q canopy=>Q.FromToRotation(V.up,suspend)*facing;
        internal void Jump(V at,Q turn,V start,V gust){
            spoken=0;
            state=State.Freefall;
            hip=at.ToGlobalPosition();velocity=start;wind=gust;launchAttitude=turn;
            randomPhase=.5f+.5f*Sin(seed*7.31f+id*.13f);
            requested=Lerp(101,156,randomPhase);
            bloom=cord=reach=0;opening=-1;evaluate=0;above=320;
            groundY=0;carryVelocity=carrySwing=tension=jerk=relief=pendulum=0;
            bodyArc=legArc=bodyBank=0;
            suspend=V.up;
            chute=new Chute(this);
        }
        static float Below(V at){
            float y=Datum.LocalSeaY;
            if(Physics.Raycast(at+2*V.up,V.down,out var hit,Max(5,at.y-y+4),PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))y=Max(y,hit.point.y);
            return y;
        }
        void AirPrediction(){
            V p=hip.ToLocalPosition();
            if(LevelInfo.i)wind=LevelInfo.i.GetWind(hip);
            groundY=Below(p)-Datum.LocalSeaY;
            float s=Max(0,-velocity.y);
            float predict=Clamp((Sqrt(s*s+19.62f*Max(0,hip.y-groundY))-s)*.102f,.12f,2.5f);
            V horiz=Flat(velocity);
            forecast=Max(groundY,Max(Below(p+horiz*predict*.55f),Below(p+horiz*predict))-Datum.LocalSeaY);
            evaluate=hip.y-groundY<10?.067f:.173f;
        }
        void Falling(float now,float dt){
            if(nearRamp&&time>=.85f)ClearDoorView();
            evaluate-=dt;
            if(evaluate<=0)AirPrediction();
            above=hip.y-groundY;
            float location=hip.y-forecast;
            float down=Max(0,-velocity.y);
            float needed=down*1.39f+down*down*.021f+43;
            if(opening<0&&time>.83f+.18f*randomPhase&&location<=Max(needed,requested)){
                opening=time;state=State.Canopy;
            }
            float u=opening>=0?time-opening:0;
            Once(5,u>.346f,Noise.Pin,.4f);
            Once(6,u>.457f,Noise.Pack,.403f);
            Once(7,u>.943f,Noise.Stitch,.336f);
            Once(8,u>1.081f,Noise.Blossom,.579f,132f);
            Once(9,u>1.244f,Noise.Load,.474f,72f);
            Once(10,u>1.94f,Noise.Tug,.306f);
            reach=E(0,.39f,u)*(1-E(.56f,1.08f,u));
            cord=E(.437f,1.048f,u);
            bloom=.126f*E(.731f,1.112f,u)+.874f*E(1.063f,2.12f,u);
            float load=E(1.2f,2.18f,u);
            V air=velocity-wind;
            V up=V.Lerp((-air+V.up*6).normalized,V.up,load*.68f).normalized;
            suspend=V.Slerp(suspend,up,1-Exp(-(cord<1?6.4f:3.2f)*dt));
            float area=bloom*bloom;
            float stepLeft=dt;
            while(stepLeft>.00001f){
                float h=Min(stepLeft,.014f);stepLeft-=h;
                V v=velocity-wind;
                float mag=v.magnitude;
                // Area grows quadratically with the radius. Keep line extension
                // and the first canopy loading transient distinct.
                float catchAir=E(.162f,.392f,bloom)*(1-E(.461f,.923f,bloom));
                float drag=Min(mag*mag*(.00315f+area*.267f),9.81f*(1.9f+1.25f*load+catchAir*2.14f));
                V relative=v*(drag/Max(.001f,mag));
                V acc=Physics.gravity-relative-V.up*(3.15f*Max(0,1-time/.72f));
                hip+=h*(velocity+.5f*h*acc);
                velocity+=h*acc;
                // Harness loads before the hips rotate. Keep the load tied to
                // the simulated drag so a low, slower opening gives less kick.
                float suspension=Clamp01((drag-1.35f)*.032f)*E(.092f,.249f,bloom);
                float old=tension;
                tension=Lerp(tension,suspension,1-Exp(-h*17));
                float impulse=Max(0,tension-old);
                jerk=jerk*Exp(-h*6.25f)+impulse*2.37f;
                relief=Max(relief,tension);
                float target=.046f*Sin(1.57f*time+seed);
                carryVelocity+=(14.2f*(target-carrySwing)-1.96f*carryVelocity)*h-1.46f*impulse;
                carrySwing+=carryVelocity*h;
                float set=E(0,.93f,time)*E(.118f,1.79f+.18f*randomPhase,time);
                float pull=E(.93f,1.29f,u)*.16f+.84f*E(1.244f,1.83f,u);
                float flying=set*(1-pull);
                bodyArc=Lerp(bodyArc,flying,1-Exp(-h*(u>1?13:9)));
                legArc=Lerp(legArc,bodyArc,1-Exp(-h*6.9f));
                bodyBank=Lerp(bodyBank,Sin(seed+time*1.73f)*4.1f-9.1f*reach,1-Exp(-h*5));
                pendulum=Lerp(pendulum,carrySwing,1-Exp(-h*5.3f));
            }
            float swing=carrySwing*E(1,1.65f,u);
            // Turn feet into the drift before touching down. Keep a stable
            // heading in light, changing winds instead of chasing every gust.
            if(above<28f&&bloom>.98f){
                V along=Flat(velocity);
                if(along.sqrMagnitude>.55f)
                    facing=Q.RotateTowards(facing,Q.LookRotation(along),dt*81f*E(28,20,above));
            }
            Q fall=Q.Slerp(launchAttitude,facing,E(0,1.08f,time));
            float roll=bodyBank*E(0,.93f,time)*(1-.55f*load);
            float settle=E(0,.35f,time);
            float arch=bodyArc;
            float nose=E(0,.944f,time)*15.5f*(1-load)+arch*(74f+3.2f*Sin(seed+time*2f));
            float land=E(3.83f,1.07f,above);
            Q tilt=Q.Slerp(fall*Q.Euler(nose+swing*Rad2Deg+5f*jerk,arch*Sin(seed+time*.81f)*5.7f,roll),facing,land);
            var p=new Posture{time=time+seed,secure=1,straps=1,
                pitch=Lerp(priorDeck.pitch,7-9*load-18f*arch-8.8f*jerk,settle),
                nod=Lerp(priorDeck.nod,-3+5*Sin(time*1.75f+seed)+load*7+19*reach-25*arch+19*jerk,settle),
                look=Lerp(priorDeck.look,9*Sin(time+seed)+18*reach,settle),
                lean=Lerp(priorDeck.lean,1.8f*Sin(seed+time*1.43f),settle),twist=Lerp(priorDeck.twist,8f*reach,settle)};
            float peel=E(0,.516f,time);
            // The hip has already left at speed. Let the loaded leg finish
            // extending behind it and fold up from the knee as the air catches
            // the boot. Keep the other knee leading until both legs trail.
            float finish=Clamp01(time/.235f);
            float extend=time*(1-finish)*(1-finish);
            float fold=E(.018f,.183f,time)*(1-E(.183f,.47f,time));
            float hang=E(1.089f,1.85f,u);
            float contact=1-E(.88f,4.7f,above);
            for(int k=-1;k<=1;k+=2){
                V leg=new V(k*(.166f+.019f*Sin(seed+time*2.48f)),-.538f+.055f*Sin(seed+time*2.61f+.57f*k)+.033f*k,-.139f+.088f*Sin(k+time*2.83f));
                V belly=new V(k*(.301f+.032f*Sin(time*2.36f+seed+k)),-.394f+.049f*Sin(time*2.55f+seed+k),-.421f+.044f*Sin(seed+time*1.78f+k*2.24f));
                leg=V.Lerp(leg,belly,legArc);
                float sweep=Clamp((legArc-arch)*1.3f,-.12f,.57f)*E(.87f,1.49f,u);
                leg=V.Lerp(leg,new V(k*(.114f-.021f*contact),-.62f-.058f*contact+Abs(pendulum)*.206f,.041f+pendulum*.79f+k*.078f+.041f*Sin(seed+time*2.63f+k)*(1-contact)),hang);
                leg.z-=sweep;
                leg.y+=sweep*.57f;
                Q foot=Q.Euler(Lerp(35+24*legArc,17,hang)*(1-contact),k*(6+23*legArc),k*6*arch);
                leg.y+=.089f*Sin(peel*PI)*(k==takeFoot?.08f:1);
                leg.z+=(k==takeFoot?-.112f:.073f)*Sin(peel*PI);
                leg=V.Lerp(leg,new V(k*.095f,-.685f,k*.078f),land);
                foot=Q.Slerp(foot,Q.Euler(0,k*7f,0),land);
                V boot=V.Lerp(k<0?priorDeck.footL:priorDeck.footR,leg,peel);
                Q rot=Q.Slerp(k<0?priorDeck.rotL:priorDeck.rotR,foot,peel);
                if(k==takeFoot&&time<.47f){
                    boot.z-=1.81f*extend+.047f*fold;
                    boot.y+=.082f*fold;
                    rot*=Q.Euler(11.2f*fold,0,0);
                }
                if(k<0){p.footL=boot;p.rotL=rot;}
                else{p.footR=boot;p.rotR=rot;}
            }
            // The force enters at the shoulder pair, with the lighter legs
            // continuing downrange for a beat before swinging through.
            V pos=hip.ToLocalPosition()+V.up*(.064f*jerk)+fall*V.forward*(.123f*jerk-.134f*arch);
            // Anchor the line fan in the load-bearing yoke. Match each glove to
            // a point on its own riser as the opening swing dies away.
            var canopy=Q.FromToRotation(V.up,suspend)*facing;
            Q delta=Q.Inverse(tilt)*canopy;
            V yoke=new V(0,.101f,-.003f)+Q.Euler(p.pitch,p.twist,p.lean)*new V(0,.389f,-.013f);
            for(int k=-1;k<=1;k+=2){
                float sides=E(k<0?.34f:.43f,k<0?1.29f:1.43f,time);
                float pull=k>0?reach:0;
                float strap=E(k<0?1.22f:1.28f,k<0?1.914f:1.984f,u);
                float travel=Max(sides,Max(pull,strap));
                float open=sides*(1-pull)*(1-strap);
                var finger=Q.Euler(-66,k*13,k*24);
                float fan=Sin(time*2.18f+seed+k);
                var arm=new V(k*(.571f+.036f*fan),.771f+.056f*Sin(time*1.83f+k),-.059f+.041f*fan);
                arm+=new V(.053f*reach,.016f,.212f*Sin(PI*travel));
                if(k>0){
                    float tug=E(.385f,.65f,u);
                    arm=V.Lerp(arm,new V(.179f+.136f*tug,.403f-.132f*tug,.195f+.11f*tug),pull)+V.forward*.071f*Sin(PI*pull);
                    finger=Q.Slerp(finger,Q.Euler(-10,-146,14),pull);
                }
                V grip=yoke+delta*new V(k*.218f,k>0?.262f:.248f,.088f);
                arm=V.Lerp(arm,grip,strap)+new V(0,-.155f,.093f)*Sin(PI*strap);
                finger=Q.Slerp(finger,delta*Q.Euler(-13,-k*16,k*6),strap);
                float morph=E(.31f,.82f,open);
                if(k>0){p.rightGoal=arm;p.rightFacing=finger;p.release=travel;p.openRight=morph;}
                else{p.leftGoal=arm;p.leftFacing=finger;p.brace=travel;p.openLeft=morph;}
            }
            float ground=above<4?Below(pos):float.NegativeInfinity;
            bool contactNow=pos.y-ground<=.788f;
            if(contactNow)pos.y=ground+.788f;
            rig.Place(pos,tilt);rig.AirPose(ref p);
            Flight.action.sound?.Gust(pos,air.magnitude,E(0,.42f,time),bloom);
            priorFall=p;
            if(u>.338f&&u<2.1f){
                float flap=E(.34f,.615f,u)*(1-E(.97f,2.03f,u));
                rig.kit.PackState(E(.448f,1.09f,u),flap);
            }
            if(chute!=null){
                V top=rig.kit.body.TransformPoint(new V(0,.346f,-.198f));
                V join=V.Lerp(top,pos+tilt*yoke,E(0,.413f,cord));
                chute.Lift(join,canopy,cord,bloom,seed);
            }
            SyncBody(pos); 
            if(contactNow){
                impact=Max(.1f,-velocity.y);
                Ground(new V(pos.x,ground,pos.z),velocity,impact);
            }
        }
    }
}
