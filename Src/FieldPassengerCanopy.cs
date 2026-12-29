using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N.Airborne {
    internal sealed partial class Chute {
        // The mirrored passenger and the host can have different yoke
        // transforms. Use the same pivot as the locally rendered silk.
        internal Transform RiserAnchor=>root;
    }

    internal static partial class FieldPassenger {
        static FieldArms chuteArms;
        static float gloveTime,gloveRelease;
        static void PresentChute(float dt,V eye,Q look){
            if(viewer==null||!viewer.rig.Exists){StowChute();return;}
            if(InJump(viewer)){
                if(chuteArms==null)chuteArms=FieldArms.JumpRig(viewer);
                gloveTime+=dt;gloveRelease=0;
            }else{
                if(chuteArms==null)return;
                gloveRelease+=dt;
            }
            chuteArms.Risers(gloveTime,gloveRelease,dt,eye,jumpTurn,look);
        }
        static void StowChute(){
            chuteArms?.Dispose();chuteArms=null;gloveTime=gloveRelease=0;
        }
    }

    internal sealed partial class FieldArms {
        // Retain this soldier's own first-person kit from the jump through
        // recovery. It cannot act on input while the passenger owns the view.
        internal static FieldArms JumpRig(Person p){
            var rig=new FieldArms(p,false,true);
            AirObjects.Set(rig.props[0],false);
            return rig;
        }
        void DrawFromSling(){
            if(active==HandItem.Weapon)return;
            Select(HandItem.Weapon);
            root.localScale=V.one;
            // The normal swap is a quick item change. A landing has its
            // own continuous path for the stock, grips and working parts.
            swap=swapRate=0;
        }
        internal void WalkFromLanding(){
            // The passenger has just restored the real body's renderer flags.
            // Adopt those flags before concealing it for normal foot control.
            for(int i=0;i<body.Length;i++)if(body[i])previous[i]=body[i].shadowCastingMode;
            Conceal();
            DrawFromSling();
            // A delayed snapshot can skip the ground roll. Start at low
            // ready in that case, never replay the release on foot.
            slingTime=Max(1.12f,slingTime);
            fingers.Flex(0,kit.tern?1:0);triggerHand.Flex(0);
            if(shoulderWeb){
                AirObjects.Set(shoulderWeb,false);
                Object.Destroy(shoulderWeb.gameObject);
                shoulderWeb=null;
            }
        }
        const float Shouldered=2.29f;
        float slingTime=-1;
        void Shoulder(V eye,Q look){
            // Clear the sling before rotating the muzzle towards the view.
            // Both ends ease to rest and the two movements overlap at the
            // bottom of the frame, with no change of pose at control grant.
            float tuck=1-Smooth(.54f,1.18f,slingTime);
            float low=1-Smooth(.97f,Shouldered,slingTime);
            float angle=.5f*FieldView.fieldOfView.Value+7;
            V slide=new V(.017f+.02f*tuck,-.029f-.099f*tuck,.021f-.051f*tuck)*low;
            Q tilt=Q.Euler(Lerp(10.5f,angle,tuck)*low,(-17+8*tuck)*low,(-10+6*tuck)*low);
            root.SetPositionAndRotation(eye+look*slide,look*tilt);
        }
        internal void FinishShouldering(V eye,Q look,float dt,FootIntent input,bool firing){
            if(slingTime<0||slingTime>=Shouldered)return;
            // A deliberate action takes precedence over the last few degrees.
            if(firing||input.item!=HandItem.Weapon||input.Has(FieldBits.Aim|FieldBits.Fire|FieldBits.Reload)){
                slingTime=-1;
                return;
            }
            slingTime+=dt;
            Shoulder(eye,look);
        }
        void LandingRifle(V eye,Q look,float dt,float age){
            DrawFromSling();
            slingTime=age;
            var state=new FieldControl.Reading();
            state.Sample(who,null);
            var idle=new FootIntent{item=HandItem.Weapon,yaw=look.eulerAngles.y};
            // Obtain the normal weapon-specific hand sockets before moving
            // the assembly, without synthesising any control input.
            Update(eye,look,in state,idle,dt,0,0,0,0,V.zero,false);
            Shoulder(eye,look);
        }

        // The lower webbing in Silk.shader runs straight from the shoulder
        // to the ring. Align the long axis through the curled fingers with it.
        static readonly V webLeft=new V(-.141f,.511f,.165f),webRight=new V(.141f,.511f,.165f);
        static readonly Q wrapLeft=Q.FromToRotation(V.up,webLeft)*Q.AngleAxis(18,V.up);
        static readonly Q wrapRight=Q.FromToRotation(V.up,webRight)*Q.AngleAxis(-18,V.up);
        V yoke;
        Q riserTurn=Q.identity;
        float webScale,fill;
        Transform shoulderWeb;
        struct Catch {
            internal V palm,elbow;
            internal Q turn;
            internal float open;
        }
        Catch portCatch,starboardCatch;
        // The passenger's normal harness is shadow-only. Carry both silk
        // ends into the shoulder loops of the same harness in the near view.
        // Everything here lives under the arms and leaves with them.
        void FitShoulders(){
            shoulderWeb=Child("Riser fittings");
            const float below=.163f;
            var harness=AirObjects.Attach("Harness",shoulderWeb);
            // Tilt the chest back under the seated eye. Match the top fold
            // of the authored shoulder ribbon, keeping the neck opening free.
            var lean=Q.Euler(53,0,0);
            V shoulder=new V(0,-.016f,.001f)-new V(0,webRight.y,webRight.z)*below;
            harness.SetLocalPositionAndRotation(shoulder-lean*new V(0,.402f,.020f),lean);
            for(int side=-1;side<=1;side+=2){
                V line=side<0?webLeft:webRight;
                V socket=new V(side*.143f,-.016f,.001f);
                // The buckle lies 23% down the strap. Centre it over the
                // seam, burying the upper end inside the existing riser.
                var tape=AirObjects.Attach("Strap",shoulderWeb);
                Gear.Link(tape,socket+line*(below*.23f/.77f),socket-line*below,V.back);
                tape.localScale=new V(1.18f,1.32f,tape.localScale.z);
            }
            NearOnly(shoulderWeb);
        }
        void ReleaseRisers(float age,float dt,V eye,Q neutral,Q look){
            bool drawing=age>=.49f;
            if(drawing)LandingRifle(eye,look,dt,age);
            else root.SetPositionAndRotation(eye,neutral);
            if(age>=1.16f){
                AirObjects.Set(shoulderWeb,false);
                fingers.Flex(0,kit.tern?1:0);triggerHand.Flex(0);
                return;
            }
            var silk=who.chute?.RiserAnchor;
            if(shoulderWeb&&silk&&age<.44f)
                shoulderWeb.SetPositionAndRotation(silk.position,silk.rotation);
            else AirObjects.Set(shoulderWeb,false);
            // The eye travels from behind the tape to in front of it on
            // compression. Preserve the last grip in shoulder axes instead
            // of letting a frozen hip-space grip pass behind the near plane.
            var toRig=Q.Inverse(root.rotation);
            V origin=toRig*(eye-root.position);
            Q facing=toRig*Q.Slerp(neutral,look,Smooth(.26f,.88f,age));
            for(int side=-1;side<=1;side+=2){
                bool port=side<0;
                var hold=port?portCatch:starboardCatch;
                float release=Smooth(port?.072f:.023f,port?.536f:.459f,age);
                float close=Smooth(port?.628f:.507f,port?1.135f:.992f,age);
                float arc=4*release*(1-release);
                V reach=port?new V(-.174f,-.115f,.367f):new V(.166f,-.158f,.314f);
                V at=V.Lerp(hold.palm,reach,release)+new V(side*.044f,.016f,.069f)*arc;
                Q turn=Q.Slerp(hold.turn,Q.Euler(14,-side*23,side*32),release);
                V elbow=V.Lerp(hold.elbow,new V(side*.346f,-.25f,-.012f),release);
                float loosen=Smooth(port?.035f:.011f,port?.228f:.176f,age);
                float open=Lerp(hold.open,port?.63f:.55f,loosen)*(1-close);
                PoseRiserHand(side,origin+facing*at,facing*turn,origin+facing*elbow,open,close);
            }
        }
        void PoseRiserHand(int side,V at,Q turn,V elbow,float open,float close){
            bool port=side<0;
            var glove=port?left:right;
            var sleevePart=port?armL:armR;
            if(close>0){
                at=V.Lerp(at,glove.localPosition,close);
                turn=Q.Slerp(turn,glove.localRotation,close);
            }
            V cuff=at+turn*new V(side*.032f,-.010f,-.061f),fore=cuff-elbow;
            glove.SetLocalPositionAndRotation(at,turn);
            // Carry glove roll into the cuff even when the forearm is
            // vertical. World up would flip at the top of the reach.
            Q aim=fore.sqrMagnitude>.0001f?Q.FromToRotation(turn*V.forward,fore)*turn:turn;
            if(close>0)aim=Q.Slerp(aim,sleevePart.localRotation,close);
            sleevePart.SetLocalPositionAndRotation(cuff,aim);
            sleevePart.localScale=V.Lerp(new V(1,1,Max(.222f,fore.magnitude)),sleevePart.localScale,close);
            (port?fingers:triggerHand).Flex(Round(open*24)/24,port&&kit.tern?Round(close*24)/24:0);
        }
        internal void Risers(float time,float landed,float dt,V eye,Q neutral,Q look){
            if(landed>0){ReleaseRisers(landed,dt,eye,neutral,look);return;}
            var rider=who.rig;
            var hip=rider.Root;
            float scale=Max(.01f,hip.lossyScale.x);
            root.SetPositionAndRotation(hip.position,hip.rotation);
            root.localScale=V.one*scale;
            // Neutral shoulder axes, before the player looks around. The
            // falling body rotates almost 90 degrees under the level camera.
            // Keep the wrists out in the wind as the torso pitches through it.
            V origin=hip.InverseTransformPoint(eye);
            Q frame=Q.Inverse(hip.rotation)*neutral;
            float half=Tan(.5f*Deg2Rad*FieldView.fieldOfView.Value);
            var lens=FieldView.Lens;
            float width=Clamp(half*(lens?lens.aspect:1.78f)*.735f,.50f,1.05f);
            var silk=who.chute?.RiserAnchor;
            if(silk){
                yoke=hip.InverseTransformPoint(silk.position);
                riserTurn=Q.Inverse(hip.rotation)*silk.rotation;
                webScale=silk.lossyScale.x/scale;
                fill=who.bloom;
            }
            if(silk&&fill>.17f){
                if(!shoulderWeb)FitShoulders();
                shoulderWeb.SetPositionAndRotation(silk.position,silk.rotation);
                shoulderWeb.localScale=V.one*webScale;
                AirObjects.Set(shoulderWeb,true);
            }else AirObjects.Set(shoulderWeb,false);
            Q inverse=Q.Inverse(frame);
            for(int side=-1;side<=1;side+=2){
                bool port=side<0;
                int hand=port?6:12;
                var palm=new V(side*.032f,-.010f,-.061f);
                // The right hand comes in to pull the pin. The left catches
                // its riser first, the right just above it once the silk fills.
                float catchUp=Smooth(port?.177f:.219f,port?.912f:.961f,fill);
                float spread=Smooth(0,port?.29f:.34f,time);
                float tuck=port?0:who.reach*(1-catchUp);
                float wind=Sin(time*5.4f+side*.89f)+.34f*Sin(time*13.2f+side);
                float reach=.297f+.053f*spread+.009f*wind;
                V wide=new V(side*width*reach,reach*Min(.83f,half)*Lerp(-.77f,-.339f,spread)+.011f*wind,reach);
                V pin=new V(.106f,-.192f,.176f);
                Q free=frame*Q.Slerp(Q.Euler(-12+3*wind,side*(9+wind*4),side*(68+wind*6)),
                    Q.Euler(31,-43,4),tuck);
                Q grip=riserTurn*(port?wrapLeft:wrapRight);
                Q turn=Q.Slerp(free,grip,catchUp);
                V wrist=rider.AirBone(hand);
                // At the first positive catch weight both risers are fully
                // extended. Keep the palms below the stitched reinforcement.
                V line=new V(side*.143f,-.016f,.001f)+(port?webLeft*.519f:webRight*.544f);
                V contact=yoke+riserTurn*(line*webScale);
                V at=V.Lerp(origin+frame*V.Lerp(wide,pin,tuck),contact,catchUp);
                V elbow=origin+frame*new V(side*(.231f+.146f*width),-.226f,.011f);
                elbow=V.Lerp(elbow,rider.AirBone(hand-1)+(at+turn*palm-wrist)*.55f,catchUp);
                float open=spread*(1-tuck)*(1-Smooth(.65f,1,catchUp));
                var hold=new Catch{palm=inverse*(at-origin),turn=inverse*turn,elbow=inverse*(elbow-origin),open=open};
                if(port)portCatch=hold;else starboardCatch=hold;
                PoseRiserHand(side,at,turn,elbow,open,0);
            }
        }
    }
}
