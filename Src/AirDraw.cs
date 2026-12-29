using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    internal sealed partial class Rider {
        static readonly List<Rider> standby=new List<Rider>(384);
        static readonly Plane[] viewPlanes=new Plane[6];
        Posture pausedKit;
        bool unpresented,skipDraw,heldLimbs,waitForSight;
        // Store the exact evaluated posture. Only materialize the eye / grip
        // transform when a hidden actor needs a sight test, a shot or a render.
        void ResolveSight(){
            waitForSight=false;
            PoseCore(ref pausedKit,null,false,true);
        }
        internal Transform MuzzleGrip {
            get {
                if(waitForSight)ResolveSight();
                if(shelved&&actorRoot)Place(visualCenter,visualHeading);
                return kit.weapon;
            }
        }
        V visualCenter;
        internal bool CanProject=>formation!=null&&pendingUniform==null&&native&&
            fallen==null&&kit.Grouped&&!toolOffBelt;
        internal void ScheduleStep(Airborne.Person owner,in Airborne.Person.FootFrame frame,
                in Posture pose,float height,V point,float lastY,PosePass pass){
            if(walk==null)walk=new FootWork();
            footOwner=owner;waitForSight=false;
            // A hidden walker needs the same foot contacts, world transform and
            // head socket for the simulation. Finish its limbs if any camera sees it.
            walk.feetOnly=!DrawNow(point);
            walk.goal=frame;walk.source=pose;walk.baseHeight=height;walk.startY=lastY;walk.point=point;
            unpresented=false;
            arms.torso=HeadBase(in pose);arms.full=true;
            pass.Enqueue(this);
        }
        static V observerPoint;
        bool parked;
        int invisibleSince;
        static int sceneFrame;
        internal static int framePhase=>sceneFrame;
        internal static float fieldTime;
        static float safeDistance;
        // Renderer.isVisible includes shadow passes. Keep the last camera
        // volumes for scheduling only. The current cameras still get the
        // final say before culling, even after a cut or an origin change.
        const float fringe=24f;
        const float shellRange=248f*248f;
        static readonly Plane[][] capture=new Plane[12][];
        static int captureFrame,captureCount;
        static bool inPlay;
        static bool InView(Plane[] planes,V point,float pad){
            for(int k=0;k<6;k++){
                ref var p=ref planes[k];
                if(p.GetDistanceToPoint(point)<-pad)return false;
            }
            return true;
        }
        bool DrawNow(V at){
            if(parked)return false;
            if(inPlay&&captureFrame==sceneFrame-1&&captureCount>0&&captureCount<=capture.Length&&
               (at-observerPoint).sqrMagnitude>shellRange){
                int j=0;
                while(j<captureCount&&!InView(capture[j],at,fringe))j++;
                if(j==captureCount)return false;
            }
            return uniform.isVisible||middle.isVisible||coarse.isVisible;
        }
        internal void RestoreShell(){
            if(!parked)return;
            parked=false;invisibleSince=0;
            if(actorRoot)actorRoot.gameObject.SetActive(true);
        }
        // This is only the rider's visual branch. The Container, hitbox, AI,
        // damage, contacts and motion are on their own live simulation objects.
        void ParkIfUnused(){
            if(parked||!unpresented||formation==null||pendingUniform!=null)return;
            if((visualCenter-observerPoint).sqrMagnitude<shellRange){invisibleSince=0;return;}
            if(invisibleSince==0){invisibleSince=sceneFrame;return;}
            if(sceneFrame-invisibleSince<20||!actorRoot||!actorRoot.gameObject.activeSelf)return;
            parked=true;actorRoot.gameObject.SetActive(false);
        }
        internal static void StartFieldFrame(){
            var camera=CameraStateManager.i?CameraStateManager.i.mainCamera:null;
            inPlay=camera!=null;
            observerPoint=camera?camera.transform.position:V.zero;
            sceneFrame=UnityEngine.Time.frameCount;
            fieldTime=UnityEngine.Time.fixedTime;
            safeDistance=UnityEngine.Mathf.Max(425f,UnityEngine.QualitySettings.shadowDistance+128f);
            safeDistance*=safeDistance;
            if(camera)for(int i=0;i<standby.Count;i++)standby[i].ParkIfUnused();
            standby.Clear();
        }

        // The soldier still steps, turns, hears, sees, makes decisions, takes damage,
        // and handles his gun at the same simulation rate. Only the final visual
        // arm and leg solves can wait for a camera.
        internal void FieldPose(ref Posture p,V position,Q facing,bool passive,PosePass work,bool workerSafe){
            if(shelterStep!=0)Shelter(0,false);
            if(Airborne.AirNetwork.Host&&Airborne.AirNetwork.Guests!=0)broadcast=p;
            waitForSight=false;
            if((!passive&&work==null)||formation==null||!native||pendingUniform!=null||
                DrawNow(position)){
                // A marching or resting soldier needs his exact eye position now.
                // The remaining pose can run with the limb pass in the same frame.
                Place(position,facing);
                if((passive||workerSafe)&&work!=null&&formation!=null&&pendingUniform==null&&native&&
                   fallen==null&&kit.Grouped&&p.slingOut==0&&p.exchange==null&&p.launch.draw==0&&
                   p.seat==0&&p.secure==0&&p.observe==0&&!toolOffBelt&&!seatBelt&&!kit.moved){
                    unpresented=false;
                    arms.torso=HeadBase(in p);
                    arms.pose=p;
                    arms.full=true;
                    work.Enqueue(this);
                }else AirPose(ref p,work);
                return;
            }
            if(!passive){
                if(fallen==null&&kit.Grouped&&p.slingOut==0&&p.exchange==null&&
                   p.launch.draw<=0&&p.seat==0&&p.observe==0&&!toolOffBelt&&!seatBelt&&!kit.moved){
                    if(workerSafe&&(parked||(position-observerPoint).sqrMagnitude>shellRange)){
                        PlaceOutside(position,facing);
                        waitForSight=true;
                    }else{
                        Place(position,facing);
                        PoseCore(ref p,null,false,true);
                    }
                    heldLimbs=false;pausedKit=p;unpresented=true;
                    visualCenter=position;standby.Add(this);return;
                }
                Place(position,facing);
                skipDraw=true;
                try{AirPose(ref p,work);}finally{skipDraw=false;}
                if(!unpresented)return;
                visualCenter=position;
                standby.Add(this);
                return;
            }
            PlaceOutside(position,facing);
            // Perception uses this exact head position between updates.
            HeadBase(in p);
            heldLimbs=false;
            pausedKit=p;
            unpresented=true;
            visualCenter=position;
            standby.Add(this);
        }
        Q HeadBase(in Posture p){
            Q chest=Q.Euler(p.pitch,p.twist,p.lean);
            V pelvis=Dir(1);
            if(p.advance>0)pelvis=V.forward*(.019f*p.advance)+Q.Euler(6f*p.advance,-p.waist,0)*pelvis;
            poseP[2]=pelvis+chest*(Dir(2)-Dir(1))+chest*(new V(0,-.018f,.006f)+p.cheek);
            return chest;
        }
        internal void FillPose(){
            if(restOwner!=null)FlushVisual();
            RestoreShell();invisibleSince=0;
            if(!unpresented||!Root||formation==null)return;
            if(!heldLimbs){AirPose(ref pausedKit);return;}
            heldLimbs=unpresented=false;
            SolveLimbs(ref arms.pose,arms.torso,arms.stock,arms.gun,arms.rot,false);
            kit.Present(poseP[1],arms.torso,arms.gun,arms.rot);
            Render();
        }
        // Check current frusta too, including sight cameras. A cut, zoom or
        // turn can expose people that were invisible on the previous frame.
        static void ShowEntering(UnityEngine.Camera camera){
            if(!camera||(camera.cullingMask&(1<<PhysicsLayers.Default))==0)return;
            int stamp=UnityEngine.Time.frameCount;
            if(captureFrame!=stamp){captureCount=0;captureFrame=stamp;}
            int slot=captureCount++;
            var planes=slot<capture.Length?(capture[slot]??(capture[slot]=new Plane[6])):viewPlanes;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            int n=standby.Count;
            for(int i=0;i<n;i++){
                var r=standby[i];
                if(!r.unpresented)continue;
                var v=r.visualCenter;
                float pad=(v-observerPoint).sqrMagnitude>shellRange?fringe:3.5f;
                if(InView(planes,v,pad))r.FillPose();
            }
        }
    }
}
