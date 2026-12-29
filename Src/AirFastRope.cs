using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // One file at the aft threshold. The cabin owns the folding fairlead and
    // line. Each person keeps the same body, role, equipment and team below it.
    internal sealed partial class Deck {
        internal bool roping;
        internal TailLine lowering;
        internal bool HoverDrop=>!walkOut&&(cabin==Cabin.Ibis||cabin==Cabin.Tarantula)&&
            plane.radarAlt<31f;
        internal void ReleaseLine(){
            lowering?.Dispose();lowering=null;
        }
        void Lines(float dt){
            bool active=roping&&(queued+inTransit>climbing)&&!returning;
            if(!active&&lowering==null){roping=false;return;}
            if(!active&&lowering!=null&&lowering.Free){lowering.haul=true;}
            if(active&&lowering!=null&&lowering.haul&&lowering.Free)ReleaseLine();
            if(lowering==null){
                if(!active||stopped||!ReadRamp()||TailLine.Suitability(this)!=null)return;
                lowering=new TailLine(this);
            }
            KeepOpen();
            if(!lowering.Tick(this,dt)){
                ReleaseLine();
                if(!active)roping=false;
            }
        }
    }

    internal sealed class TailLine {
        readonly Transform post;
        readonly Transform eye;
        internal FastLine cord;
        float hinge,elapsed;
        internal bool haul;
        internal bool released;
        internal readonly Person[] riders=new Person[4];
        internal bool Free {
            get{
                for(int i=0;i<riders.Length;i++)if(riders[i]!=null&&riders[i].state==State.FastRope)return false;
                return true;
            }
        }
        internal bool Available {
            get{
                bool room=false;
                foreach(var p in riders){
                    if(p==null||p.state!=State.FastRope){room=true;continue;}
                    if(p.ropeDepth<3.68f)return false;
                }
                return room;
            }
        }
        internal void Add(Person who){
            for(int i=0;i<riders.Length;i++){
                if(riders[i]!=null&&riders[i].state==State.FastRope)continue;
                riders[i]=who;return;
            }
        }
        internal static readonly V hitch=new V(0,1.914f,-.862f);
        // Before the first opening there is no measured ramp position.
        // Preview the extended lip only for the prompt and initial order.
        // Payment, stepping onto the line and touchdown use the live rig.
        internal static string Preview(Deck d)=>SuitabilityAt(d,d.endZ<d.cabin.sill?d.edge:
            new V(0,d.cabin.deck-1f,d.cabin.sill-d.cabin.run*.94f));
        internal static string Suitability(Deck d)=>SuitabilityAt(d,d.edge);
        static string SuitabilityAt(Deck d,V edge){
            var air=d.plane;
            if(!air||!air.rb||air.disabled||air.IsLanded())return "Hover clear of ground";
            var w=air.transform.TransformPoint(edge+hitch);
            V speed=air.rb.GetPointVelocity(w);
            if(speed.sqrMagnitude>11.56f||Abs(speed.y)>1.75f||air.rb.angularVelocity.sqrMagnitude>.135f)return "Hold hover";
            if(air.transform.up.y<.975f)return "Level aircraft";
            if(!Transport.Support(w,FastLine.MaxLength+.5f,out var floor,out var normal)||
               w.y-floor.y>FastLine.Limit)return "Lower to fast rope";
            if(w.y-floor.y<3.86f)return "Above ramp clearance";
            if(normal.y<.86f||floor.y<=WaterManager.GetPositionOnWater(floor).y+.11f||
               Physics.CheckCapsule(w+V.down*.38f,floor+V.up*.43f,.338f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))
                return "Check landing zone";
            return null;
        }
        internal TailLine(Deck d){
            post=AirObjects.Attach(d.cabin==Cabin.Ibis?"IbisDavit":"QuadDavit",d.plane.transform,d.edge);
            eye=new GameObject("Fast rope roller").transform;
            eye.SetParent(post,false);eye.localPosition=hitch;
            eye.gameObject.layer=post.gameObject.layer;
        }
        internal float Hinge=>hinge;
        internal void DisplayOnly(Deck d,float angle){
            if(!post)return;
            post.localPosition=d.edge;
            post.localRotation=Q.Euler(-110f*(1-Person.E(0,1,angle)),0,0);
        }
        internal string Status(Deck d){
            string reason=Suitability(d);
            if(reason!=null)return reason;
            if(haul||released||cord==null||!cord.Terrain||cord.Paid<cord.Height-.11f)return "Lowering line";
            return null;
        }
        internal bool Tick(Deck d,float dt){
            if(!post||!d.plane||!d.plane.rb)return false;
            if(!haul)hinge=Min(1f,hinge+dt/.83f);
            else if(cord==null||cord.Paid<.052f){
                cord?.Dispose();cord=null;hinge-=dt/.73f;
                if(hinge<=0)return false;
            }
            post.localPosition=d.edge;
            post.localRotation=Q.Euler(-110f*(1-Person.E(0,1,hinge)),0,0);
            if(cord==null&&hinge>=1&&!haul){
                if(!Transport.Support(eye.position,FastLine.MaxLength+1,out var ground,out _))return true;
                cord=new FastLine(eye,eye.position.y-ground.y,1,AirObjects.finish);
            }
            if(cord!=null){
                elapsed+=dt;
                var air=d.plane;
                var velocity=air.rb.GetPointVelocity(eye.position);
                cord.Advance(dt,elapsed,haul,-air.transform.forward,V.ClampMagnitude(air.GetWindVelocity()*.21f-velocity,4.2f));
            }
            return true;
        }
        internal void Dispose(){
            released=true;cord?.Dispose();cord=null;
            if(post){post.gameObject.SetActive(false);Object.Destroy(post.gameObject);}
        }
    }

    internal sealed partial class Person {
        TailLine rappel;
        internal float ropeDepth;
        float ropeSpeed,ropeArc,ropeDistance;
        V ropeFrom;
        Q ropeYaw;
        void TakeLine(Deck d,V hip,Q yaw){
            rappel=d.lowering;
            ropeDepth=rappel.cord.Top.y-hip.y;
            ropeDistance=ropeDepth;ropeSpeed=0;
            ropeFrom=Q.Inverse(facing)*(hip-rappel.cord.Top);ropeYaw=Q.Inverse(facing)*yaw;
            ropeArc=.526f+.038f*Sin(seed);
            rappel.Add(this);
            pace=0;state=State.FastRope;
            Foley(Noise.Tug,.316f);
        }
        void RopeHands(ref Posture p,FastLine rope,float wiggle){
            var root=rig.Root;
            float y=root.position.y;
            p.leftGoal=root.InverseTransformPoint(rope.Level(Min(rope.Top.y-.058f,y+.721f+wiggle)));
            p.rightGoal=root.InverseTransformPoint(rope.Level(Min(rope.Top.y-.195f,y+.518f-wiggle)));
            p.leftFacing=Q.Euler(-6,23,-12);
            p.rightFacing=Q.Euler(-4,-21,14);
        }
        void LeadIn(ref Posture p,float gap,ref float h,ref V weight){
            var line=on.lowering?.cord;
            if(line==null)return;
            float reach=E(1.14f,0,gap);
            p.onCord=E(2.038f,.83f,gap);
            p.pitch+=reach*14.6f;
            p.nod+=reach*6;
            float sink=.049f*reach;
            h-=sink;
            p.footL.y+=sink;
            p.footR.y+=sink;
            p.straps=0;
            // Release the rifle and reach in order. The rope is still ahead
            // of the lip until the rear leg pushes the hips into space.
            p.brace=E(.97f,.054f,gap);
            p.release=E(.674f,.012f,gap)*.856f;
            p.leftGoal=V.Lerp(new V(-.11f,.33f,.243f),new V(-.024f,.555f,.697f),reach);
            p.rightGoal=V.Lerp(new V(.14f,.31f,.254f),new V(.071f,.417f,.63f),reach);
            p.leftFacing=Q.Euler(-11,17,-12);p.rightFacing=Q.Euler(-11,-21,12);
            if(gap>.67f)return;
            float shift=E(.47f,0,gap);
            V lean=new V(0,0,shift*.153f);
            weight+=lean;
            p.pitch+=6.3f*shift;
            p.footL-=lean;
            p.footR-=lean;
            var plane=on.plane.transform;
            // The upper glove takes the tension with the trailing foot still on the deck.
            Q yaw=plane.rotation*facing;
            V hip=plane.TransformPoint(center+V.up*h+facing*weight);
            line.Load(.73f,yaw*V.back*(E(.67f,.13f,gap)*.235f));
            V hand=Q.Inverse(yaw)*(line.Level(hip.y+.531f)-hip);
            p.leftGoal=V.Lerp(p.leftGoal,V.ClampMagnitude(hand+V.down*.355f,.841f)+V.up*.355f,E(.221f,0,gap));
            p.rightGoal=V.Lerp(p.rightGoal,new V(.047f,.436f,.743f),shift);
            p.release=Lerp(p.release,1,shift);
        }
        void DownLine(float now,float dt){
            var rope=rappel?.cord;
            if(rope==null||rappel.released||!rope.Terrain||rope.Height>FastLine.MaxLength+1.48f){
                rappel=null;DropOut(direction*.32f+V.down*Max(1,ropeSpeed));return;
            }
            float u=Clamp01(time/ropeArc);
            float transfer=1-(1-u)*(1-u)*(1+.69f*u);
            float height=Min(rope.Height,rope.Paid);
            float left=height-ropeDepth-.796f;
            float top=5.75f+.217f*Sin(seed);
            float speed=Min(top,Sqrt(Max(0,left)*9.74f)+.395f);
            ropeSpeed=MoveTowards(ropeSpeed,speed*E(.32f,.96f,u),dt*(speed<ropeSpeed?6.62f:9.52f));
            if(u>=.28f)ropeDepth+=ropeSpeed*dt;
            ropeDepth=Min(ropeDepth,Max(.727f,height-.796f));
            float damp=E(2.25f,.18f,left);
            float swing=E(.03f,1.67f,ropeDepth-ropeDistance)*(1-damp);
            float drift=.092f*Sin(2.4f*time+seed)*swing;
            // Weight away from the ramp until both pack and tube have passed below its lip.
            float nearDeck=1-E(ropeDistance+2.45f,ropeDistance+5.15f,ropeDepth);
            if(nearRamp&&ropeDepth>ropeDistance+2.45f)ClearDoorView();
            V force=facing*new V(drift,0,Lerp(-.19f-.07f*swing,.319f,nearDeck));
            rope.Load(Max(.21f,ropeDepth-.29f),force*E(0,.38f,u));
            float y=rope.Top.y-ropeDepth;
            V line=rope.Level(y);
            V hip=line-direction*Lerp(.298f+.054f*swing,.254f,nearDeck);
            V start=rope.Top+facing*ropeFrom;
            hip=V.LerpUnclamped(start,hip,transfer);
            hip.y=Lerp(start.y,y,transfer)+.044f*Sin(u*PI);
            bool onGround=Transport.Support(hip+V.up*.32f,1.83f,out var soil,out var normal);
            if(onGround&&damp>0)hip.y+=damp*Clamp(soil.y-rope.Floor.y,-.49f,.49f);
            Q yaw=facing*Q.Slerp(ropeYaw,Q.Euler(0,Sin(3*time+seed)*8*swing,0),transfer);
            rig.Place(hip,yaw);
            var p=priorDeck;
            p.time=now+seed;p.waist=p.advance=p.motion=p.straps=0;
            p.secure=1;
            p.pitch=Lerp(priorDeck.pitch,Lerp(-10.2f-2.5f*swing, -3.54f,nearDeck)+12*damp,transfer);
            p.nod=Lerp(priorDeck.nod,12+8*damp+Sin(now*2+seed)*2,transfer);
            p.lean=Lerp(priorDeck.lean,drift*29,transfer);p.twist=Sin(PI*u)*3;
            p.look=Lerp(priorDeck.look,5*Sin(2*time+seed),transfer);
            float hand=E(0,.076f,u);
            float slider=Sin(8.3f*time+seed)*.025f*swing;
            RopeHands(ref p,rope,slider);
            p.leftGoal=V.Lerp(priorDeck.leftGoal,p.leftGoal,hand);
            p.rightGoal=V.Lerp(priorDeck.rightGoal,p.rightGoal,E(.029f,.369f,u));
            p.brace=Lerp(priorDeck.brace,1,hand);
            p.release=Lerp(priorDeck.release,1,E(.057f,.476f,u));
            V grip=rig.Root.InverseTransformPoint(rope.Level(hip.y-.565f));
            float ready=E(1.15f,.05f,left);
            for(int side=-1;side<=1;side+=2){
                float tuck=E(side<0?.021f:.179f,side<0?.861f:.99f,u);
                V sole=side<0?p.footL:p.footR;
                V pinch=new V(Clamp(grip.x,-.111f,.111f)+side*.085f,-.543f-side*.062f,
                              Clamp(grip.z,.15f,.343f)+side*.043f);
                pinch=V.Lerp(pinch,new V(side*.135f,-.694f,.034f-side*.099f),ready);
                // The trailing boot stays on the sill until it takes the weight off the ramp.
                if(side>0)sole.z-=Min(.202f,transfer*.49f);
                V foot=V.Lerp(sole,pinch,tuck)+V.up*(.134f*Sin(tuck*PI));
                var r=Q.Slerp(side<0?p.rotL:p.rotR,Q.Euler(8*(1-ready),side*7,side*4*(1-ready)),tuck);
                if(side<0){p.footL=foot;p.rotL=r;}else{p.footR=foot;p.rotR=r;}
            }
            rig.AirPose(ref p);SyncBody(hip);
            if(u<1||left>.036f)return;
            if(!onGround||normal.y<.67f||hip.y-soil.y>1.08f||soil.y<=WaterManager.GetPositionOnWater(soil).y+.04f){
                rappel=null;DropOut(direction*.7f+V.down*Max(1.7f,ropeSpeed));return;
            }
            priorDeck=p;time=0;state=State.LineClear;ropeSand=soil.ToGlobalPosition();rappel=null;
            Foley(Noise.Touch,.414f,36,true);
        }
        GlobalPosition ropeSand;
        void OffLine(float now){
            float u=Clamp01(time/.467f);
            var p=priorDeck;
            V floor=ropeSand.ToLocalPosition();
            float knee=Sin(E(0,1,u)*PI);
            float ease=E(.13f,1,u);
            V step=new V(fileLane*.317f,0,.068f);
            V hip=floor+V.up*(.796f-knee*.119f)+facing*(step*ease);
            p.pitch+=12*knee;p.nod-=4*knee;
            p.brace=1-E(.07f,.54f,u);
            p.release=1-E(.32f,.738f,u);
            p.secure=1-E(.51f,1,u);
            p.trail=ease;p.time=now+seed;
            p.onCord=1-E(.423f,.9f,u);
            p.look+=fileLane*19f*ease;
            p.lean-=fileLane*knee*5.1f;
            p.leftGoal-=step*ease;
            p.rightGoal-=step*ease;
            p.leftGoal+=V.up*knee*.108f;p.rightGoal+=V.up*knee*.11f;
            float early=E(.087f,.7f,u),late=E(.438f,1,u);
            V plantL=step*(fileLane<0?early:late);
            V plantR=step*(fileLane>0?early:late);
            p.footL+=plantL-step*ease+V.up*(knee*.112f+.084f*Sin(PI*(fileLane<0?early:late)));
            p.footR+=plantR-step*ease+V.up*(knee*.112f+.084f*Sin(PI*(fileLane>0?early:late)));
            rig.Place(hip,facing);rig.AirPose(ref p);SyncBody(hip);
            if(u<1)return;
            takeFoot=-1;pace=1.31f;
            Ground(floor+facing*step,direction,0);
        }
    }
}
