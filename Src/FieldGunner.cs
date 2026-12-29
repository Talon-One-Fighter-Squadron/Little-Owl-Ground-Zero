using System.Collections.Generic;
using HarmonyLib;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldGunner {
        enum Order : byte { Open=1, Close, Join, Leave, Aim, Notice, Set, Sample, Remove }
        enum Result : byte { None, Opened, Closed, Taken, Left, Changed, Busy, Park, Offline, Missing, Revoked }
        internal enum Fit : byte { Empty, Heavy, Grenade }
        internal enum Gate : byte { Safe, Ready, Traverse, Structure, Reload, Empty, Firing }
        internal sealed class Seat {
            internal uint id,ticket,occupant;
            internal int side;
            internal Fit fit;
            internal bool friendly,privateSeat,viaPassenger;
            internal Player pilot,gunner;
            internal AirNetwork.Peer pilotLink,crewLink;
            internal uint pilotEpoch,crewEpoch;
            internal Aircraft own;
            internal Aircraft air;
            internal Turret turret;
            internal Gun gun;
            internal Hardpoint point;
            internal WeaponStation station;
            internal Transform pivot,barrel,muzzle;
            internal FiringCone[] cones;
            internal bool linked,previousAuthority,restoreManual,trigger,hasAim,firstSample;
            internal float lastInput,retry,grace,received,lastShot=-20;
            internal ushort inputSequence,sampleSequence,shots;
            internal P aim,reported,previous,velocity,stepIn,stepOut;
            internal float yawRate,pitchRate;
            internal Sample newest;
            internal uint impactTicket;
            internal Vector3 hitPoint,hitFacing;
            internal int hitSurface;
            internal Gate gate;
            internal Rider figure;
            internal WindowBody stock;
            internal float nextPose;
            internal bool badFigure;
            internal bool Valid=>air&&air.rb&&!air.disabled&&turret&&gun&&muzzle&&pivot&&barrel
                &&gun.attachedUnit==air&&turret.GetAttachedUnit()==air&&!disabled(turret)&&!stowed(turret)
                &&point.part&&point.part.hitPoints>0&&!point.part.IsDetached()
                &&point.GetSpawnedPrefab()&&gun.gameObject.activeInHierarchy&&turret.gameObject.activeInHierarchy
                &&station.Number<air.weaponStations.Count&&air.weaponStations[station.Number]==station
                &&station.Weapons.Contains(gun)&&station.Turrets.Contains(turret);
            internal P Angles=>new P(traverse(turret),elevation(turret));
            internal string Caption=>fit==Fit.Grenade?"40 MM":"12.7 MM";
            internal string Door=>side<0?"L":"R";
        }
        static readonly List<Seat> seats=new List<Seat>(8);
        static Seat mine;
        static bool installed;
        static uint nonce;
        static Result notice;
        static float noticeUntil;
        static uint Next(){if(++nonce==0)nonce++;return nonce;}
        static Player Local()=>GameManager.GetLocalPlayer<Player>(out var player)?player:null;
        static Seat Find(uint id,int side){
            for(int i=0;i<seats.Count;i++)if(seats[i].id==id&&seats[i].side==side)return seats[i];
            return null;
        }
        static Seat ByTicket(uint ticket){
            for(int i=0;i<seats.Count;i++)if(seats[i].ticket==ticket)return seats[i];
            return null;
        }
        static Seat Occupied(Player player){
            if(!player)return null;
            for(int i=0;i<seats.Count;i++)if(seats[i].gunner==player&&seats[i].occupant!=0)return seats[i];
            return null;
        }
        internal static bool Active=>mine!=null;
        internal static bool Owns(Player player)=>Occupied(player)!=null;
        internal static bool Piloting(Player player){
            if(!player)return false;
            for(int i=0;i<seats.Count;i++)if(seats[i].pilot==player)return true;
            return false;
        }
        internal static Aircraft Viewer(Player player)=>Occupied(player)?.air;
        internal static bool Available(FactionHQ side){
            if(!installed||!side||!AirNetwork.Playing||GameManager.gameState!=GameState.Multiplayer)return false;
            for(int i=0;i<seats.Count;i++)if(seats[i].friendly&&!seats[i].privateSeat&&seats[i].air&&seats[i].air.Player)return true;
            foreach(var a in UnitRegistry.allAircraft)
                if(a&&a.Player&&a.NetworkHQ==side&&!a.disabled&&(Cabin.Find(a)==Cabin.Ibis||OwlSeat.For(a)!=null))return true;
            return false;
        }
        static bool Pilot(Aircraft a,Player p)=>a&&p&&a.rb&&!a.disabled&&a.NetId!=0&&a.Player==p
            &&p.Aircraft==a&&p.HQ&&p.HQ==a.NetworkHQ&&!a.HasEjected()&&a.pilots!=null
            &&a.pilots.Length>0&&a.pilots[0]&&!a.pilots[0].dead&&Cabin.Find(a)==Cabin.Ibis;
        static bool Ready(Player p){
            if(!p||OwlSeat.Owns(p)||!p.HQ||p.PilotDismounted||p.AircraftSpawnPending||Piloting(p)||FieldControl.Owns(p))return false;
            var a=p.Aircraft;
            return !a||a.Player==p&&a.rb&&!a.disabled&&!a.HasEjected()&&a.IsLanded()&&a.radarAlt<1.25f
                &&a.rb.linearVelocity.sqrMagnitude<1f&&a.transform.up.y>.95f;
        }
        static bool Connected(AirNetwork.Peer link,uint epoch,Player p)=>p&&
            (link==null?(GameManager.gameState==GameState.SinglePlayer?Local()==p:GameManager.IsLocalPlayer(p)):
             link.ready&&link.epoch==epoch&&link.side==p.HQ&&
             link.connection.IsConnected&&link.connection.IsAuthenticated&&link.connection.SceneIsReady&&
             link.connection.TryGetPlayer<Player>(out var actual)&&actual==p);
        static bool Live(Seat s)=>s.Valid&&s.air.IsServer&&(s.privateSeat?
            s.viaPassenger&&!s.air.playerRef.Valid()&&AirCargo.FriendlyPilot(s.air,s.air.NetworkHQ):
            Pilot(s.air,s.pilot)&&Connected(s.pilotLink,s.pilotEpoch,s.pilot)&&!FieldControl.Owns(s.pilot));
        // Solo has no remote recipient and may use a local player without a
        // network id. Zero remains the unoccupied value on every seat.
        static uint CrewId(Player p)=>p.NetId==0&&GameManager.gameState==GameState.SinglePlayer?1u:p.NetId;
        static bool Present(Seat s,float now)=>s.gunner&&CrewId(s.gunner)==s.occupant&&
            s.gunner.HQ==s.air.NetworkHQ&&s.gunner.Aircraft==s.own&&Ready(s.gunner)&&
            (!s.viaPassenger||FieldPassenger.CanGun(s.gunner,s.air))&&
            Connected(s.crewLink,s.crewEpoch,s.gunner)&&now-s.lastInput<GunnerRules.LeaseHold;

        // One native station may own both windows, and the order of Weapons
        // need not agree with Turrets. Bind by the actual safety weapon.
        static bool Resolve(Seat s,Aircraft a){
            if(!a||!a.rb||a.disabled||a.NetId!=s.id||Cabin.Find(a)!=Cabin.Ibis)return false;
            foreach(var ws in a.weaponStations){
                if(ws==null||ws.Turrets==null)continue;
                foreach(var turret in ws.Turrets){
                    if(!turret||turret.GetAttachedUnit()!=a||!(safetyWeapon(turret) is Gun gun)||!gun||gun.attachedUnit!=a)continue;
                    var hard=hardpoint(gun);var option=mount(gun);
                    if(hard==null||!hard.transform||!option||!option.turret||!gun.info||!gun.info.gun)continue;
                    Fit fit=option.jsonKey=="Turret_12.7mm_door"?Fit.Heavy:
                        option.jsonKey=="Turret_40mm_grenade"?Fit.Grenade:Fit.Empty;
                    if(fit==Fit.Empty||s.fit!=Fit.Empty&&fit!=s.fit)continue;
                    float x=a.transform.InverseTransformPoint(hard.transform.position).x;
                    if(x*s.side<.8f)continue;
                    var tips=muzzles(gun);var array=firingCones(turret);
                    // Both supported guns are unguided, one muzzle, automatic.
                    // Slower guns use a different native RPC for individual shots.
                    if(tips==null||tips.Length!=1||!tips[0]||array==null||array.Length!=3||fireInterval(gun)<=0||
                       fireInterval(gun)>.2f||guided(gun)||!gun.transform.IsChildOf(turret.transform))continue;
                    s.air=a;s.turret=turret;s.gun=gun;s.point=hard;s.station=ws;s.fit=fit;
                    s.pivot=turret.transform.parent;s.barrel=gun.transform;s.muzzle=tips[0];s.cones=array;
                    return s.Valid;
                }
            }
            return false;
        }
        static void Open(Player pilot,AirNetwork.Peer link,Aircraft a){
            for(int i=seats.Count-1;i>=0;i--)if(seats[i].air==a&&seats[i].privateSeat)Remove(i);
            for(int side=-1;side<=1;side+=2){
                var s=new Seat{id=a.NetId,side=side,ticket=Next(),friendly=true,pilot=pilot,pilotLink=link,pilotEpoch=link?.epoch??0};
                if(Resolve(s,a))seats.Add(s);
            }
            if(seats.Count!=0&&!Flight.action)Flight.NewMap();
        }
        static Result Command(AirNetwork.Peer link,Player actor,Order command,uint key,float now){
            if(!installed||!AirNetwork.Host||GameManager.gameState!=GameState.Multiplayer||!actor||actor.NetId==0||
               !Connected(link,link?.epoch??0,actor))return Result.Offline;
            if((command==Order.Open||command==Order.Join)&&FieldPassenger.Owns(actor))return Result.Busy;
            if(command==Order.Open||command==Order.Close){
                var a=actor.Aircraft;
                if(!a||a.NetId!=key)return Result.Changed;
                if(command==Order.Close){
                    for(int i=seats.Count-1;i>=0;i--)if(seats[i].pilot==actor&&seats[i].air==a)Remove(i);
                    return Result.Closed;
                }
                if(!Pilot(a,actor)||!a.IsServer||Owns(actor)||FieldControl.Owns(actor))return Result.Busy;
                if(!Piloting(actor))Open(actor,link,a);
                return Piloting(actor)?Result.Opened:Result.Missing;
            }
            var s=ByTicket(key);
            if(s==null||!Live(s)||s.air.NetworkHQ!=actor.HQ)return Result.Changed;
            if(command==Order.Leave){
                if(s.gunner!=actor||s.crewLink!=link)return Result.Changed;
                Release(s);return Result.Left;
            }
            if(command!=Order.Join||s.privateSeat)return Result.Changed;
            bool free=Ready(actor);
            if(!GunnerRules.CanJoin(s.Valid,s.air.NetworkHQ==actor.HQ,actor!=s.pilot,
               s.occupant==0,free,Owns(actor)))return !free?Result.Park:Result.Busy;
            return TakeWindow(s,actor,link,now,false)?Result.Taken:Result.Busy;
        }
        static bool TakeWindow(Seat s,Player actor,AirNetwork.Peer link,float now,bool passenger){
            s.viaPassenger=passenger;
            s.gunner=actor;s.occupant=CrewId(actor);s.own=actor.Aircraft;s.crewLink=link;s.crewEpoch=link?.epoch??0;
            s.ticket=Next();s.lastInput=now;s.hasAim=false;s.trigger=false;s.shots=0;
            s.aim=s.Angles;
            Bind(s);
            if(link==null&&!Enter(s)){Release(s);return false;}
            return true;
        }
        // A human pilot must have opened this aircraft's windows. With an AI
        // pilot create just the occupied window, never a public invitation.
        internal static bool FromPassenger(Player who,AirNetwork.Peer peer,Aircraft a){
            if(!installed||!AirNetwork.Authority||!who||CrewId(who)==0||!Connected(peer,peer?.epoch??0,who)||
               !a||a.disabled||!a.IsServer||a.NetworkHQ!=who.HQ||Cabin.Find(a)!=Cabin.Ibis||
               !FieldPassenger.CanGun(who,a))return false;
            var current=Occupied(who);
            if(current!=null){
                if(!current.viaPassenger||current.air!=a||current.crewLink!=peer)return false;
                Release(current);return true;
            }
            if(!Ready(who)||a.Player==who)return false;
            for(int side=-1;side<=1;side+=2){
                var s=Find(a.NetId,side);
                if(s!=null){
                    if(s.air!=a||s.privateSeat||s.occupant!=0||!Live(s))continue;
                }else{
                    if(a.Player)continue;
                    if(a.playerRef.Valid()||!AirCargo.FriendlyPilot(a,who.HQ))return false;
                    s=new Seat{id=a.NetId,side=side,friendly=true,privateSeat=true,viaPassenger=true};
                    if(!Resolve(s,a)||!Live(s))continue;
                    seats.Add(s);
                }
                return TakeWindow(s,who,peer,Time.unscaledTime,true);
            }
            return false;
        }
        internal static void EndPassenger(Player who){
            if(!AirNetwork.Authority)return;
            var s=Occupied(who);
            if(s!=null&&s.viaPassenger)Release(s);
        }
        internal static void LeavePassengerView(){
            if(mine!=null&&mine.viaPassenger)Leave();
        }
        static void Release(Seat s){
            if(s.privateSeat){Remove(seats.IndexOf(s));return;}
            if(s==mine)Exit();
            Unbind(s);
            s.viaPassenger=false;
            s.gunner=null;s.occupant=0;s.own=null;s.crewLink=null;s.crewEpoch=0;
            s.ticket=Next();s.trigger=false;s.hasAim=false;
        }
        static void Remove(int index){
            var s=seats[index];
            if(s==mine){Exit();if(!s.viaPassenger)Notify(Result.Revoked);}
            Unbind(s);
            seats.RemoveAt(index);
        }
        internal static void Reset(){
            Exit();
            for(int i=seats.Count-1;i>=0;i--)Remove(i);
            AirNetwork.ClearWindows();
            waiting=noticeUntil=0;notice=Result.None;joining=0;
        }
        static void Notify(Result r){notice=r;noticeUntil=Time.unscaledTime+3.5f;}
        static void Leave(){
            var s=mine;
            if(s==null)return;
            if(s.viaPassenger&&AirNetwork.Authority){Release(s);return;}
            uint ticket=s.ticket;
            Exit();
            Request(Order.Leave,ticket);
        }
        internal static void Tick(Flight f,float now,float dt){
            if(!installed)return;
            if(!AirNetwork.Playing){
                if(seats.Count!=0)Reset();
                return;
            }
            for(int i=seats.Count-1;i>=0;i--){
                var s=seats[i];
                if(AirNetwork.Authority){
                    if(!Live(s)){Remove(i);continue;}
                    if(s.occupant!=0&&!Present(s,now))Release(s);
                }else if(!AirNetwork.CanSend||!Mirror(s,now))Remove(i);
            }
            if(mine!=null)Control(now,dt);
        }
        internal static void Late(){
            if(seats.Count==0)return;
            float now=Time.unscaledTime;
            for(int i=0;i<seats.Count;i++){
                var s=seats[i];
                if(s.linked&&s.Valid)DrawCrew(s,now);
            }
            if(mine!=null&&mine.Valid)Look(mine,now);
        }
    }
}
