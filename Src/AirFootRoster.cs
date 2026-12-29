using System;
using System.Collections.Generic;
using NuclearOption.SavedMission;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    // Stable, language-independent mission keys. A team weapon and its second
    // operator share one choice but occupy two real slots in the same fireteam.
    internal sealed class FootRoster {
        internal const string Prefix="GZ_Foot_", Kit="GZ_Roles1_";
        internal const string Jobs="RAMGJSHhCc";
        internal static readonly string[] Titles={
            "Rifleman","Automatic rifle","Marksman","Grenadier","Javelin","Stinger",
            "Heavy MG (2)","MG assistant","20 mm (2)","20 mm loader"
        };
        static readonly Job[] roles={
            Job.Scout,Job.Automatic,Job.Marksman,Job.Grenadier,Job.Scout,Job.Marksman,
            Job.Gunner,Job.Assistant,Job.Cannon,Job.Loader
        };
        internal static Job Role(char c)=>roles[Jobs.IndexOf(c)];
        internal static TubeRole Tube(char c)=>c=='J'?TubeRole.Javelin:c=='S'?TubeRole.Stinger:TubeRole.None;
        internal static string Title(char c)=>Titles[Jobs.IndexOf(c)];
        internal static bool Support(char c)=>c=='H'||c=='C';
        internal static bool Helper(char c)=>c=='h'||c=='c';
        internal static readonly string[] Presets={"Mixed","Rifle","Assault","Anti-armor","Air defense","Fire support"};
        // One 4- or 8-man section at a time, preserving the two Javelins
        // and one Stinger in the default eight. Larger groups repeat it.
        static readonly string[] layouts={"JSGAJMHh","RMARRGMA","RGGAJRGA","JAGAJMRG","SRAMSACc","RHhMJCcA"};
        internal readonly string id,label,initial;
        internal readonly int size;
        internal VehicleDefinition definition;
        internal static readonly FootRoster[] Types={
            new FootRoster("Rifleman","Rifleman","R"),new FootRoster("Auto","Auto rifle","A"),
            new FootRoster("Marksman","Marksman","M"),new FootRoster("Grenadier","Grenadier","G"),
            new FootRoster("AT","Javelin","J"),new FootRoster("AA","Stinger","S"),
            new FootRoster("MG","Heavy MG (2)","Hh"),new FootRoster("Cannon","20 mm (2)","Cc"),
            new FootRoster("4","Fireteam (4)",4),new FootRoster("8","Squad (8)",8),
            new FootRoster("16","Section (16)",16),new FootRoster("32","Platoon (32)",32)
        };
        FootRoster(string key,string name,string slots){
            id=Prefix+key;label="Infantry - "+name;initial=slots;size=slots.Length;
        }
        FootRoster(string key,string name,int count):this(key,name,Pattern(0,count)){}
        internal static FootRoster Find(string key){
            if(key==null||!key.StartsWith(Prefix,StringComparison.Ordinal))return null;
            foreach(var r in Types)if(r.id==key)return r;
            return null;
        }
        internal static string Pattern(int preset,int n){
            string s=layouts[preset];
            if(n==4)return s.Substring(0,4);
            while(s.Length<n)s+=s;
            return s;
        }
        internal static int PatternOf(string layout){
            for(int i=0;i<Presets.Length;i++)if(Pattern(i,layout.Length)==layout)return i;
            return -1;
        }
        internal static bool Valid(string s,int count){
            if(s==null||s.Length!=count)return false;
            bool crew=false;
            for(int i=0;i<s.Length;i++){
                if((i&3)==0)crew=false;
                char c=s[i];
                if(Jobs.IndexOf(c)<0||Helper(c))return false;
                if(!Support(c))continue;
                if(crew||(i&3)==3||i+1==s.Length||s[i+1]!=(c=='H'?'h':'c'))return false;
                ++i;crew=true;
            }
            return true;
        }
        internal static string Replace(string s,int slot,char role){
            if(slot<0||slot>=s.Length||Helper(role)||Jobs.IndexOf(role)<0)return null;
            var row=s.ToCharArray();
            if(Helper(row[slot]))--slot;
            if(Support(row[slot]))row[slot+1]='R';
            row[slot]=role;
            if(Support(role)){
                if((slot&3)==3||slot+1>=row.Length||Support(row[slot+1]))return null;
                row[slot+1]=role=='H'?'h':'c';
            }
            string result=new string(row);
            return Valid(result,s.Length)?result:null;
        }
        internal string Read(SavedUnit item){
            if(item?.inventory?.StoredList!=null)foreach(var e in item.inventory.StoredList){
                string key=e?.UnitType;
                if(key==null||!key.StartsWith(Kit,StringComparison.Ordinal))continue;
                string data=key.Substring(Kit.Length);
                if(Valid(data,size))return data;
                break;
            }
            return initial;
        }
        internal void Save(SavedUnit unit,string row){
            if(!Valid(row,size))throw new ArgumentException("Invalid infantry roster");
            if(unit.inventory==null)unit.inventory=new SavedInventory();
            var store=unit.inventory.StoredList??(unit.inventory.StoredList=new List<UnitCount>());
            store.RemoveAll(c=>c?.UnitType!=null&&c.UnitType.StartsWith(Kit,StringComparison.Ordinal));
            if(row!=initial)store.Add(new UnitCount(Kit+row,1));
        }
        // Positions are local to the marker's feet. Editor and mission share
        // the same footprint. Leave a clear interval between adjacent details.
        internal static readonly V StationMate=Crew.HelperStation-Crew.GunStation;
        internal static V Offset(int i,string layout){
            if(Helper(layout[i]))return Offset(i-1,layout)+StationMate;
            int size=layout.Length;
            if(size==1)return V.zero;
            if(size==2)return V.zero;
            int team=i/4,column=team%4,row=team/4;
            int across=Math.Min(4,size/4);
            float x=(column-(across-1)*.5f)*9.5f;
            var p=new V(x,0,-row*9.2f-Mathf.Abs(x)*.14f);
            switch(i&3){
                case 1:return p+new V(-2.24f,0,-1.76f);
                case 2:return p+new V(2.26f,0,-2.12f);
                case 3:return p+new V(-.45f,0,-4.11f);
                default:return p;
            }
        }
    }
}
