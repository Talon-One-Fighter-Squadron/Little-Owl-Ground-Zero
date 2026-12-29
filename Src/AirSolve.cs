using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    internal sealed partial class Rider {
        // Aim, root motion, weapon transforms and detection are ready immediately.
        // A grouped uniform can finish its limb matrices with other uniforms,
        // before the same frame is sent to the renderer.
        struct Limbs {
            internal Posture pose;
            internal V gun;
            internal Q torso,rot;
            internal float stock;
            internal bool full;
        }
        Limbs arms;
        V clothPoint;
        Q clothFrame;
        float clothDepth;
        bool waiting;
        // A private numerical rig per streamed actor. It never holds live
        // transforms, effects, weapon objects or simulation callbacks.
        // Written to a private result owned by this actor. No game object is
        // passed to the solver. The renderer consumes it later in this frame.
        sealed class FootWork {
            internal Airborne.Person.FootFrame goal;
            internal Posture source;
            internal V point,position;
            internal float baseHeight,startY,lastY;
            internal bool rising,feetOnly;
            internal void Finish(ref Posture pose){
                pose=source;
                var h=baseHeight;lastY=startY;
                goal.Project(null,ref pose,ref h,ref lastY,out rising);
                position=point+V.up*h;
                if(pose.shift.z!=0||pose.shift.x!=0){
                    pose.footL-=pose.shift;pose.footR-=pose.shift;
                    position+=goal.head*pose.shift;
                }
            }
        }
        FootWork walk;
        Airborne.Person footOwner;
        bool computingFoot;
        Rider scratch;
        Rider(Rider source){
            native=source.native;
            kit=new Airborne.Gear(source.kit);
        }
        Rider Isolate(){
            Rider r=scratch??(scratch=new Rider(this));
            r.arms=arms;
            r.walk=footOwner!=null?walk:null;r.computingFoot=r.walk!=null;
            r.poseP[1]=poseP[1];
            // A rifleman can take over a fallen gunner's weapon. Reuse the
            // worker, but keep the weapon-dependent carry and grip in sync.
            r.kit.grip=kit.grip;
            if(r.kit.job!=kit.job){
                r.kit.job=kit.job;r.kit.heavy=kit.heavy;r.kit.slant=kit.slant;r.kit.sight=kit.sight;
            }
            r.waiting=true;
            return r;
        }
        void Merge(){
            Rider s=scratch;
            if(footOwner!=null){
                arms.pose=s.arms.pose;
                if(walk.feetOnly)return;
            }
            int index=arms.full?0:4;
            if(arms.full){
                arms.stock=s.arms.stock;arms.gun=s.arms.gun;arms.rot=s.arms.rot;
                clothPoint=s.clothPoint;clothFrame=s.clothFrame;clothDepth=s.clothDepth;
            }
            Array.Copy(s.poseP,index,poseP,index,16-index);
            Array.Copy(s.poseR,index,poseR,index,16-index);
            Array.Copy(s.joints,index,joints,index,16-index);
            kit.handLeft=s.kit.handLeft;kit.handRight=s.kit.handRight;
            leftTarget=s.leftTarget;rightTarget=s.rightTarget;
            airLeft=s.airLeft;airRight=s.airRight;
        }
        void SolveQueued(){
            if(!waiting)return;
            if(computingFoot||footOwner!=null){
                walk.Finish(ref arms.pose);
                if(walk.feetOnly)return;
            }
            if(arms.full)PoseCore(ref arms.pose,null,true);
            else SolveLimbs(ref arms.pose,arms.torso,arms.stock,arms.gun,arms.rot,true);
        }
        void SubmitQueued(){
            if(!waiting)return;
            waiting=false;
            if(footOwner!=null){
                if(Airborne.AirNetwork.Host&&Airborne.AirNetwork.Guests!=0)broadcast=arms.pose;
                footOwner.CommitStep(walk.lastY,walk.rising);
                if(walk.feetOnly)PlaceOutside(walk.position,walk.goal.head);
                else Place(walk.position,walk.goal.head);
                footOwner=null;
                if(walk.feetOnly){
                    pausedKit=arms.pose;
                    heldLimbs=false;
                    unpresented=true;
                    visualCenter=walk.position;
                    standby.Add(this);
                    return;
                }
            }
            if(arms.full){
                // Only the main thread touches Unity transforms and equipment.
                if(seal){
                    seal.localScale=new V(.984f,clothDepth,.971f);
                    seal.SetLocalPositionAndRotation(clothPoint,clothFrame);
                }
                kit.body.SetLocalPositionAndRotation(poseP[1],arms.torso);
                if(seatBelt)Airborne.AirObjects.Set(kit.belt,seatBelt=false);
                if(tubeStyle>=0)StowAirborne(in arms.pose,ref arms.gun,ref arms.rot);
                kit.weapon.SetLocalPositionAndRotation(arms.gun,arms.rot);
                kit.Secure(0,poseP[1],arms.torso,arms.gun,arms.rot);
                if(kit.moved)kit.LockMag();
            }
            // The belt moves during a stride. Use exactly the position the
            // serial solver supplied to the uniform; otherwise the pack slips.
            kit.Present(poseP[1],arms.torso,arms.gun,arms.rot);
            if(formation!=null&&pendingUniform==null)formation.Put(poseSlot,joints);
            else Render();
        }
        internal sealed class PosePass : IDisposable {
            // Only private copies are solved alongside the simulation. Render,
            // damage and perception see complete poses on the main thread.
            const int StreamSize=24;
            sealed class Helper {
                readonly PosePass owner;
                readonly AutoResetEvent wake=new AutoResetEvent(false);
                readonly AutoResetEvent end=new AutoResetEvent(false);
                readonly Thread thread;
                volatile bool done,published;
                internal Exception failure;
                readonly Rider[] jobs=new Rider[StreamSize];
                bool assigned;
                internal bool Offer(List<Rider> queue,int start){
                    // A scheduling poll must not enter the kernel while a block is still live.
                    if(assigned){
                        if(!published)return false;
                        end.WaitOne();
                    }
                    assigned=false;
                    if(failure!=null)return false;
                    for(int i=0;i<StreamSize;i++)jobs[i]=queue[start+i].Isolate();
                    published=false;assigned=true;wake.Set();return true;
                }
                internal void Join(){
                    if(!assigned)return;
                    end.WaitOne();assigned=false;
                    Array.Clear(jobs,0,StreamSize);
                }
                internal Helper(PosePass parent){
                    owner=parent;
                    thread=new Thread(Work){Name="Owl limb solver",IsBackground=true};
                    thread.Start();
                }
                void Work(){
                    while(true){
                        wake.WaitOne();
                        if(done)return;
                        try{
                            if(assigned){for(int i=0;i<StreamSize;i++)jobs[i].SolveQueued();}
                            else owner.Range();
                        }
                        catch(Exception e){failure=e;}
                        finally{published=true;end.Set();}
                    }
                }
                internal void Start()=>wake.Set();
                internal void Finish()=>end.WaitOne();
                internal void Close(){
                    done=true;wake.Set();thread.Join();
                    wake.Dispose();end.Dispose();
                }
            }
            readonly List<Rider> queue=new List<Rider>(384);
            Helper first,second;
            bool serial;
            int cursor,streamed;
            internal int totalStreamed;
            const int Batch=8;
            internal void Enqueue(Rider actor){
                if(actor.waiting)return;
                actor.waiting=true;queue.Add(actor);
                if(falling&&queue.Count%Batch==0&&Volatile.Read(ref cursor)>=falls.Count)FinishFalls();
                if(!falling&&first!=null&&queue.Count-streamed>=StreamSize&&queue.Count%Batch==0&&
                   (first.Offer(queue,streamed)||(second!=null&&second.Offer(queue,streamed))))streamed+=StreamSize;
            }
            // Reuse the same workers. Each call joins before the next stage
            // and each grounded rig retains its own constraints and time debt.
            readonly List<LastPose> falls=new List<LastPose>(96);
            bool falling;
            void EnsureWorkers(){
                if(serial||first!=null)return;
                try{
                    first=new Helper(this);
                    if(Environment.ProcessorCount>=10)second=new Helper(this);
                }catch(Exception e){Disable(e);}
            }
            internal void AddFall(LastPose rig)=>falls.Add(rig);
            // Only the detached ground simulation uses this queue. Its storage
            // belongs to the ragdoll. Start it while the host does formation,
            // movement and target work, then fence before any pose presentation.
            internal void BeginFalls(){
                int n=falls.Count;
                if(n==0)return;
                if(n>=5)EnsureWorkers();
                cursor=0;falling=true;
                if(n>=5&&first!=null){
                    first.Start();second?.Start();
                }else{
                    try{Range();}finally{falling=false;falls.Clear();}
                }
            }
            internal void FinishFalls(){
                if(!falling)return;
                Exception error=null;
                try{
                    if(Volatile.Read(ref cursor)<falls.Count)Range();
                }finally{
                    first.Finish();second?.Finish();
                    error=first.failure??second?.failure;
                    falling=false;
                    if(error!=null){
                        Disable(error);
                        for(int i=0;i<falls.Count;i++)falls[i].GroundSteps();
                    }
                    falls.Clear();
                }
            }
            void Range(){
                if(falling){
                    int n=falls.Count;
                    while(true){
                        int i=Interlocked.Increment(ref cursor)-1;
                        if(i>=n)return;
                        falls[i].GroundSteps();
                    }
                }
                int count=queue.Count;
                while(true){
                    int lo=Interlocked.Add(ref cursor,Batch)-Batch;
                    if(lo>=count)return;
                    int hi=Math.Min(count,lo+Batch);
                    for(int i=lo;i<hi;i++)queue[i].SolveQueued();
                }
            }
            internal void End(){
                FinishFalls();
                int n=queue.Count;
                if(n==0)return;
                try{
                    if(n>=96)EnsureWorkers();
                    // Solve the short final block while the last two isolated
                    // blocks finish. Never wake two threads for a handful of
                    // jobs or wait before doing the independent main-thread work.
                    int pending=n;
                    if(streamed!=0){
                        try{
                            if(n-streamed<=20){
                                for(int i=streamed;i<n;i++)queue[i].SolveQueued();
                                pending=streamed;
                            }
                        }finally{first.Join();second?.Join();}
                        var error=first.failure??second?.failure;
                        if(error!=null){
                            for(int i=0;i<streamed;i++)queue[i].scratch=null;
                            streamed=0;pending=n;Disable(error);
                        }else{
                            totalStreamed+=streamed;
                        }
                    }
                    if(first!=null&&((streamed!=0&&pending-streamed>20)||pending-streamed>=72)){
                        cursor=streamed;
                        first.Start();
                        second?.Start();
                        try{
                            // Tail actors and already isolated ones are disjoint. Copy
                            // completed poses while the workers solve the remainder.
                            for(int i=0;i<streamed;i++)queue[i].Merge();
                            Range();
                        }
                        finally{first.Finish();second?.Finish();}
                        Exception failure=first.failure??second?.failure;
                        if(failure!=null){
                            Disable(failure);
                            // Repeat from the saved goals, including any leg
                            // whose cached inputs were recorded before a fault.
                            for(int i=0;i<n;i++){
                                var a=queue[i];
                                a.airLeft=default;a.airRight=default;
                                a.SolveQueued();
                            }
                        }
                    }else{
                        for(int i=0;i<streamed;i++)queue[i].Merge();
                        for(int i=streamed;i<pending;i++)queue[i].SolveQueued();
                    }
                    for(int i=0;i<n;i++)queue[i].SubmitQueued();
                }finally{
                    for(int i=0;i<n;i++){queue[i].waiting=false;queue[i].footOwner=null;}
                    queue.Clear();streamed=0;
                }
            }
            void Disable(Exception failure){
                Dispose();
                Debug.LogWarning("Little Owl reverting to serial limb solve. "+failure.Message);
            }
            public void Dispose(){
                FinishFalls();
                serial=true;
                first?.Close();first=null;
                second?.Close();second=null;
            }
        }
    }
}
namespace AH16N.Airborne {
    internal sealed partial class Flight {
        internal Rider.PosePass fieldSolves;
        void OnDestroy(){
            // Reload can destroy this component before UnitRegistry.Clear. Drop the
            // managed roster too, without touching a newly created mission.
            if(ReferenceEquals(action,this))action=null;
            ReleaseFootOrders();icons.Release();fieldSolves?.Dispose();
        }
    }
}
