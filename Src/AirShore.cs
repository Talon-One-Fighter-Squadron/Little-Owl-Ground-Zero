using System;
using System.Collections.Generic;
using NuclearOption.SavedMission;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // A landing craft only has a live passenger controller during an unload.
    // The stock AI owns beach selection, course, hover cushion and drawbridge.
    [DefaultExecutionOrder(535)]
    internal sealed partial class ShoreParty:MonoBehaviour {
        internal Ship ship;
        internal bool working;
        internal int sent,loaded;
        UnitStorage bay;
        readonly List<Manifest> cargo=new List<Manifest>(12);
        readonly List<Deck> ranks=new List<Deck>(12);
        Transform hull;
        float start,next,signal,empty,level,hinge,tip,rise,grade,rampReport;
        bool dispatch,mixed;
        Q slope;
        internal bool Begin(Ship vessel,UnitStorage store,List<UnitCount> inventory){
            ship=vessel;bay=store;hull=ship.transform;
            cargo.Clear();ranks.Clear();
            // Compact the private records before the native coroutine sees
            // them. Its spawn loop accepts physical vehicles only.
            for(int i=0;i<inventory.Count;i++){
                var record=inventory[i];
                var manifest=AirCargo.Get(record.UnitType);
                if(manifest==null||manifest.cabin!=Cabin.Shore)continue;
                if(record.Count>12-cargo.Count){
                    LittleOwl.Log.LogWarning("Landing party exceeds deck space, cargo retained");
                    return false;
                }
                for(int j=0;j<record.Count;j++)cargo.Add(manifest);
            }
            if(cargo.Count==0)return false;
            for(int i=0;i<cargo.Count;i++)bay.AddOrRemoveUnit(cargo[i].definition,-1);
            mixed=inventory.Count>0;
            BeginEscortWatch();
            working=enabled=true;start=next=Time.time;rampReport=0;
            dispatch=false;sent=0;
            // Closed deck, before opening. This reference plane is used only
            // inside the hull. Re-measure the hinge after the panels lock.
            hinge=12.889f;tip=16.55f;level=-.197f;grade=-.36397f;rise=level+(tip-hinge)*grade;
            slope=Q.Euler(20f,0,0);loaded=cargo.Count*4;empty=-1;
            // A native coroutine started on an empty list would never clear
            // deployingUnits. In the mixed case vehicles leave first.
            return mixed;
        }
        bool Dry(V pos,out V floor){
            if(!Transport.Support(pos+V.up*1.78f,3.22f,out floor,out var normal)||normal.y<.77f)return false;
            return floor.y>WaterManager.GetPositionOnWater(floor).y+.035f;
        }
        bool Sounding(){
            if(!ship.rb||ship.rb.linearVelocity.sqrMagnitude>1.85f||hull.up.y<.965f)return false;
            for(int i=0;i<4;i++){
                var edge=hull.TransformPoint(new V((i-1.5f)*.96f,rise,tip));
                if(!Dry(edge+hull.forward*.34f,out var sand)||Abs(sand.y-edge.y)>1.05f)return false;
                if(!Dry(edge+hull.forward*2.6f,out _))return false;
            }
            return true;
        }
        // The doors move on the original model. Use their local hinge points
        // to avoid lag from the rigidbody's last fixed physics tick.
        bool ReadFloor(){
            var bridge=bay.GetDoorTransform();
            if(!bridge)return false;
            var leaf=bridge.Find("door2");
            if(!leaf)return false;
            V axis=hull.InverseTransformDirection(leaf.forward);
            if(axis.z<.8f)return false;
            V joint=hull.InverseTransformPoint(leaf.position);
            level=joint.y+.041f;
            hinge=joint.z;grade=axis.y/axis.z;
            tip=hinge+3.89f*axis.z;rise=level+grade*(tip-hinge);
            slope=Q.LookRotation(axis,V.up);
            return true;
        }
        internal V Project(V v,out Q tilt){
            float z=v.z-hinge;
            // The rendered hold is 4 cm lower than the first moving leaf.
            // Once the ball of the boot clears that lip its sole must go up.
            v.y=level-(v.z<11.802f?.041f:0)+Max(0,z)*grade;
            tilt=z>0?slope:Q.identity;
            return v;
        }
        internal float Height(float z){
            float d=z-hinge;
            float tread=level-.041f*(1-Person.E(11.55f,12.09f,z));
            return tread+grade*(d<-.38f?0:d>.38f?d:(d+.38f)*(d+.38f)/1.52f);
        }
        void LineUp(){
            int i=ranks.Count;
            var rank=new GameObject("Landing team "+(i+1)).AddComponent<Deck>();
            ranks.Add(rank);
            rank.transform.SetParent(hull,false);
            rank.FitShore(this,cargo[i],i);
        }
        void Prepare(){
            AssignEscorts();
            V land=hull.TransformPoint(new V(0,rise,tip+4));
            V inward=V.ProjectOnPlane(hull.forward,V.up).normalized;
            var field=Flight.action.routes.Suggest(land,ship.NetworkHQ);
            for(int i=0;i<ranks.Count;i++){
                var team=ranks[i].seats[0].team;
                var goal=new Goal{field=field,fixedPoint=!field,marker=(land+inward*(65+(i/4)*13)+hull.right*((i%4-1.5f)*8)).ToGlobalPosition()};
                MissionOrder.Brief(team,ship.SavedUnit);
                bool automatic=!team.assigned;
                team.BeginOrder(Instruction.Dispatch,null,automatic?goal:team.landing);
                if(automatic&&ranks.Count>1&&field&&field.center)
                    team.SetShoreLane(land,field.center.position,i,ranks.Count);
            }
            signal=Time.time+.45f;dispatch=true;
        }
        void LateUpdate(){
            if(!working)return;
            if(!ship||!bay||ship.disabled||!ship.LocalSim||!ship.NetworkHQ){Finish(false);return;}
            if(AirNetwork.Host&&Time.time>=rampReport){
                if(bay.DoorsNotClosed()){
                    AirNetwork.OpenRamp(ship);
                    rampReport=Time.time+.55f;
                }else rampReport=Time.time+.06f;
            }
            if(mixed)ObserveUnload();
            if(AirCargo.Busy(bay)){start=Time.time;return;}
            float now=Time.time;
            if(empty>=0){
                if(now-empty>.94f)Finish(false);else bay.OpenDoors();
                return;
            }
            if(!dispatch){
                if(now-start>32){Finish(true);return;}
                if(mixed&&bay.DoorsNotClosed())return;
                mixed=false;
                if(ranks.Count<cargo.Count){
                    if(ranks.Count==0){
                        if(now<next)return;
                        next=now+.19f;
                        if(!Sounding())return;
                    }
                    // Spread setup across frames behind the closed gate. By
                    // first sight of the deck every member is already posed.
                    LineUp();
                }else{
                    bay.OpenDoors();
                    if(bay.DoorsOpen()&&now>=next){
                        next=now+.12f;
                        if(ReadFloor()&&Sounding())Prepare();
                    }
                }
            }
            if(dispatch)bay.OpenDoors();
            float dt=Min(Time.deltaTime,.075f);
            if(dt<=0)return;
            bool clear=dispatch&&bay.DoorsOpen()&&ship.rb.linearVelocity.sqrMagnitude<3.2f;
            if(dispatch&&sent==0&&now-start>45f){Finish(true);return;}
            if(!clear)signal+=dt;
            for(int i=0;i<ranks.Count;i++){
                var deck=ranks[i];if(!deck||deck.aboard<=0)continue;
                for(int j=0;j<4;j++){
                    var p=deck.seats[j];if(p==null||p.on!=deck)continue;
                    float startAt=signal+p.shoreDelay;
                    if(!p.ToBeach(this,dt,clear&&now>=startAt,tip-.117f))continue;
                    var edge=hull.TransformPoint(p.center+V.forward*.44f);
                    if(clear&&Dry(edge,out var sand)&&p.Disembark(this,sand))sent++;
                }
            }
            if(sent==loaded)empty=now;
        }
        void Finish(bool retain){
            if(retain&&sent==0&&bay&&ship&&!ship.disabled){
                foreach(var item in cargo)bay.AddOrRemoveUnit(item.definition,1);
                LittleOwl.Log.LogInfo("Landing craft kept "+loaded+" aboard, no safe exit");
            }
            foreach(var rank in ranks)if(rank){
                rank.DisposeRack();
                Destroy(rank.gameObject);
            }
            ranks.Clear();cargo.Clear();
            if(beachEscorts!=null)foreach(var escort in beachEscorts)escort.LeaveStage();
            beachEscorts=null;previousCargo=null;
            working=enabled=false;
        }
    }

    internal sealed partial class Deck {
        internal ShoreParty shore;
        internal void FitShore(ShoreParty party,Manifest plan,int row){
            shore=party;cabin=Cabin.Shore;manifest=plan;
            live=true;walkOut=true;enabled=false;
            active.Add(this);
            aboard=4;
            seats=new Person[4];
            // Load by file, not by row. Each team comes off on the side
            // it will use ashore. Partial groups occupy the same four-wide
            // deck footprint. Keep seat ids and manifests in cargo order.
            int block=row&~3,n=Min(4,party.loaded/4-block);
            int section=(row&1)==0?(n-1)/2-(row&3)/2:(n+1)/2+(row&3)/2;
            for(int i=0;i<4;i++){
                var p=seats[i]=new Person(plan.roles[i],i,this,++nextId);
                int depth=i==1?3:i==2?0:i==3?2:1;
                if((row&1)!=0&&depth<2)depth=1-depth;
                if(n==1)depth=i;
                int place=section*4+depth;
                int lane=place/n,rank=block+place%n;
                p.shoreRank=rank;p.shoreFile=lane;
                p.shoreDelay=rank*.301f+(lane==0?.084f:lane==1?.232f:lane==2?0:.143f)+Sin(p.seed)*.06f;
                p.center=party.Project(new V((lane-1.5f)*.96f,0,9.48f-rank*cabin.spacing),out _);
                p.facing=Q.identity;
                p.Feet(p.center,Q.identity,.121f,Sin(p.seed)*.113f);
            }
            Flight.Enlist(this);
        }
    }
    internal sealed partial class Person {
        internal bool ToBeach(ShoreParty party,float dt,bool move,float end){
            float now=Time.time;
            float ramp=E(11.8f,13.3f,center.z);
            float roll=Sin(seed+center.z*.82f);
            pace=MoveTowards(pace,move?Lerp(2.17f,1.89f,ramp)+roll*.059f:0,dt*(4.54f+roll*.31f));
            center.z=Min(end,center.z+pace*dt);
            center.y=party.Height(center.z);
            float height=WalkHeight(pace,.055f);
            float scan=Sin(.933f*now+seed);
            var q=new Posture{time=now+seed,pitch=3.6f+ramp*2.3f,
                lean=.93f*Sin(now+seed),look=scan*(5f+(1-ramp)*4f),nod=4f+2.1f*scan+3.6f*ramp};
            WalkFeet(ref q,center,facing,V.forward,dt,pace,ref height);
            q.advance=Clamp01(pace*.59f);
            V weight=q.shift;
            q.footL-=weight;q.footR-=weight;
            var t=party.ship.transform;
            rig.Place(t.TransformPoint(center+V.up*height+weight),t.rotation);
            rig.AirPose(ref q);
            priorDeck=q;
            return center.z>=end-.001f;
        }
        float beachBrace,beachOff;
        internal float shoreDelay;
        internal int shoreRank,shoreFile;
        internal bool Disembark(ShoreParty party,V sand){
            int row=shoreRank;
            if(!Claim(party.ship,rig.Root.position))return false;
            var yaw=rig.Root.rotation;
            var heading=V.ProjectOnPlane(yaw*V.forward,V.up).normalized;
            takeFoot=swing!=0?-swing:(slot%2==0?1:-1);
            // Keep the four files in their original order as they clear the ramp.
            // Lead ranks go slightly farther to leave room for the next row.
            float lane=shoreFile-1.5f;
            beachOff=Time.time;
            // Pairs can cover the run straight off the ramp without stopping
            // in front of the next pair. Offset the first aimed walking beat.
            beachBrace=role==Job.Marksman||role==Job.Scout? .74f:
                role==Job.Assistant||role==Job.Loader? .91f:
                role==Job.Grenadier||role==Job.Automatic?1.68f:0;
            if(beachBrace>0)beachBrace+=.16f*(row%3)+.092f*(id%3);
            float spread=lane*(5.61f-.32f*Min(row,4));
            beachRun=new V(spread,0,11.52f-1.42f*Min(row,4));
            on.aboard--;on.seats[slot]=null;
            team.assigned=false;
            on=null;slot=-1;transferFrame=Time.frameCount;
            rig.Root.SetParent(Flight.action.transform,true);
            rig.InWorld();
            Dismount(sand,heading,yaw);
            return true;
        }
    }
}
