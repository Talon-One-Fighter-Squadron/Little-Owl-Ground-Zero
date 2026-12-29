using System;
using System.Collections.Generic;
using UnityEngine;
using UObject=UnityEngine.Object;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // One key in the original cargo list, even for two identical APCs
        // carrying different teams. Only the local cargo packer sees these
        // copies. The vehicle prefab, network definition and depot stay stock.
        const string RidePrefix="LB_Ride_";
        sealed class RideLoad {
            internal VehicleDefinition stock,item;
            internal int seats,kit;
            internal float kg,price;
        }
        static readonly Dictionary<string,RideLoad> rides=new Dictionary<string,RideLoad>(StringComparer.Ordinal);
        internal static void PurgeRideCargo(){
            foreach(var r in rides.Values)if(r.item)UObject.Destroy(r.item);
            rides.Clear();
        }
        static bool RideKey(string key)=>key!=null&&key.StartsWith(RidePrefix,StringComparison.Ordinal);
        static RideLoad RideOf(UnitDefinition d){
            if(rides.Count==0||!d||d.jsonKey==null)return null;
            return rides.TryGetValue(d.jsonKey,out var r)&&r.item==d?r:null;
        }
        internal static UnitDefinition RideBase(UnitDefinition d)=>RideOf(d)?.stock??d;
        internal static int RideSeats(UnitDefinition d){
            if(rideUnavailable)return 0;
            var stock=RideBase(d);
            if(!(stock is VehicleDefinition)||!stock||string.IsNullOrEmpty(stock.jsonKey)||
               Encyclopedia.Lookup==null||!Encyclopedia.Lookup.TryGetValue(stock.jsonKey,out var original)||
               original!=stock||!stock.unitPrefab||!stock.unitPrefab.TryGetComponent<GroundVehicle>(out _))return 0;
            return MotorLayout.Match(stock.jsonKey)?.count??0;
        }
        internal static bool RideInfo(UnitDefinition d,out int seats,out Detail detail,out bool armed,
                                      out float kg,out float price){
            var r=RideOf(d);
            seats=r?.seats??0;detail=(Detail)((r?.kit??0)%3);armed=r!=null&&r.kit>=3;
            kg=r?.kg??0;price=r?.price??0;
            return r!=null;
        }
        static bool RideCount(int seats,int limit)=>limit>0&&(seats==limit||limit==8&&seats==4);
        // Match Truck.LoadRoster's two-place specialist selection. Larger
        // orders take the whole Ibis roster without its removable seat rack.
        static void QuoteRide(RideLoad r,Manifest plan){
            if(r.seats==plan.count){
                r.kg=plan.mass-plan.count*5.5f;r.price=plan.price;return;
            }
            for(int i=0;i<2;i++){
                int j=plan.armed?Array.IndexOf(plan.tubes,i==0?TubeRole.Javelin:TubeRole.Stinger):i*2;
                if(j<0)j=i;
                var job=plan.roles[j];var tube=plan.tubes[j];
                r.kg+=Manifest.Load(job)+Manifest.TubeMass(tube);
                r.price+=job==Job.Cannon?.057f:job==Job.Gunner?.030f:job==Job.Marksman?.023f:job==Job.Grenadier?.020f:.014f;
                if(tube!=TubeRole.None)r.price+=tube==TubeRole.Javelin?.047f:.043f;
            }
            r.price=Mathf.Round(r.price*1000)*.001f;
        }
        internal static UnitDefinition RideChoice(UnitDefinition d,int seats,Detail detail,bool armed){
            var stock=RideBase(d) as VehicleDefinition;
            if(seats==0)return stock;
            if((uint)detail>2||!RideCount(seats,RideSeats(stock))||
               !AirNetwork.Playing&&GameManager.gameState!=GameState.Editor)return null;
            int kit=(int)detail+(armed?3:0);
            string key=RidePrefix+seats+"_"+kit+"_"+stock.jsonKey;
            if(Encyclopedia.Lookup.ContainsKey(key))return null;
            if(rides.TryGetValue(key,out var prior))return prior.stock==stock?prior.item:null;
            Register(Cabin.Ibis);
            var plan=At(Cabin.Ibis,Math.Max(4,seats),detail,armed);
            if(!CanPack||plan==null)return null;
            var r=new RideLoad{stock=stock,seats=seats,kit=kit};
            QuoteRide(r,plan);
            var copy=r.item=UObject.Instantiate(stock);
            copy.hideFlags=HideFlags.HideAndDontSave;
            copy.name=copy.jsonKey=key;
            copy.dontAutomaticallyAddToEncyclopedia=true;copy.ShowInEncyclopedia=false;
            copy.mass=stock.mass+r.kg;
            copy.code=stock.code+" +"+seats+" INF";
            copy.unitName=stock.unitName+" + "+seats+" INF · "+Manifest.NameOf(detail)+(armed?" + AT/AA":"");
            // The cockpit shares its narrow cargo label with the HUD. Keep
            // the full loadout name and rebuild this mapping on each new ride.
            string family=MotorLayout.Family(stock.jsonKey);
            if(family=="Linebreaker")family="LB";
            string label=family+" "+stock.code+" +"+seats;
            statusNames[copy.unitName]=!string.IsNullOrEmpty(stock.code)&&stock.code!=family&&label.Length<=12?
                label:family+" +"+seats+" INF";
            rides.Add(key,r);
            return copy;
        }
        internal static bool ResolveRide(string key,out UnitDefinition d){
            d=null;
            var lookup=Encyclopedia.Lookup;
            if(key==null||lookup==null)return false;
            if(!RideKey(key))return lookup.TryGetValue(key,out d);
            int start=RidePrefix.Length;
            // Strict, bounded input. Neither local copies nor nested passenger
            // keys are a valid vehicle, even if a custom preset supplied one.
            if(key.Length<=start+4||key.Length>64||key[start+1]!='_'||key[start+3]!='_')return false;
            int seats=key[start]-'0',kit=key[start+2]-'0';
            if((uint)kit>5||seats!=2&&seats!=4&&seats!=8)return false;
            string baseKey=key.Substring(start+4);
            if(RideKey(baseKey)||!lookup.TryGetValue(baseKey,out var stock)||!stock||stock.jsonKey!=baseKey)return false;
            d=RideChoice(stock,seats,(Detail)(kit%3),kit>=3);
            return d&&d.jsonKey==key;
        }
    }
}
