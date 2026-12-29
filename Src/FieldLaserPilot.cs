using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.UI;
using NuclearOption.MissionEditorScripts;
using UnityEngine;

namespace AH16N.Airborne {
    // The pilot can transmit their own native marks while listening to a
    // teammate. Keep both the TGP list and HQ's shared laser references intact.
    internal static class FieldLaserPilot {
        static Aircraft current;
        static Unit lastSpot;
        static int lastCode,pending=-1,desired;
        static uint epoch;
        static float nextReport,nextCheck,expires;
        static readonly List<Unit> display=new List<Unit>(1);
        static readonly List<Unit> empty=new List<Unit>(0);

        internal static void Install(Harmony h){
            HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(FieldLaserPilot),name);
            h.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation),"Fire"),prefix:Hook(nameof(Instant)));
            h.Patch(AccessTools.DeclaredMethod(typeof(MountedMissile),"Fire"),prefix:Hook(nameof(Released)),postfix:Hook(nameof(Advance)));
            h.Patch(AccessTools.DeclaredMethod(typeof(LaserSeeker),"TrackLaser"),postfix:Hook(nameof(CheckSpot)));
        }
        internal static void Tick(){
            if(GameManager.IsHeadless||FieldView.Active||!Application.isFocused||
               !GameManager.flightControlsEnabled||Time.timeScale<=0||GameplayUI.GameIsPaused||
               InputFieldChecker.InsideInputField||LeaderboardMenu.IsOpen()||DynamicMap.mapMaximized||
               (CursorManager.GetFlags()&(CursorFlags.Chat|CursorFlags.Loading|CursorFlags.GameMenu|
                 CursorFlags.Dialogue|CursorFlags.SelectionMenu|CursorFlags.CameraControlUI))!=0)return;
            if(!GameManager.GetLocalAircraft(out var a)||!a||!a.LocalSim||a.disabled||!a.weaponManager||a.HasEjected())return;
            if(current!=a||epoch!=AirNetwork.Version){
                current=a;epoch=AirNetwork.Version;pending=-1;lastCode=0;lastSpot=null;nextCheck=nextReport=0;
                FieldKeys.Refresh();
            }
            var wi=a.weaponManager.currentWeaponStation?.WeaponInfo;
            bool receive=wi&&wi.laserGuided;
            int code=FieldSignals.PilotCode(a);
            // A guest may tap several times before the first reply. Coalesce
            // those taps and wait for the host before authorizing a launch.
            if(pending<0||Time.unscaledTime>=expires){desired=code;pending=-1;}
            else if(pending==code)pending=-1;
            var key=FieldKeys.FlightKey(FieldKey.LaserCode);
            bool press=!QuickWheel.Busy&&FieldKeys.Down(key)&&(receive||a.GetLaserDesignator()||code!=0)&&
                !(RadialMenuMain.i&&RadialMenuMain.IsInUse())&&FieldKeys.ShortcutFree(key);
            if(press)desired=(desired+1)%5;
            if(pending>=0)return;
            if(desired!=code){
                FieldSignals.SetPilotCode(a,desired);
                code=FieldSignals.PilotCode(a);
                if(AirNetwork.Client&&desired!=code){
                    pending=desired;expires=Time.unscaledTime+1.8f;return;
                }
                nextCheck=nextReport=0;
            }
            if(code==0&&lastCode==0&&!press||Time.time<nextCheck&&code==lastCode)return;
            nextCheck=Time.time+.15f;
            var u=code!=0&&receive?Select(a,code):null;
            if(lastCode==code&&ReferenceEquals(lastSpot,u))return;
            if(Time.time<nextReport&&code==lastCode)return;
            lastCode=code;lastSpot=u;nextReport=Time.time+.7f;
            if(!AircraftActionsReport.i)return;
            string state=u?(u.definition?u.definition.code:"Target marked"):receive?"Waiting for spot":"Designator";
            AircraftActionsReport.i.ReportText(code==0?"Laser code off":"Laser "+code+"  ·  "+state,2.5f);
        }
        internal static bool Tuning(Aircraft a,WeaponInfo wi)=>pending>=0&&a==current&&wi&&wi.laserGuided&&
            AirNetwork.Client&&epoch==AirNetwork.Version&&Time.unscaledTime<expires;
        internal static int Receiver(Aircraft a,WeaponInfo wi){
            if(!wi||!wi.laserGuided||!a||!a.LocalSim||!AirNetwork.Playing||!GameManager.IsLocalAircraft(a))return 0;
            return FieldSignals.PilotCode(a);
        }
        internal static void Collect(Aircraft a,int code,List<Unit> output)=>FieldSignals.CollectMarks(a,code,output);
        internal static Unit Select(Aircraft plane,int code){
            if(code<1||code>4||!plane||plane.disabled||!plane.NetworkHQ)return null;
            var u=FieldSignals.CodedTarget(plane,code);
            return u&&!u.disabled&&u.NetworkHQ&&u.NetworkHQ!=plane.NetworkHQ&&plane.NetworkHQ.IsTargetLased(u)?u:null;
        }
        // Only the launch and HUD views are combined. Never append a ground
        // contact to WeaponManager's list or spend a TGP channel on it.
        static readonly List<Unit> marks=new List<Unit>(4);
        static Aircraft lastSender;
        static Unit lastRelease;
        static int lastBand;
        static float lastTime;
        static void Fill(Aircraft a,int code,List<Unit> result){
            result.Clear();
            if(!a||!a.weaponManager||!a.NetworkHQ||a.disabled)return;
            var d=a.GetLaserDesignator();
            if(d){
                var native=a.weaponManager.GetTargetList();
                for(int i=0;i<native.Count&&result.Count<d.GetMaxTargets();i++){
                    var u=native[i];
                    if(u&&!u.disabled&&u.NetworkHQ&&u.NetworkHQ!=a.NetworkHQ&&
                       d.IsLased(u)&&a.NetworkHQ.IsTargetLased(u)&&!result.Contains(u))result.Add(u);
                }
            }
            Collect(a,code,marks);
            if(marks.Count==0){
                var spot=Select(a,code);
                if(spot)marks.Add(spot);
            }
            for(int i=0;i<marks.Count;i++)
                if(!result.Contains(marks[i]))result.Add(marks[i]);
            // A single selection uses immediate fire. Move on only after
            // a real release so HUD polls cannot consume a slot.
            if(result.Count>1&&lastSender==a&&lastBand==code&&lastRelease&&Time.time-lastTime<8f){
                int next=result.IndexOf(lastRelease)+1;
                if(next>0&&next<result.Count){
                    result.Reverse(0,next);
                    result.Reverse(next,result.Count-next);
                    result.Reverse();
                }
            }
        }
        static readonly List<Unit> check=new List<Unit>(6);
        internal static Unit Lead(Aircraft a,int code){
            Fill(a,code,check);
            return check.Count>0?check[0]:null;
        }
        internal static bool Focus(Aircraft a,WeaponInfo wi,ref List<Unit> supplied,ref List<Unit> cached,ref GlobalPosition known){
            int code=Receiver(a,wi);
            if(code==0){
                if(ReferenceEquals(cached,display)){
                    cached=supplied;
                    if(a&&a.NetworkHQ&&cached!=null&&cached.Count>0&&cached[0])
                        a.NetworkHQ.TryGetKnownPosition(cached[0],out known);
                }
                return false;
            }
            Fill(a,code,display);
            if(display.Count!=0)a.NetworkHQ.TryGetKnownPosition(display[0],out known);
            supplied=cached=display;
            return true;
        }
        internal static List<Unit> Salvo(Aircraft a,int code){
            Fill(a,code,check);
            return check.Count>0?new List<Unit>(check):empty;
        }
        internal static bool Launch(Aircraft a,int code,ref Unit target){
            // WeaponManager can call LaunchMount directly on a single selection.
            if(a.weaponManager.GetTargetList().Count<=1)target=Lead(a,code);
            if(!target||target.disabled)return false;
            return OwlLaser.Onboard(a,target)||FieldSignals.CodedSpot(a,code,target);
        }
        static bool Instant(WeaponStation __instance,Unit __0,ref Unit __1){
            if(!(__0 is Aircraft a))return true;
            if(Tuning(a,__instance.WeaponInfo))return false;
            int code=Receiver(a,__instance.WeaponInfo);
            if(code==0)return true;
            if(!a.weaponManager||a.weaponManager.currentWeaponStation!=__instance)return false;
            if(Hydra.Owns(__instance.WeaponInfo)){
                if(a.weaponManager.GetTargetList().Count!=0)return true;
                __1=OwlLaser.LinkedLead(a,code);
                return __1;
            }
            if(a.weaponManager.GetTargetList().Count>1&&__1)return Launch(a,code,ref __1);
            __1=Lead(a,code);
            return __1;
        }
        static void Advance(Unit __0,Unit __1,WeaponStation __3,bool ___fired){
            if(!___fired||!__1||__3==null||!(__0 is Aircraft a)||!a||!a.LocalSim||
               Hydra.Owns(__3.WeaponInfo))return;
            int code=Receiver(a,__3.WeaponInfo);
            if(code==0)return;
            lastRelease=__1;lastSender=a;lastBand=code;lastTime=Time.time;
        }

        // MountedMissile can wait for a rail or a bay door before spawning
        // the server projectile. Freeze the code at release, never at impact.
        sealed class Order {
            internal Aircraft sender;
            internal WeaponInfo weapon;
            internal Unit target;
            internal int code;
            internal float deadline;
        }
        static readonly ConditionalWeakTable<Aircraft,List<Order>> rails=new ConditionalWeakTable<Aircraft,List<Order>>();
        static readonly ConditionalWeakTable<LaserSeeker,Order> orders=new ConditionalWeakTable<LaserSeeker,Order>();
        static void Released(Unit __0,Unit __1,WeaponStation __3,bool ___fired){
            if(___fired||!(__0 is Aircraft a)||!a||!a.IsServer||!AirNetwork.Authority||
               __3==null||!__3.WeaponInfo||!__3.WeaponInfo.laserGuided)return;
            int code=FieldSignals.PilotCode(a);
            if(code==0||OwlLaser.Onboard(a,__1))return;
            var queue=rails.GetOrCreateValue(a);
            for(int i=queue.Count-1;i>=0;i--)if(Time.time>queue[i].deadline)queue.RemoveAt(i);
            queue.Add(new Order{sender=a,weapon=__3.WeaponInfo,target=__1,code=code,deadline=Time.time+8});
        }
        internal static void Assigned(LaserSeeker seeker,Missile missile,ref Unit target){
            orders.Remove(seeker);
            if(!missile||!missile.IsServer||!(missile.owner is Aircraft a)||!a||!rails.TryGetValue(a,out var queue))return;
            for(int i=0;i<queue.Count;i++){
                var order=queue[i];
                if(Time.time>order.deadline){queue.RemoveAt(i--);continue;}
                if(order.weapon!=missile.GetWeaponInfo())continue;
                if(order.target?order.target.persistentID!=missile.targetID:missile.targetID!=PersistentID.None)continue;
                queue.RemoveAt(i);
                // Initialize may have fallen back to another friendly spot.
                // Never allow that fallback to become a coded assignment.
                if(!order.target||target!=order.target){
                    target=null;missile.SetTarget(null);return;
                }
                orders.Add(seeker,order);
                return;
            }
        }
        static void CheckSpot(LaserSeeker __instance,Unit ___targetUnit,ref bool __result){
            // The original seeker still checks field of view, timing and LOS.
            if(__result&&orders.TryGetValue(__instance,out var order))
                __result=order.sender&&order.target&&___targetUnit==order.target&&
                    FieldSignals.CodedSpot(order.sender,order.code,order.target);
        }
    }
}
