using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal enum TubeRole : byte { None, Javelin, Stinger }
    internal enum Detail : byte { Mixed, Ground, Air }
    internal enum Job : byte { Scout, Marksman, Grenadier, Automatic, Gunner, Assistant, Cannon, Loader }

    // The rows are referenced to the aircraft, not to the transform of a loose
    // store. The original ramp is a different rigid body after physics starts.
    internal sealed class Cabin {
        internal readonly string key,label;
        internal readonly int slot,lanes;
        internal readonly int[] counts;
        internal readonly V size;
        internal readonly float kg,deck,sill,run,angle,wall,gate,spacing;
        internal int Limit=>counts[counts.Length-1];
        internal bool HeloRamp=>this==Ibis||this==Tarantula;
        internal int Columns=>lanes*2;
        internal static readonly Cabin Shore=new Cabin("LandingCraft1","Landing craft",-1,new[]{4},
            new V(4.1f,2.2f,1.31f),80000,-.238f,11.922f,4.7f,20,1.42f,.48f,1.31f);
        internal static readonly Cabin Ibis=new Cabin("UtilityHelo1","UH-90",3,new[]{4,8,12},
            new V(1.9f,1.8f,5.5f),6500,-2.034f,-3.612f,3.78f,22f,.666f,0f,.748f);
        internal static readonly Cabin Tarantula=new Cabin("QuadVTOL1","VL-49",0,new[]{8,12,16,24},
            new V(3.5f,4,12),20000,-4.223f,-6.035f,5.9f,25,1.267f,0,.822f);
        internal static readonly Cabin Mercator=new Cabin("CargoJet1","C-75",0,new[]{8,16,24,32,48,64},
            new V(7,4.5f,20.5f),130000,-2.495f,-9.242f,10.62f,19,2.86f,1.73f,1.047f);
        Cabin(string key,string label,int slot,int[] counts,V size,float kg,float deck,float sill,float run,float angle,float wall,float gate,float spacing){
            this.key=key;this.label=label;this.slot=slot;this.counts=counts;this.size=size;this.kg=kg;
            this.deck=deck;this.sill=sill;this.run=run;this.angle=angle;this.wall=wall;this.gate=gate;this.spacing=spacing;
            lanes=gate==0?1:2;
        }
        internal static Cabin Find(string key)=>key=="UtilityHelo1"?Ibis:key=="QuadVTOL1"?Tarantula:key=="CargoJet1"?Mercator:null;
        internal static Cabin Find(Aircraft a)=>a&&((Unit)a).definition?Find(((Unit)a).definition.jsonKey):null;
        internal static Cabin Find(CargoLimits lim){
            Cabin c=lim.dimensions.x<2?Ibis:lim.dimensions.x<4?Tarantula:Mercator;
            return (lim.dimensions-c.size).sqrMagnitude<.0001f&&Abs(lim.massLimit-c.kg)<.5f?c:null;
        }
        internal int Lane(int seat)=>lanes==1?0:(seat&1);
        internal float PathX(int seat)=>lanes==1?0:Lane(seat)==0?-gate:gate;
        internal int Toward(int seat)=>lanes==1?((seat&1)==0?1:-1):((seat&2)==0?1:-1)*(Lane(seat)==0?1:-1);
        internal V Seat(int index,int capacity){
            int rows=(capacity+Columns-1)/Columns;
            float center=this==Ibis?-.82f:this==Tarantula?-.18f:1.1f;
            float z=center+(index/Columns-(rows-1)*.5f)*spacing;
            return new V(PathX(index)-Toward(index)*(wall-gate),deck,z);
        }
    }

    // Each manifest is one physical, removable seat installation. At no point is
    // a person represented by weapon ammunition. Cargo can hold one rig or the
    // ordinary packed loads. The full width includes the emergency exit aisle.
    internal sealed class Manifest {
        internal readonly Cabin cabin;
        internal readonly Detail detail;
        internal readonly int count;
        internal readonly float mass,price;
        internal readonly string id,description;
        internal readonly Job[] roles;
        internal readonly TubeRole[] tubes;
        internal readonly bool armed,packed;
        // Each complete group of eight places a Javelin in each team of
        // four. The four-person option keeps its original AT/AA assignment.
        internal static float TubeMass(TubeRole t)=>t==TubeRole.None?0:t==TubeRole.Javelin?30:22;
        static TubeRole Specialist(Job[] group,int rank,bool lastFour,bool first,Detail detail){
            // Assign equipment to roles at purchase. Re-seating, casualties and
            // transfers never change the roster's equipment or remaining rounds.
            int a=Array.IndexOf(group,Job.Scout);
            if(a<0)a=Array.IndexOf(group,Job.Grenadier);
            if(a<0)a=Array.IndexOf(group,Job.Automatic);
            int b=Array.IndexOf(group,Job.Marksman);
            if(lastFour)return rank==a?TubeRole.Javelin:rank==b?TubeRole.Stinger:TubeRole.None;
            bool at=detail==Detail.Air?!first:first;
            if(!at&&rank==b)return TubeRole.Javelin;
            if(rank!=a)return TubeRole.None;
            return at?TubeRole.Javelin:TubeRole.Stinger;
        }
        internal readonly UnitDefinition definition;
        internal const string Prefix="LB_Air_";
        internal const string Label="Ground Zero Infantry";
        internal bool Mobile=>cabin!=Cabin.Ibis&&detail==Detail.Air;
        internal int Groups=>(count+7)/8;
        internal int GroundLaunchers=>count/4;
        internal int SeatsPerPass=>Math.Min(8,count);
        internal static string NameOf(Detail d)=>d==Detail.Ground?"Ground heavy":d==Detail.Air?"Air cover":"Mixed";
        static readonly Job[] line={Job.Scout,Job.Marksman,Job.Grenadier,Job.Automatic};
        // Adjacent rows of the same exit file reach one another without crossing the tail.
        static readonly Job[] heavy={Job.Gunner,Job.Marksman,Job.Assistant,Job.Grenadier};
        static readonly Job[] four={Job.Grenadier,Job.Gunner,Job.Marksman,Job.Assistant};
        static readonly Job[] air={Job.Gunner,Job.Marksman,Job.Assistant,Job.Automatic};
        static readonly Job[] cart={Job.Scout,Job.Cannon,Job.Marksman,Job.Loader};
        static readonly Job[] assault={Job.Grenadier,Job.Marksman,Job.Grenadier,Job.Automatic};
        internal static float Load(Job j){
            // Includes clothing, helmet, harness, canopy and all carried stores.
            switch(j){
            case Job.Marksman:return 111;
            case Job.Grenadier:return 109;
            case Job.Scout:return 98;
            case Job.Automatic:return 103;
            case Job.Gunner:return 117;
            case Job.Assistant:return 116;
            case Job.Cannon:return 134;
            case Job.Loader:return 131;
            default:throw new ArgumentOutOfRangeException();
            }
        }
        internal Manifest(Cabin c,int n,Detail kind,GameObject rig,bool withLaunchers=false,bool withOwl=false){
            packed=withOwl;
            cabin=c;count=n;detail=kind;roles=new Job[n];
            tubes=new TubeRole[n];armed=withLaunchers;
            id=Prefix+c.key+"_"+n+"_"+(int)kind+(armed?"_JAS":"")+(packed?"_OWL":"");
            var byJob=new int[8];
            mass=n*5.5f;
            for(int i=0;i<n;i++){
                bool shortTeam=n-i/8*8==4;
                bool first=(i&4)==0;
                Job[] group=shortTeam?four:first?line:heavy;
                if(kind==Detail.Ground)group=first?assault:heavy;
                if(kind==Detail.Air)group=first?air:Mobile?cart:heavy;
                Job j=roles[i]=group[i&3];
                var t=tubes[i]=armed?Specialist(group,i&3,shortTeam,first,kind):TubeRole.None;
                byJob[(int)j]++;mass+=Load(j)+TubeMass(t);
                if(t!=TubeRole.None)price+=t==TubeRole.Javelin?.047f:.043f;
                price+=j==Job.Cannon?.057f:j==Job.Gunner?.030f:j==Job.Marksman?.023f:j==Job.Grenadier?.020f:.014f;
            }
            // Mirrors the native requisition units (millions).
            price=Round(price*1000)*.001f;
            if(packed){mass+=OwlArrival.LoadedMass+OwlSeat.Dolly;price+=OwlArrival.LoadedCost;}
            var desc=new List<string>(6);
            void Add(Job j,string name){int total=byJob[(int)j];if(total>0)desc.Add(total+" "+name);}
            Add(Job.Marksman,"AMR");Add(Job.Grenadier,"GL");Add(Job.Automatic,"AR");Add(Job.Scout,"lead");
            Add(Job.Gunner,"HMG pair");Add(Job.Cannon,"cannon pair");
            description=string.Join(" · ",desc);
            definition=ScriptableObject.CreateInstance<UnitDefinition>();
            definition.name=definition.jsonKey=id;
            // The stock selector folds presets into one configurable row. List-based
            // cargo browsers can also enumerate the definitions themselves.
            definition.unitName=n+" INF · "+NameOf(kind)+(armed?" + AT/AA":"")+" · "+c.label;
            definition.code=n+" INF";
            definition.description=description+(armed?" · "+GroundLaunchers+" Javelin / "+Groups+" Stinger":"");
            // WeaponStatus, WeaponCMStatus and the physical HUD read the
            // cargo definition, not the weapon station. A null sprite leaves
            // an opaque, HUD-coloured quad. Reuse the existing squad art.
            definition.friendlyIcon=AirCargo.SquadBadge();
            definition.mass=mass;definition.value=price;
            definition.height=Min(c.size.y,1.79f);
            definition.width=c.size.x;
            int rows=(n+c.Columns-1)/c.Columns;
            definition.length=n==c.Limit?c.size.z:Min(c.size.z,(rows-1)*c.spacing+
                (c==Cabin.Ibis?1.72f:c==Cabin.Mercator?1.98f:1.82f));
            if(c==Cabin.Shore){
                definition.unitName="4 INF · "+NameOf(kind)+(armed?" + AT/AA":"");
                definition.code="4 INF";
            }
            if(packed){
                definition.unitName="Little Owl + "+definition.unitName;
                definition.code="OWL / "+n+" INF";
                definition.height=3.56f;
                definition.length=c.size.z;
                definition.description="Air launch · one pilot seat · "+definition.description;
            }
            definition.unitPrefab=rig;
            definition.captureCapacity=0;definition.captureStrength=0;definition.captureDefense=0;
            definition.ShowInEncyclopedia=false;definition.dontAutomaticallyAddToEncyclopedia=true;
            definition.IsObstacle=false;
        }
    }
}
