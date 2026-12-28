using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using Net=AH16N.Airborne.AirNetwork;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // The crew action crosses the same authenticated channel as boarding.
        // Only the server looks for survivors, reserves one or calls Capture.
        internal static void Hoist(Aircraft a,int station){
            if(!CanSend||!a||!GameManager.IsLocalAircraft(a))return;
            var p=Request(Command.Hoist);
            p.Id(a);p.B(station);Submit(p);
        }
        static readonly List<GroundRecovery> rescuers=new List<GroundRecovery>(8);
        internal static void AddRescue(GroundRecovery item){
            if(!rescuers.Contains(item))rescuers.Add(item);
        }
        internal static void DropRescue(GroundRecovery item)=>rescuers.Remove(item);
        internal sealed partial class Peer {
            internal float recoverySync;
            partial void ResetGear(){recoverySync=0;}
        }
        static partial void OtherEffects(Peer g,float now){
            // A survivor is removed on the server after capture. A new observer
            // needs the total even if the basket stopped moving minutes ago.
            if(g.recoverySync==0)g.recoverySync=now+1.25f;
            bool baseline=g.recoverySync>0&&now>=g.recoverySync;
            if(baseline)g.recoverySync=-1;
            for(int i=0;i<rescuers.Count;i++){
                var recovery=rescuers[i];if(!recovery)continue;
                var a=recovery.Air;
                if(!a||!a.IsServer||a.disabled||a.NetId==0||a.NetworkHQ!=g.side)continue;
                if(!recovery.Transmitting&&!(baseline&&recovery.HasSaved))continue;
                var m=g.reports.Begin(g.epoch);
                m.B(4);m.Id(a);m.U((uint)g.tick);
                recovery.SendPose(m);
                m.Post(g.connection,Kind.Effect,baseline);
                g.credit-=m.used;m.used=0;
            }
        }
        static partial void ListenSupplement(int code,ref Input p){
            if(code==5&&Client){DisplayRound(ref p);return;}
            if(code!=4||!Client)return;
            var a=Entity<Aircraft>(p.U());var stamp=p.U();
            if(!p.ok||!a||a.disabled||a.IsServer||Ref(a.NetworkHQ)!=sideId||!a.TryGetComponent<GroundRecovery>(out var kit))return;
            kit.CopyPose(stamp,ref p);
        }
        static partial void ClearOtherVisuals(){
            foreach(var kit in rescuers)if(kit)kit.ClearReplica();
        }
    }
}

namespace AH16N {
    internal sealed partial class GroundRecovery {
        RescueWinch hoist;
        int lastRescued;
        float sendUntil,probeAt;
        bool support;
        internal Aircraft Air=>air;
        internal bool HasSaved=>lastRescued>0;
        internal bool Transmitting{
            get{
                bool lowered=hoist&&hoist.Equipped&&!hoist.ParkedBasket;
                int rescued=Saved+(hoist&&hoist.Equipped?hoist.Saved:0);
                if(lowered||rider!=null||lastRescued!=rescued){
                    lastRescued=rescued;sendUntil=Time.unscaledTime+.8f;
                    return true;
                }
                return Time.unscaledTime<sendUntil;
            }
        }
        internal void UseWinch(RescueWinch value){hoist=value;}
        bool AtRest(){
            if(!Net.RemotePilot(air))return air.LocalSim&&!air.simplePhysics&&!air.rb.isKinematic&&GameManager.IsLocalAircraft(air)&&deck.Settled;
            if(air.HasEjected()||!air.IsLanded()||air.radarAlt>1.25f)return false;
            if(Time.time<probeAt)return support;
            probeAt=Time.time+.12f;
            return support=Transport.SupportedGuest(air);
        }
        internal void SendPose(Net.Packet m){
            bool winch=hoist&&hoist.Equipped;
            var passenger=winch&&hoist.rider!=null?hoist.rider:rider;
            m.H(Saved);m.B(winch?1:0);
            if(winch)hoist.SendWinch(m);
            if(passenger==null||!passenger.Valid){m.U(0);return;}
            passenger.SendPose(m,air.transform);
        }
        RescuePilot replica;
        uint lastStamp;
        float lastPoseAt;
        internal bool HasVisitor=>replica!=null&&replica.p;
        internal void CopyPose(uint stamp,ref Net.Input p){
            if(lastStamp!=0&&unchecked((int)(stamp-lastStamp))<=0)return;
            int count=p.H(),installed=p.B();
            if(!p.ok||installed>1)return;
            if(installed==1){
                if(!hoist||!hoist.Equipped)return;
                hoist.CopyWinch(stamp,ref p);
            }
            uint id=p.U();if(!p.ok)return;
            lastStamp=stamp;lastPoseAt=Time.unscaledTime;
            if(count>Saved)Notify("Pilot rescued");
            Saved=count;
            var pilot=Net.Entity<PilotDismounted>(id);
            if(hoist)hoist.visiblePilot=pilot;
            if(replica!=null&&(!pilot||pilot!=replica.p))StopVisual();
            if(!pilot||pilot.IsServer||pilot.disabled||pilot.NetworkHQ!=air.NetworkHQ)return;
            if(replica==null)replica=RescuePilot.Visual(air,pilot);
            replica?.CopyPose(ref p);
        }
        void DisplaySurvivor(){
            if(replica==null)return;
            if(!air||air.disabled||Time.unscaledTime-lastPoseAt>.55f||!replica.DrawCopy(air.transform))StopVisual();
        }
        internal void ClearReplica(){
            lastStamp=0;StopVisual();
            if(hoist)hoist.ClearReplica();
        }
        void StopVisual(){if(replica!=null)replica.EndCopy();replica=null;}
    }
}
