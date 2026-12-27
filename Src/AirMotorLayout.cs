using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
namespace AH16N.Airborne {
    // Coordinates are local to the unmodified vehicle. +Z through an opening
    // means INTO the compartment. The root follows the suspension every frame.
    internal sealed class MotorLayout {
        internal enum Entry:byte { Tray, Rear, Cab, Rail }
        internal readonly Entry entry;
        internal readonly string hull;
        internal readonly int count;
        internal readonly V sill;
        internal readonly Q inward;
        internal readonly float span,high,slope,reach,separation;
        internal readonly bool split;
        internal bool Inside=>entry==Entry.Rear||entry==Entry.Cab;
        internal bool Side=>entry==Entry.Cab;
        internal bool SpareDoor=>this==recon;
        internal float Platform=>SpareDoor?.403f:0;
        internal float Roof=>Side?high+.056f:SpareDoor?1.26f:Mathf.Max(1.42f,high);
        internal float Cushion=>Side?Mathf.Min(.486f,Roof-.901f):SpareDoor?.382f:.514f;
        internal MotorLayout(Entry kind,string mesh,int count,V sill,float span=1,float high=1.5f,
                             float slope=0,float reach=1.6f,float separation=.842f,bool split=false){
            this.entry=kind;this.hull=mesh;this.count=count;this.sill=sill;this.span=span;
            this.high=high;this.slope=slope;this.reach=reach;this.separation=separation;
            this.split=split;
            this.inward=kind==Entry.Cab?Q.Euler(0,-90,0):Q.identity;
        }
        internal V From(V local)=>sill+inward*local;
        internal V To(V local)=>Q.Inverse(inward)*(local-sill);
        internal V Section(V point){
            var v=To(point);
            v.z+=v.y*slope;
            return v;
        }
        static readonly MotorLayout tray=new MotorLayout(Entry.Tray,null,8,V.zero);
        static MotorLayout Six(int n)=>new MotorLayout(Entry.Rear,"6x6_1_chassis",n,new V(0,-.684f,-3.26f),1.006f,1.54f,.171f,1.814f,.825f);
        static MotorLayout Eight(int n)=>new MotorLayout(Entry.Rear,"AFV8_chassis",n,new V(0,-.56f,-3.411f),1.216f,1.293f,.53f,2.134f,.878f,true);
        static MotorLayout Line(int n)=>new MotorLayout(Entry.Rear,"linebreaker_IFV_chassis_LOD0",n,new V(0,-.552f,-3.424f),1.174f,1.2f,.314f,1.844f,.858f);
        static readonly MotorLayout six=Six(8),sixIfv=Six(4),sixTiny=Six(2);
        static readonly MotorLayout eight=Eight(8),eightIfv=Eight(4),eightTiny=Eight(2);
        static readonly MotorLayout line=Line(8),lineIfv=Line(4),lineTiny=Line(2);
        static readonly MotorLayout mrap=new MotorLayout(Entry.Rear,"truck2_MRAP",4,new V(0,-.762f,-3.281f),1.07f,1.624f,0,1.88f,.858f,true);
        static readonly MotorLayout recon=new MotorLayout(Entry.Rear,"lcv45_body",4,new V(0,-.331f,-2.892f),1.334f,1.253f,0,2.11f,.645f);
        static readonly MotorLayout small=new MotorLayout(Entry.Cab,"lighttruck1_chassis",2,new V(1.131f,-.536f,.14f),.926f,1.206f,-.163f,1.54f);
        static readonly MotorLayout heavy=new MotorLayout(Entry.Cab,"HLT_chassis",2,new V(1.166f,.244f,3.803f),1.045f,1.196f,-.069f,1.884f);
        static readonly MotorLayout mid=new MotorLayout(Entry.Cab,"truck2_4axle",2,new V(1.217f,-.006f,2.752f),1.015f,1.364f,-.06f,1.842f);
        static readonly MotorLayout shortBed=new MotorLayout(Entry.Cab,"truck2_3axle",2,mid.sill,mid.span,mid.high,mid.slope,mid.reach);
        static readonly MotorLayout spear=new MotorLayout(Entry.Rail,"MBT1_chassis",4,new V(0,-.584f,-4.35f));
        static readonly MotorLayout type=new MotorLayout(Entry.Rail,"mbt2_chassis_LOD0",4,new V(0,-.717f,-4.193f));
        static readonly MotorLayout anvil=new MotorLayout(Entry.Rail,"SPAAG2_chassis",2,new V(0,-.56f,-3.893f));
        static readonly MotorLayout aero=new MotorLayout(Entry.Rail,"SPAAG1_chassis",2,new V(0,-.573f,-4.55f));
        // A role code such as AMMO is shared across several chassis.
        internal static string Family(string key){
            if(key.StartsWith("HLT-",System.StringComparison.Ordinal))return "HLT";
            if(key=="Truck2-MRAP")return "MRAP";
            if(key.StartsWith("Truck2-",System.StringComparison.Ordinal))return "MSV";
            if(key.StartsWith("6x6_1_",System.StringComparison.Ordinal))return "AFV6";
            if(key.StartsWith("AFV8_",System.StringComparison.Ordinal))return "AFV8";
            if(key.StartsWith("LightTruck1_",System.StringComparison.Ordinal))return "LCV25";
            if(key.StartsWith("Linebreaker_",System.StringComparison.Ordinal))return "Linebreaker";
            if(key=="LCV45")return "LCV45";
            return key=="MBT"||key=="MBT1"?"MBT":"SPAAG";
        }
        internal static MotorLayout Match(string key){
            switch(key){
                case "Truck2-L": case "HLT-L":return tray;
                case "6x6_1_APC":return six;
                case "6x6_1_IFV":return sixIfv;
                case "6x6_1_AA":case "6x6_1_AT":return sixTiny;
                case "AFV8_APC":return eight;
                case "AFV8_IFV":return eightIfv;
                case "AFV8_SAM":return eightTiny;
                case "Linebreaker_APC":return line;
                case "Linebreaker_IFV":return lineIfv;
                case "Linebreaker_SAM":return lineTiny;
                case "Truck2-MRAP":return mrap;
                case "LCV45":return recon;
                case "LightTruck1_AA":case "LightTruck1_AT":return small;
                case "MBT":return type;
                case "MBT1":return spear;
                case "SPAAG1":return aero;
                case "SPAAG2":return anvil;
                case "HLT-T":case "HLT-M":case "HLT-FT":case "HLT-FC":case "HLT-E":case "HLT-R":
                case "HLT-TBM":case "HLT-TBM-N":case "HLT-MART":return heavy;
                case "Truck2-T":case "Truck2-MLRS":case "Truck2-RSAM": return shortBed;
                case "Truck2-M":case "Truck2-FT":case "Truck2-R":case "Truck2-FC":
                case "Truck2-LADS":case "Truck2-CRAM":case "Truck2-TBM":case "Truck2-TBM-N":return mid;
                default:return null;
            }
        }
    }
}
